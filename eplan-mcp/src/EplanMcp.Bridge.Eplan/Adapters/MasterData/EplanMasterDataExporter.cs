using Eplan.EplApi.ApplicationFramework;
using Eplan.EplApi.Base;
using Eplan.EplApi.HEServices;
using Eplan.EplApi.MasterData;
using EplanMcp.Bridge.Core;
using EplanMcp.Bridge.Core.Operations;
using EplanMcp.Contracts;

namespace EplanMcp.Bridge.Eplan.Adapters;

/// <summary>
/// Exports the configured parts and translation databases the way spike S24 r11 did (api-notes A27, A30), in
/// QuietModeStep(ShowNoDialogs), always to a file in the Host's folder. The parts database is opened with
/// <c>OpenDatabase()</c> and closed again, as for part.search (<see cref="EplanPartsDatabase"/>); nothing else is
/// called that would create, upgrade or select a database or set a setting, and BannedSymbols.txt keeps it so. S24
/// saw no export change its database; the Large tests compare the data files before and after.
/// Main thread, inside the dispatcher's LockingStep.
/// </summary>
internal sealed class EplanMasterDataExporter : IMasterDataExporter
{
    private const string TabConverter = "XTrLanguageDbXml2TabConverterImpl";
    private const string XmlConverter = "XTrLanguageDbXmlConverterImpl";

    /// <summary>
    /// What a translation database on SQL Server is called: its connection string's format, which may hold a login, is
    /// not verified (EPLAN XML docs of <c>Translate.TranslateDatabase</c>), so none of it leaves the Bridge (SEC-12).
    /// </summary>
    private const string SqlServer = "SQL Server";

    /// <summary>
    /// <c>ExportParts(file, format)</c> for every part, as S24 r11 ran it: XML 2 s and 5 MB, EDZ 44 s and 128 MB for the
    /// 464 parts of the sample database. Given part numbers are looked up with <c>GetPartVariants</c>, every variant of
    /// each, since <c>GetPart</c> takes the first variant only (EPLAN XML docs), then exported as a list.
    /// </summary>
    public PartsExport ExportParts(IReadOnlyList<string>? partNumbers, MasterDataFormat format, string? file)
    {
        MainThread.Assert();
        string selected = Eplan29Compat.SelectedPartsDatabasePath();
        try
        {
            using MDPartsDatabase database = new MDPartsManagement().OpenDatabase() ?? throw new InvalidOperationException("EPLAN opened no parts database.");
            try
            {
                var found = new PartsExport { Database = selected };
                MDPart[] all = database.Parts;
                if (partNumbers is null)
                {
                    found.VariantCount = all.Length;
                    found.PartCount = all.Select(part => part.PartNr).Distinct(StringComparer.Ordinal).Count();
                }
                else
                {
                    var wanted = new HashSet<string>(partNumbers, StringComparer.Ordinal);
                    MDPart[] matched = all.Where(p => wanted.Contains(p.PartNr)).ToArray();
                    foreach (string pn in partNumbers)
                    {
                        if (!matched.Any(m => string.Equals(m.PartNr, pn, StringComparison.Ordinal)))
                        {
                            found.Missing.Add(pn);
                        }
                    }
                    found.VariantCount = matched.Length;
                    found.PartCount = partNumbers.Count - found.Missing.Count;
                }
                if (file is not null)
                {
                    if (format == MasterDataFormat.Edz)
                    {
                        throw new BridgeErrorException(ErrorReason.CapabilityMissing, "Direct EDZ export via MDPartsDatabase.ExportParts is not available in EPLAN 2.9 SP1; use XML or EPLAN UI.");
                    }
                    using var ctx = new ActionCallingContext();
                    ctx.AddParameter("TYPE", "EXPORT");
                    ctx.AddParameter("EXPORTFILE", file);
                    ctx.AddParameter("FORMAT", "XPamExportXml");
                    using (new QuietModeStep(QuietModes.ShowNoDialogs))
                    {
                        var act = new ActionManager().FindAction("partslist");
                        if (act is null || !act.Execute(ctx))
                        {
                            throw new BridgeErrorException(ErrorReason.CapabilityMissing, "EPLAN 2.9 SP1 MDPartsDatabase.ExportParts API is unavailable; use eplan_eng_parts_resolve for .mdb/.xml parts access.");
                        }
                    }
                }
                return found;
            }
            finally
            {
                database.Close();
            }
        }
        catch (BridgeErrorException) { throw; }
        catch (Exception ex) when (IsEplanFailure(ex))
        {
            WriteExceptionDiagnostics.Report(ex);
            throw Failed(
                file is null ? "EPLAN could not open or read its parts database" : "EPLAN could not export its parts database, so no files were kept",
                "the configured database in EPLAN's parts management",
                ex);
        }
    }

    public string TranslationDatabase()
    {
        MainThread.Assert();
        return Eplan29Compat.SelectedTranslationDatabasePath();
    }

    /// <summary>
    /// <c>Translate.ExportDatabaseTexts(file, converter)</c>, as S24 r11 ran it on the configured database: XML 0.68 s
    /// and 2.8 MB, tab-separated 0.76 s and 2.1 MB, the database unchanged. True means no error (EPLAN XML docs).
    /// </summary>
    public bool ExportTranslations(string file, MasterDataFormat format)
    {
        MainThread.Assert();
        try
        {
            using var translate = new Translate();
            using (new QuietModeStep(QuietModes.ShowNoDialogs))
            {
                return translate.ExportDatabaseTexts(file, format == MasterDataFormat.Xml ? XmlConverter : TabConverter);
            }
        }
        catch (Exception ex) when (IsEplanFailure(ex))
        {
            WriteExceptionDiagnostics.Report(ex);
            throw Failed("EPLAN could not export its translation database, so no files were kept", "the translation database in EPLAN's settings", ex);
        }
    }



    /// <summary>What EPLAN throws for a database it cannot open or an export it cannot write; what the exception mapper knows (a missing licence) stays for it.</summary>
    private static bool IsEplanFailure(Exception ex) =>
        ex is BaseException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or IOException
        && new EplanExceptionMapper().Map(ex) is null;

    private static BridgeErrorException Failed(string what, string check, Exception ex)
    {
        var failed = new BridgeErrorException(
            ErrorReason.EplanOperationFailed,
            $"{what}. metadata.eplanMessage has EPLAN's message; ask the engineer to check {check}.",
            ex);
        failed.Error.Metadata = new Dictionary<string, string> { ["eplanMessage"] = EplanConnectionGenerator.ForModel(ex.Message) };
        return failed;
    }
}
