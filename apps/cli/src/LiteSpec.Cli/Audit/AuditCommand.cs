using System.Text;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Audit;

/// <summary>The <c>litespec verify --ui</c> lane: audits the rendered pages in a browser.</summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
static class AuditCommand
{
    /// <summary>The usage text for the browser UI audit lane.</summary>
    public const string Usage = """
        Usage: litespec verify --ui --base-url <url> [--root <folder>] [--routes <file>] [--widths <list>] [--schemes <list>] [--states <list>] [--storage-state <file>] [--out <dir>] [--fail-on blocking|none] [--browser <path>] [--concurrency <count>] [--help]

        Audits the rendered pages in a browser: visits each route at each width in each scheme,
        runs the health script after load, and writes screenshots with audit.json.

        Exit codes: 0 no finding or --fail-on none, 1 a finding with --fail-on blocking, no browser, or unreadable page, 2 invalid options or missing project file.
        """;
    /// <summary>Runs the audit: collects the routes, visits each in a browser, and writes the report.</summary>
    /// <param name="args">The command arguments after the subcommand.</param>
    /// <returns>The exit code: 0 for no findings, 1 for findings with --fail-on blocking, 2 for a usage error.</returns>
    public static int Run(string[] args) => Run(args, preResolvedValues: null);

