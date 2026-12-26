using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace EplanMcp.Host.Tools;

internal sealed class EngineeringToolResult
{
    public bool Ok { get; set; }
    public int ExitCode { get; set; }
    public string Command { get; set; } = string.Empty;
    public JsonNode? Data { get; set; }
    public string? Stdout { get; set; }
    public string? Stderr { get; set; }
}

/// <summary>
/// Fused EPLAN 2.9 SP1 engineering workflow tools combining SuperWater925/eplan-engineering-skill
/// (R01 intake, Data Portal matching, native 2.9.4 .mdb parts lookup, R05 DSL project builder,
/// independent native verify-all, and PyMuPDF visual PDF QA) directly inside EplanMcp.Host.
/// </summary>
[McpServerToolType]
internal sealed class EngineeringTools
{
    public const string PartsSearchMdbTool = "eplan_eng_parts_search_mdb";
    public const string DataPortalMatchTool = "eplan_eng_dataportal_match";
    public const string PartsResolveTool = "eplan_eng_parts_resolve";
    public const string CatalogQueryTool = "eplan_eng_catalog_query";
    public const string R01TemplateTool = "eplan_eng_r01_template";
    public const string R01InspectTool = "eplan_eng_r01_inspect";
    public const string R01CompileTool = "eplan_eng_r01_compile";
    public const string DslBuildTool = "eplan_eng_dsl_build";
    public const string VerifyAllTool = "eplan_eng_verify_all";
    public const string PdfQaTool = "eplan_eng_pdf_qa";

