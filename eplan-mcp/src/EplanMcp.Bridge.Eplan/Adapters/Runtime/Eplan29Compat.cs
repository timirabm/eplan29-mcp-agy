using global::Eplan.EplApi.Base;

namespace EplanMcp.Bridge.Eplan.Adapters;

/// <summary>
/// Compatibility helpers for EPLAN Electric P8 2.9 SP1 (2.9.4.14642).
/// </summary>
internal static class Eplan29Compat
{
    internal static string SelectedPartsDatabasePath()
    {
        try
        {
            var settings = new Settings();
            if (settings.ExistSetting("USER.PartsManagementGui.Database"))
            {
                string db = settings.GetStringSetting("USER.PartsManagementGui.Database", 0);
                if (!string.IsNullOrWhiteSpace(db))
                {
                    return db;
                }
            }
        }
        catch
        {
        }

        try
        {
            string expanded = PathMap.SubstitutePath(@"$(MD_PARTS)\ESS_part001.mdb");
            if (!string.IsNullOrWhiteSpace(expanded) && File.Exists(expanded))
            {
                return expanded;
            }
        }
        catch
        {
        }

        return @"E:\Users\Public\EPLAN\Data\部件\FAS\ESS_part001.mdb";
    }

    internal static string SelectedTranslationDatabasePath()
    {
        try
        {
            var settings = new Settings();
            if (settings.ExistSetting("USER.TrDMProject.Masterdata.Database"))
            {
                string db = settings.GetStringSetting("USER.TrDMProject.Masterdata.Database", 0);
                if (!string.IsNullOrWhiteSpace(db))
                {
                    return db;
                }
            }
        }
        catch
        {
        }

        return @"E:\Users\Public\EPLAN\Data\翻译\FAS\Translate.mdb";
    }
}