    /// <summary>Runs the audit with verify values the caller already resolved, so <c>verify.valuesFrom</c> does not run again.</summary>
    /// <param name="args">The command arguments after the subcommand.</param>
    /// <param name="preResolvedValues">The resolved <c>verify.values</c> and <c>verify.valuesFrom</c> values, or null to resolve them only when a parameterized route stays unresolved.</param>
    /// <returns>The exit code: 0 for no findings, 1 for findings with --fail-on blocking, 2 for a usage error.</returns>
    internal static int Run(string[] args, IReadOnlyDictionary<string, string>? preResolvedValues)
    {
        var parsed = CliArgs.Parse(
            args,
            [],
            ["--root", "--base-url", "--routes", "--widths", "--schemes", "--states", "--storage-state", "--out", "--fail-on", "--browser", "--concurrency"],
            maxPositionals: 0);

        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        var (options, optionsError) = AuditOptions.Parse(parsed);

        if (options is null)
        {
            return CommandFailure.UsageError(optionsError!, Usage, json: false);
        }

        var config = ConsumerRoot.Open(options.Root, json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var context = ReadRoutesAndMetadata(config, options, preResolvedValues, out var routesExit);

        if (context is null)
        {
            return routesExit;
        }

        var (routes, enrichedOptions) = context.Value;

        if (routes.Count == 0)
        {
            CliHost.Out.WriteLine("No routes to audit.");
            return 0;
        }

        string? storageFull = null;

        if (enrichedOptions.StorageState is { } storageOption)
        {
            storageFull = FullPath(storageOption);

            if (!File.Exists(storageFull))
            {
                return CommandFailure.UsageError($"Storage state file '{storageOption}' does not exist.", Usage, json: false);
            }
        }

        string? browserFull = null;

        if (enrichedOptions.Browser is { } browserOption)
        {
            browserFull = FullPath(browserOption);

            if (!File.Exists(browserFull))
            {
                return CommandFailure.UsageError($"Browser '{browserOption}' does not exist.", Usage, json: false);
            }
        }

        var outDir = FullPath(enrichedOptions.Out);

        try
        {
            Directory.CreateDirectory(outDir);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return CommandFailure.Fail($"Cannot write '{enrichedOptions.Out}': {exception.Message}", json: false, code: 1);
        }

        string script;

        try
        {
            script = ReadScript();
        }
        catch (InvalidOperationException exception)
        {
            return CommandFailure.Fail(exception.Message, json: false, code: 1);
        }

        AuditBrowser.Run? run;

        try
        {
            run = AuditBrowser.RunAsync(enrichedOptions with { StorageState = storageFull, Browser = browserFull }, routes, script, outDir).GetAwaiter().GetResult();
        }
        catch (InvalidOperationException exception)
        {
            return CommandFailure.Fail(exception.Message, json: false, code: 1);
        }

        if (run is null)
        {
            return CommandFailure.Fail(
                "No browser is available. Install Google Chrome, Microsoft Edge, or Chromium, or pass --browser <path>, and run the audit again.",
                json: false,
                code: 1);
        }

        var findings = AuditReport.Merge(run.Raw, routes);

        foreach (var finding in findings)
        {
            CliHost.Out.WriteLine(AuditReport.Line(finding));
        }

        var reportPath = Path.Combine(outDir, AuditReport.ReportFileName);

        try
        {
            File.WriteAllText(
                reportPath,
                CliJson.Serialize(AuditReport.AsJson(
                    enrichedOptions.BaseUrl,
                    routes,
                    enrichedOptions.Widths,
                    enrichedOptions.Schemes,
                    findings,
                    run.Screenshots,
                    enrichedOptions.States)),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return CommandFailure.Fail($"Cannot write '{reportPath}': {exception.Message}", json: false, code: 1);
        }

        try
        {
            AuditCheckResult.Write(config, routes, findings, run.Notes ?? []);
        }
        catch (InvalidOperationException exception)
        {
            return CommandFailure.Fail(exception.Message, json: false, code: 1);
        }

        if (findings.Count == 0)
        {
            CliHost.Out.WriteLine($"No findings across {routes.Count} routes.");
        }
        else
        {
            CliHost.Out.WriteLine();
            CliHost.Out.WriteLine($"{findings.Count} findings across {routes.Count} routes.");
        }

        CliHost.Out.WriteLine($"Wrote {reportPath} ({run.Screenshots.Count} screenshots).");

        var blocking = findings.Count(finding => AuditCheckResult.IsBlocking(config, finding.Sensor));

        return blocking > 0 && enrichedOptions.FailOn == "blocking" ? 1 : 0;
    }

    /// <summary>Reads the audited routes and record metadata (page types and default languages).</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="options">The parsed audit options.</param>
    /// <param name="preResolvedValues">The resolved verify values the caller passes, or null to resolve them only when a parameterized route stays unresolved.</param>
    /// <param name="exitCode">The exit code for the caller to return when the routes cannot be read.</param>
    /// <returns>The routes with enriched options, or null when the routes cannot be read.</returns>
    static (IReadOnlyList<AuditRoute> Routes, AuditOptions Options)? ReadRoutesAndMetadata(
        ConsumerConfig config,
        AuditOptions options,
        IReadOnlyDictionary<string, string>? preResolvedValues,
        out int exitCode)
    {
        exitCode = 0;

        if (options.RoutesFile is { } routesOption)
        {
            var routesPath = FullPath(routesOption);

            if (!File.Exists(routesPath))
            {
                exitCode = CommandFailure.UsageError($"Routes file '{routesOption}' does not exist.", Usage, json: false);
                return null;
            }

            var (fromFile, routesError) = AuditRoutes.ReadFile(routesPath);

            if (fromFile is null)
            {
                exitCode = CommandFailure.UsageError(routesError!, Usage, json: false);
                return null;
            }

            var (defaultLang, langsByRoute) = TryReadRecordMetadata(config);

            var enriched = options with
            {
                DefaultLanguage = defaultLang,
                LanguagesByRoute = langsByRoute,
                Policy = AuditPolicy.Build(config),
            };

            return (fromFile, enriched);
        }

        var read = RecordReader.Read(config);

        if (read.Problems is [var first, ..])
        {
            exitCode = CommandFailure.Fail($"Cannot read the records: {first.Message}", json: false, code: 1);
            return null;
        }

        var (collectedRoutes, routeWarnings) = AuditRoutes.CollectWithWarnings(read.Records, read.Records, preResolvedValues);

        if (preResolvedValues is null
            && routeWarnings.Count > 0
            && ResolveVerifyValues(config, options) is { } verifyValues)
        {
            (collectedRoutes, routeWarnings) = AuditRoutes.CollectWithWarnings(read.Records, read.Records, verifyValues);
        }

        foreach (var warning in routeWarnings)
        {
            CliHost.Error.WriteLine($"warning: {warning}");
        }
        var (recordDefaultLang, recordLangsByRoute) = ExtractMetadata(config, read.Records);

        return (collectedRoutes, options with
        {
            DefaultLanguage = recordDefaultLang,
            LanguagesByRoute = recordLangsByRoute,
            Policy = AuditPolicy.Build(config),
        });
    }

    /// <summary>Resolves the verify values for route parameters, or null when the project declares none.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="options">The parsed audit options.</param>
    /// <returns>The merged <c>verify.values</c> and <c>verify.valuesFrom</c> values, the fixed values when the values command cannot run, or null when the project declares no verify values.</returns>
    static IReadOnlyDictionary<string, string>? ResolveVerifyValues(ConsumerConfig config, AuditOptions options)
    {
        if (config.Verify.Values.Count == 0 && string.IsNullOrWhiteSpace(config.Verify.ValuesFrom))
        {
            return null;
        }

        try
        {
            return VerifyValues.Of(config, config.Verify.BaseUrl ?? options.BaseUrl);
        }
        catch (ProbeUnreachableException exception)
        {
            CliHost.Error.WriteLine($"warning: {exception.Message} Falling back to verify.values for route parameters.");
            return config.Verify.Values;
        }
    }

    /// <summary>Attempts to read entry-point languages from records without failing a routes-file run.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The default language and languages by route.</returns>
    static (string? DefaultLanguage, IReadOnlyDictionary<string, string> LanguagesByRoute) TryReadRecordMetadata(
        ConsumerConfig config)
    {
        var read = RecordReader.Read(config);

        if (read.Problems.Count > 0)
        {
            return (null, new Dictionary<string, string>(StringComparer.Ordinal));
        }

        return ExtractMetadata(config, read.Records);
    }

    /// <summary>Extracts the default entry-point language and per-route languages from loaded records.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="records">The loaded project records.</param>
    /// <returns>The default language and languages by route.</returns>
    static (string? DefaultLanguage, IReadOnlyDictionary<string, string> LanguagesByRoute) ExtractMetadata(
        ConsumerConfig config,
        IReadOnlyList<Record> records)
    {
        var entryPointDefaultLanguages = new Dictionary<string, string>(StringComparer.Ordinal);
        string? defaultLanguage = null;

        var preferredEntryPoints = config.Frontends
            .Select(frontend => frontend.EntryPoint)
            .Where(id => id is { Length: > 0 })
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        foreach (var point in records
            .Where(record => record.Type == RecordTypes.EntryPoint
                && string.Equals(record.Field(RecordFields.Kind), "browser", StringComparison.Ordinal))
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var languages = point.Strings(RecordFields.Languages);

            if (languages.Count == 0)
            {
                continue;
            }

            var first = languages[0].Trim();

            if (first.Length == 0)
            {
                continue;
            }

            entryPointDefaultLanguages[point.Id] = first;

            if (preferredEntryPoints.Count == 0 || preferredEntryPoints.Contains(point.Id))
            {
                defaultLanguage ??= first;
            }
        }

        defaultLanguage ??= entryPointDefaultLanguages.Values.FirstOrDefault();

        var languagesByRoute = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var screen in records.Where(record => !record.Derived && !record.IsEntry && record.Type == RecordTypes.Screen))
        {
            var route = screen.Field(RecordFields.Route);

            if (route is not { Length: > 0 } || AuditRoutes.HasParameters(route))
            {
                continue;
            }

            if (Identifiers.TrySplit(screen.Id, out _, out var home, out _)
                && home is { Length: > 0 }
                && entryPointDefaultLanguages.TryGetValue($"{RecordTypes.EntryPoint}/{home}", out var lang))
            {
                languagesByRoute.TryAdd(route, lang);
            }
        }

        return (defaultLanguage, languagesByRoute);
    }

    /// <summary>The absolute path of an option value: as written when absolute, else under the working directory.</summary>
    /// <param name="path">The option value.</param>
    /// <returns>The absolute path.</returns>
    static string FullPath(string path) =>
        Path.IsPathFullyQualified(path) ? path : Path.Combine(CliHost.WorkingDirectory, path);

    /// <summary>Reads the embedded audit script.</summary>
    /// <returns>The script text.</returns>
    static string ReadScript()
    {
        using var stream = typeof(AuditCommand).Assembly.GetManifestResourceStream("LiteSpec.Audit.audit.js")
            ?? throw new InvalidOperationException("Missing embedded asset 'audit.js'.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