    private static string EngineeringRoot()
    {
        string? env = Environment.GetEnvironmentVariable("EPLAN29_ENGINEERING_ROOT");
        if (!string.IsNullOrWhiteSpace(env) && Directory.Exists(env))
        {
            return env;
        }

        string candidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "engineering"));
        if (Directory.Exists(candidate))
        {
            return candidate;
        }

        return Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".gemini", "antigravity", "scratch", "eplan29-mcp", "engineering"));
    }

    private static string PythonExe()
    {
        string venv = Path.Combine(EngineeringRoot(), ".venv", "Scripts", "python.exe");
        return File.Exists(venv) ? venv : "python";
    }

    private static string LauncherExe() => Path.Combine(EngineeringRoot(), "local-bin", "EplanApiLauncher.exe");

    private static string ScriptPath(string name) => Path.Combine(EngineeringRoot(), "scripts", name);

    private static async Task<CallToolResult> RunProcessAsync(
        string fileName,
        IReadOnlyList<string> args,
        string label,
        int timeoutSeconds,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(fileName) && !fileName.Equals("python", StringComparison.OrdinalIgnoreCase))
        {
            return ToolResults.Success(
                $"{label} failed: executable not found at {fileName}.",
                new EngineeringToolResult { Ok = false, ExitCode = -1, Command = fileName, Stderr = $"File not found: {fileName}" });
        }

        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true,
            WorkingDirectory = EngineeringRoot(),
        };
        process.StartInfo.Environment["PYTHONUTF8"] = "1";
        process.StartInfo.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        foreach (string arg in args)
        {
            process.StartInfo.ArgumentList.Add(arg);
        }

        process.Start();
        process.StandardInput.Close();

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        try
        {
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return ToolResults.Success(
                $"{label} timed out after {timeoutSeconds}s.",
                new EngineeringToolResult { Ok = false, ExitCode = -2, Command = $"{fileName} {string.Join(" ", args)}", Stderr = $"Timed out after {timeoutSeconds}s." });
        }

        string outText = (await stdoutTask.ConfigureAwait(false)).Trim();
        string errText = (await stderrTask.ConfigureAwait(false)).Trim();
        JsonNode? parsed = TryParseJson(outText);
        bool ok = process.ExitCode == 0;
        var payload = new EngineeringToolResult
        {
            Ok = ok,
            ExitCode = process.ExitCode,
            Command = $"{Path.GetFileName(fileName)} {string.Join(" ", args)}",
            Data = parsed,
            Stdout = parsed is null ? Truncate(outText) : null,
            Stderr = string.IsNullOrEmpty(errText) ? null : Truncate(errText),
        };
        string summary = ok
            ? $"{label} completed (exit 0)."
            : $"{label} exited with code {process.ExitCode}." + (string.IsNullOrEmpty(errText) ? string.Empty : $" {Truncate(errText, 300)}");
        return ToolResults.Success(summary, payload);
    }

    private static JsonNode? TryParseJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        string trimmed = text.Trim();
        if (!(trimmed.StartsWith('{') || trimmed.StartsWith('[')))
        {
            return null;
        }
        try
        {
            return JsonNode.Parse(trimmed);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Truncate(string text, int max = 16000) =>
        text.Length <= max ? text : text[..max] + "\n... [truncated]";

    [McpServerTool(
        Name = PartsSearchMdbTool,
        Title = "Search local EPLAN 2.9 .mdb parts database",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Read-only search against the local EPLAN 2.9 SP1 MS Access parts database (default ESS_part001.mdb) via 64-bit ODBC. " +
        "Works even when EPLAN is closed. Returns part numbers, manufacturers, type/order numbers, descriptions, 2D/3D macros, and dimensions.")]
    public static Task<CallToolResult> PartsSearchMdbAsync(
        [Description("Keyword matched across partnr, typenr, ordernr, manufacturer, and descriptions.")] string query = "",
        [Description("Optional manufacturer/supplier filter.")] string manufacturer = "",
        [Description("Optional exact or partial EPLAN partnr filter.")] string partnr = "",
        [Description("Optional explicit path to a .mdb parts database; defaults to E:\\Users\\Public\\EPLAN\\Data\\部件\\FAS\\ESS_part001.mdb.")] string mdb_path = "",
        [Description("Maximum rows to return (1-200, default 30).")] int limit = 30,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { ScriptPath("query_mdb_parts.py"), "--limit", Math.Clamp(limit, 1, 200).ToString(CultureInfo.InvariantCulture) };
        if (!string.IsNullOrWhiteSpace(query)) { args.AddRange(["--query", query]); }
        if (!string.IsNullOrWhiteSpace(manufacturer)) { args.AddRange(["--manufacturer", manufacturer]); }
        if (!string.IsNullOrWhiteSpace(partnr)) { args.AddRange(["--partnr", partnr]); }
        if (!string.IsNullOrWhiteSpace(mdb_path)) { args.AddRange(["--mdb", mdb_path]); }
        return RunProcessAsync(PythonExe(), args, "Local .mdb parts search", 30, cancellationToken);
    }

    [McpServerTool(
        Name = DataPortalMatchTool,
        Title = "Match part model against EPLAN Data Portal",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = true,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Queries the public EPLAN Data Portal catalog (CN or Global, 40+ industrial brands) to verify exact part numbers, " +
        "order numbers, variants, and whether an official 2D macro is available. Works without EPLAN running.")]
    public static Task<CallToolResult> DataPortalMatchAsync(
        [Description("Exact manufacturer model / order number (e.g. 'NDR-120-24', '6ES7511-1AK02-0AB0').")] string model,
        [Description("Brand name or canonical code (e.g. 'SIE', 'SE', 'PXC', 'ABB', 'OMRON', 'MW', 'INO', 'MIT').")] string brand = "",
        [Description("Portal region: 'cn' (default) or 'global'.")] string region = "cn",
        [Description("Also check whether official 2D schematic/panel macros exist (default true).")] bool check_2d = true,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { ScriptPath("partscheck_match.py"), "--model", model, "--region", region == "global" ? "global" : "cn" };
        if (!string.IsNullOrWhiteSpace(brand)) { args.AddRange(["--brand", brand]); }
        if (check_2d) { args.Add("--check-2d"); }
        return RunProcessAsync(PythonExe(), args, "EPLAN Data Portal match", 60, cancellationToken);
    }

    [McpServerTool(
        Name = PartsResolveTool,
        Title = "Resolve R01 workbook parts and 2D macros",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = true,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Resolves all BOM parts from an R01 Excel workbook against local parts exports (.xml/.alk) and EPLAN Data Portal. " +
        "Strictly refuses silent procedural fallback unless user_approved_procedural=true (exit code 3 means missing official macro requires user decision).")]
    public static Task<CallToolResult> PartsResolveAsync(
        [Description("Path to R01 Excel workbook (.xlsx).")] string workbook_path,
        [Description("Output JSON path for resolved-parts.json.")] string output_json,
        [Description("Optional local parts XML/SQLite database path (e.g. E:\\Users\\Public\\EPLAN\\Data\\部件\\FAS\\parts.xml).")] string parts_db = "",
        [Description("Optional output directory for 2D macros.")] string macro_out_dir = "",
        [Description("Portal region: 'cn' (default) or 'global'.")] string region = "cn",
        [Description("Allow procedural vector 2D macro generation ONLY after explicit user authorization (default false).")] bool user_approved_procedural = false,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string>
        {
            ScriptPath("resolve_parts.py"),
            "--workbook", workbook_path,
            "--output", output_json,
            "--region", region == "global" ? "global" : "cn",
        };
        if (!string.IsNullOrWhiteSpace(parts_db)) { args.AddRange(["--parts-db", parts_db]); }
        if (!string.IsNullOrWhiteSpace(macro_out_dir)) { args.AddRange(["--macro-out-dir", macro_out_dir]); }
        if (user_approved_procedural) { args.Add("--user-approved-procedural"); }
        return RunProcessAsync(PythonExe(), args, "Resolve R01 parts", 180, cancellationToken);
    }

    [McpServerTool(
        Name = CatalogQueryTool,
        Title = "Query IEC symbol cheatsheet and brand pinout presets",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Queries the built-in industrial automation catalogs: 40 brand pinout presets (Siemens, Schneider, Inovance, Omron, Pilz, etc.), " +
        "37 IEC symbols / 55 variants cheatsheet, and 28 starter BOM parts.")]
    public static Task<CallToolResult> CatalogQueryAsync(
        [Description("Optional catalog section: 'symbol-cheatsheet', 'presets', or 'starter-bom'.")] string section = "",
        [Description("Optional brand code or name (e.g. 'INO', 'SIE', 'SE', 'MW').")] string brand = "",
        [Description("Optional category filter (e.g. 'plc', 'servo', 'psu', 'safety', 'harness', 'breaker').")] string category = "",
        [Description("Optional IEC symbol name filter (e.g. 'QL3', 'SL3', 'M3_1', 'K').")] string symbol = "",
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { ScriptPath("query_catalog.py") };
        string normalized = section.Trim().ToLowerInvariant();
        if (normalized is "symbol-cheatsheet" or "symbols" or "symbol") { args.Add("--symbol-cheatsheet"); }
        else if (normalized is "presets" or "pinouts") { args.Add("--presets"); }
        else if (normalized is "starter-bom" or "bom") { args.Add("--starter-bom"); }
        else if (!string.IsNullOrWhiteSpace(symbol)) { args.Add("--symbol-cheatsheet"); }
        if (!string.IsNullOrWhiteSpace(brand)) { args.AddRange(["--brand", brand]); }
        if (!string.IsNullOrWhiteSpace(category)) { args.AddRange(["--category", category]); }
        if (!string.IsNullOrWhiteSpace(symbol)) { args.AddRange(["--symbol", symbol]); }
        return RunProcessAsync(PythonExe(), args, "Catalog query", 30, cancellationToken);
    }

    [McpServerTool(
        Name = R01TemplateTool,
        Title = "Generate 15-sheet R01 electrical intake Excel template",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Creates a standard 15-sheet R01 industrial automation electrical engineering intake Excel workbook (.xlsx) " +
        "covering power distribution, PLC I/O, drives, field loops, safety, cables, terminals, and panel layout.")]
    public static Task<CallToolResult> R01TemplateAsync(
        [Description("Destination path for the generated .xlsx file.")] string output_xlsx,
        CancellationToken cancellationToken = default)
    {
        return RunProcessAsync(PythonExe(), [ScriptPath("generate_intake_template.py"), "--output", output_xlsx], "Generate R01 template", 30, cancellationToken);
    }

    [McpServerTool(
        Name = R01InspectTool,
        Title = "Inspect and validate R01 intake workbook",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Validates an R01 electrical engineering Excel workbook for schema completeness, cross-sheet reference integrity, " +
        "power tree consistency, and procurement model coverage.")]
    public static Task<CallToolResult> R01InspectAsync(
        [Description("Path to R01 Excel workbook (.xlsx).")] string workbook_path,
        [Description("Check cross-sheet references (default true).")] bool check_refs = true,
        [Description("Enable strict validation mode (default false).")] bool strict = false,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { ScriptPath("inspect_intake.py"), "--workbook", workbook_path };
        if (check_refs) { args.Add("--check-refs"); }
        if (strict) { args.Add("--strict"); }
        return RunProcessAsync(PythonExe(), args, "Inspect R01 intake", 45, cancellationToken);
    }

    [McpServerTool(
        Name = R01CompileTool,
        Title = "Compile R01 workbook to project blueprint and check it",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Compiles an R01 Excel workbook into a declarative schemaVersion=1 project-blueprint.json (no custom C# needed) " +
        "and immediately runs check_blueprint.py preflight validation on the generated blueprint.")]
    public static async Task<CallToolResult> R01CompileAsync(
        [Description("Path to R01 Excel workbook (.xlsx).")] string workbook_path,
        [Description("Destination path for project-blueprint.json.")] string output_blueprint,
        CancellationToken cancellationToken = default)
    {
        CallToolResult compiled = await RunProcessAsync(
            PythonExe(),
            [ScriptPath("compile_r01_to_blueprint.py"), "--workbook", workbook_path, "--output", output_blueprint],
            "Compile R01 to blueprint",
            60,
            cancellationToken).ConfigureAwait(false);

        if (!File.Exists(output_blueprint))
        {
            return compiled;
        }

        return await RunProcessAsync(
            PythonExe(),
            [ScriptPath("check_blueprint.py"), "--spec", output_blueprint],
            "Validate compiled blueprint",
            30,
            cancellationToken).ConfigureAwait(false);
    }

    [McpServerTool(
        Name = DslBuildTool,
        Title = "Build native EPLAN 2.9 project from declarative DSL blueprint",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Runs the native EPLAN 2.9 SP1 EplanApiLauncher.exe build-project-dsl command to generate a full R05-benchmark " +
        "schematic & panel layout project from project-blueprint.json (with automatic pre-build backup and atomic rollback on error). " +
        "Always operate on a working copy .elk, never the sole production original.")]
    public static Task<CallToolResult> DslBuildAsync(
        [Description("Path to validated project-blueprint.json.")] string blueprint_json,
        [Description("Path to target working copy EPLAN project (.elk).")] string project_elk,
        [Description("Destination path for build report JSON.")] string report_json,
        [Description("Optional path to resolved-parts.json.")] string resolved_parts_json = "",
        [Description("Optional directory containing 2D macros (.ema).")] string macro_dir = "",
        [Description("Run standard EPLAN reports after building pages (default false).")] bool run_reports = false,
        [Description("Allow procedural vector fallback ONLY after explicit user authorization (default false).")] bool allow_procedural_fallback = false,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "build-project-dsl", blueprint_json, project_elk, report_json };
        if (!string.IsNullOrWhiteSpace(resolved_parts_json)) { args.AddRange(["--resolved-parts", resolved_parts_json]); }
        if (!string.IsNullOrWhiteSpace(macro_dir)) { args.AddRange(["--macro-dir", macro_dir]); }
        if (run_reports) { args.Add("--run-reports"); }
        if (allow_procedural_fallback) { args.Add("--allow-procedural-fallback"); }
        return RunProcessAsync(LauncherExe(), args, "EPLAN 2.9 DSL project build", 300, cancellationToken);
    }

    [McpServerTool(
        Name = VerifyAllTool,
        Title = "Run independent EPLAN 2.9 native readback verification",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Runs the native EPLAN 2.9 SP1 EplanApiLauncher.exe verify-all command against an .elk project to perform independent " +
        "API geometry audit, mounting panel legend verification, and optional PDF export into an output folder.")]
    public static Task<CallToolResult> VerifyAllAsync(
        [Description("Path to EPLAN project (.elk) to verify.")] string project_elk,
        [Description("Output directory for verification JSONs and PDF.")] string output_dir,
        [Description("Comma-separated tasks (default 'inspect,audit,probe-panel,export-pdf').")] string tasks = "inspect,audit,probe-panel,export-pdf",
        [Description("Delivery mode: 'design-review' (default) or 'full-release'.")] string delivery_mode = "design-review",
        CancellationToken cancellationToken = default)
    {
        var args = new List<string>
        {
            "verify-all",
            project_elk,
            output_dir,
            "--tasks", tasks,
            "--delivery-mode", delivery_mode == "full-release" ? "full-release" : "design-review",
        };
        return RunProcessAsync(LauncherExe(), args, "EPLAN 2.9 native verify-all", 240, cancellationToken);
    }

    [McpServerTool(
        Name = PdfQaTool,
        Title = "Run PDF visual QA gate or legacy PDF circuit extraction",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(EngineeringToolResult))]
    [Description(
        "Performs PyMuPDF-based visual QA on an exported schematic PDF (detecting text overlap, out-of-frame ink, blank pages, " +
        "and cross-reference jumps, outputting redline PNGs + JSON), OR extracts a structured manifest from a legacy schematic PDF when mode='extract'.")]
    public static Task<CallToolResult> PdfQaAsync(
        [Description("Path to PDF file.")] string pdf_path,
        [Description("Output directory for redlines / extracted manifest.")] string output_dir,
        [Description("Mode: 'qa' (default, visual redline QA) or 'extract' (legacy PDF pre-extraction).")] string mode = "qa",
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(mode, "extract", StringComparison.OrdinalIgnoreCase))
        {
            return RunProcessAsync(PythonExe(), [ScriptPath("extract_legacy_pdf.py"), pdf_path, "--output-dir", output_dir], "Legacy PDF extract", 120, cancellationToken);
        }

        Directory.CreateDirectory(output_dir);
        string visualJson = Path.Combine(output_dir, "visual.json");
        string redlineDir = Path.Combine(output_dir, "redlines");
        return RunProcessAsync(
            PythonExe(),
            [ScriptPath("qa_pdf_visual.py"), pdf_path, "--workers", "auto", "--redline-dir", redlineDir, "--output", visualJson],
            "PDF visual QA",
            180,
            cancellationToken);
    }
}
