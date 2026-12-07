using System.Text;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Audit;

/// <summary>The <c>litespec ui audit</c> command: audits the rendered pages in a browser.</summary>
/// <follows>litespec/core/release#report-verification-exactly</follows>
static class AuditCommand
{
    /// <summary>Runs the audit: collects the routes, visits each in a browser, and writes the report.</summary>
    /// <param name="args">The command arguments after the subcommand.</param>
    /// <returns>The exit code: 0 for no findings, 1 for findings with --fail-on blocking, 2 for a usage error.</returns>
    public static int Run(string[] args)
    {
        var parsed = CliArgs.Parse(
            args,
            [],
            ["--root", "--base-url", "--routes", "--widths", "--schemes", "--states", "--storage-state", "--out", "--fail-on", "--primary-selector", "--browser", "--sensors"],
            maxPositionals: 0);

        if (parsed.Help)
        {
            CliHost.Out.WriteLine(UiCommand.Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, UiCommand.Usage, json: false);
        }

        var (options, optionsError) = AuditOptions.Parse(parsed);

        if (options is null)
        {
            return CommandFailure.UsageError(optionsError!, UiCommand.Usage, json: false);
        }

        var config = ConsumerRoot.Open(options.Root, json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var context = ReadRoutesAndMetadata(config, options, out var routesExit);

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
                return CommandFailure.UsageError($"Storage state file '{storageOption}' does not exist.", UiCommand.Usage, json: false);
            }
        }

        string? browserFull = null;

        if (enrichedOptions.Browser is { } browserOption)
        {
            browserFull = FullPath(browserOption);

            if (!File.Exists(browserFull))
            {
                return CommandFailure.UsageError($"Browser '{browserOption}' does not exist.", UiCommand.Usage, json: false);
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
            AuditCheckResult.Write(config, routes, findings);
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
    /// <param name="exitCode">The exit code for the caller to return when the routes cannot be read.</param>
    /// <returns>The routes with enriched options, or null when the routes cannot be read.</returns>
    static (IReadOnlyList<AuditRoute> Routes, AuditOptions Options)? ReadRoutesAndMetadata(
        ConsumerConfig config,
        AuditOptions options,
        out int exitCode)
    {
        exitCode = 0;

        if (options.RoutesFile is { } routesOption)
        {
            var routesPath = FullPath(routesOption);

            if (!File.Exists(routesPath))
            {
                exitCode = CommandFailure.UsageError($"Routes file '{routesOption}' does not exist.", UiCommand.Usage, json: false);
                return null;
            }

            var (fromFile, routesError) = AuditRoutes.ReadFile(routesPath);

            if (fromFile is null)
            {
                exitCode = CommandFailure.UsageError(routesError!, UiCommand.Usage, json: false);
                return null;
            }

            var routePageTypes = new Dictionary<string, string>(AuditRoutes.ReadPageTypes(routesPath), StringComparer.Ordinal);
            var (defaultLang, langsByRoute, recordPageTypes, templateRecords) = TryReadRecordMetadata(config);

            foreach (var pair in recordPageTypes)
            {
                routePageTypes.TryAdd(pair.Key, pair.Value);
            }

            FillParameterizedPageTypes(routePageTypes, fromFile, templateRecords);

            var enriched = options with
            {
                DefaultLanguage = defaultLang,
                PageTypesByRoute = routePageTypes,
                LanguagesByRoute = langsByRoute,
                Policy = AuditPolicy.Build(config, templateRecords),
            };

            return (fromFile, enriched);
        }

        var read = RecordReader.Read(config);

        if (read.Problems is [var first, ..])
        {
            exitCode = CommandFailure.Fail($"Cannot read the records: {first.Message}", json: false, code: 1);
            return null;
        }

        var collectedRoutes = AuditRoutes.Collect(read.Records);
        var (recordDefaultLang, recordLangsByRoute, collectedPageTypes) = ExtractMetadata(config, read.Records);
        var pageTypes = new Dictionary<string, string>(collectedPageTypes, StringComparer.Ordinal);

        FillParameterizedPageTypes(pageTypes, collectedRoutes, read.Records);

        return (collectedRoutes, options with
        {
            DefaultLanguage = recordDefaultLang,
            PageTypesByRoute = pageTypes,
            LanguagesByRoute = recordLangsByRoute,
            Policy = AuditPolicy.Build(config, read.Records),
        });
    }

    /// <summary>Fills the page types of audited routes that name no exact record: a concrete route reads the parameterized screen template naming it.</summary>
    /// <param name="pageTypes">The page types by route, filled in place.</param>
    /// <param name="routes">The audited routes.</param>
    /// <param name="records">The loaded project records.</param>
    static void FillParameterizedPageTypes(Dictionary<string, string> pageTypes, IReadOnlyList<AuditRoute> routes, IReadOnlyList<Record> records)
    {
        foreach (var route in routes)
        {
            if (!pageTypes.ContainsKey(route.Path) && MatchParameterizedPageType(records, route.Path) is { } pageType)
            {
                pageTypes[route.Path] = pageType;
            }
        }
    }

    /// <summary>Reads the page type of the parameterized screen record naming a concrete route, or null when no template names it.</summary>
    /// <param name="records">The loaded project records.</param>
    /// <param name="route">The audited concrete route.</param>
    /// <returns>The page type of the first screen record whose template names the route, or null.</returns>
    internal static string? MatchParameterizedPageType(IReadOnlyList<Record> records, string route)
    {
        foreach (var record in records
            .Where(record => !record.Derived && !record.IsEntry && record.Type == RecordTypes.Screen)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var template = record.Field(RecordFields.Route);
            var pageType = record.Field(RecordFields.PageType);

            if (template is { Length: > 0 }
                && pageType is { Length: > 0 }
                && AuditRoutes.HasParameters(template)
                && RouteMatchesTemplate(template, route))
            {
                return pageType;
            }
        }

        return null;
    }

    /// <summary>Whether a parameterized screen route template names a concrete route: the same segments, with each parameter taking one segment.</summary>
    /// <param name="template">The screen record route, holding a parameter the audit cannot fill.</param>
    /// <param name="route">The audited concrete route.</param>
    /// <returns>True when every template segment is literal-equal or a parameter for its route segment.</returns>
    internal static bool RouteMatchesTemplate(string template, string route)
    {
        var templateSegments = template.Split('/');
        var routeSegments = route.Split('/');

        if (templateSegments.Length != routeSegments.Length)
        {
            return false;
        }

        for (var index = 0; index < templateSegments.Length; index++)
        {
            if (!string.Equals(templateSegments[index], routeSegments[index], StringComparison.Ordinal)
                && !AuditRoutes.HasParameters(templateSegments[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Attempts to read entry-point languages and screen page types from records without failing a routes-file run.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The default language, languages by route, page types by route, and the loaded records for template matching.</returns>
    static (string? DefaultLanguage, IReadOnlyDictionary<string, string> LanguagesByRoute, IReadOnlyDictionary<string, string> PageTypesByRoute, IReadOnlyList<Record> Records) TryReadRecordMetadata(
        ConsumerConfig config)
    {
        var read = RecordReader.Read(config);

        if (read.Problems.Count > 0)
        {
            return (null, new Dictionary<string, string>(StringComparer.Ordinal), new Dictionary<string, string>(StringComparer.Ordinal), []);
        }

        var (defaultLanguage, languagesByRoute, pageTypes) = ExtractMetadata(config, read.Records);

        return (defaultLanguage, languagesByRoute, pageTypes, read.Records);
    }

    /// <summary>Extracts the default entry-point language and per-route page types and languages from loaded records.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="records">The loaded project records.</param>
    /// <returns>The default language, languages by route, and page types by route.</returns>
    static (string? DefaultLanguage, IReadOnlyDictionary<string, string> LanguagesByRoute, IReadOnlyDictionary<string, string> PageTypesByRoute) ExtractMetadata(
        ConsumerConfig config,
        IReadOnlyList<Record> records)
    {
        var pageTypes = AuditRoutes.CollectPageTypes(records);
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

        return (defaultLanguage, languagesByRoute, pageTypes);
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
