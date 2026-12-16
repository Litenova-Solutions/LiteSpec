using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.Extensions.FileSystemGlobbing;

namespace LiteSpec.Cli.Model.Ui;

/// <summary>
///     The route coverage checks of the UI validator: every route a frontend
///     discovers is visited by its route suite, and the suite itself, as
///     <c>route-suite.json</c> or as Playwright <c>.spec.ts</c> specifications
///     stating their <c>page.goto</c> targets and screen annotations, covers
///     every non-waived screen record for the frontend.
/// </summary>
/// <follows>litespec/core/ui-verification#run-route-health-on-every-route</follows>
sealed class RouteCoverageChecks
{
    /// <summary>The state of the run.</summary>
    readonly UiSession session;

    /// <summary>A React route file extension.</summary>
    static readonly Regex ReactRouteExtension = new(@"\.(?:tsx?|jsx?)$", RegexOptions.Compiled);

    /// <summary>An ISO calendar date.</summary>
    static readonly Regex ExpiryDate = new("^[0-9]{4}-[0-9]{2}-[0-9]{2}$", RegexOptions.Compiled);

    /// <summary>A Playwright <c>page.goto</c> call with a literal first argument: a quoted string or a template literal.</summary>
    static readonly Regex GotoCall = new(@"\.goto\(\s*([\x22'`])((?:\\.|(?!\1)[^\\])*)\1", RegexOptions.Compiled);

    /// <summary>A <c>screen(...)</c> or <c>proves(...)</c> annotation call naming a screen record.</summary>
    static readonly Regex ScreenCall = new(@"\b(?:screen|proves)\(\s*([\x22'])(screen/[^\x22']+)\1\s*\)", RegexOptions.Compiled);

    /// <summary>One <c>route:</c> or <c>path:</c> property with a literal value.</summary>
    static readonly Regex RouteProperty = new(@"\b(?:route|path)\s*:\s*([\x22'])([^\x22']+)\1", RegexOptions.Compiled);

    /// <summary>One route table: an array literal assigned to a name that carries <c>route</c>.</summary>
    static readonly Regex RouteTable = new(@"\b\w*[Rr]oute\w*\s*(?::[^=\n]+)?=\s*\[([^\]]*)\]", RegexOptions.Compiled);

    /// <summary>One quoted string literal.</summary>
    static readonly Regex StringLiteral = new(@"([\x22'])([^\x22']+)\1", RegexOptions.Compiled);

    /// <summary>One template substitution hole, such as <c>${loanId}</c>.</summary>
    static readonly Regex TemplateHole = new(@"\$\{[^}]*\}", RegexOptions.Compiled);

    /// <summary>One escaped character in a quoted literal.</summary>
    static readonly Regex EscapeSequence = new(@"\\(.)", RegexOptions.Compiled);

    /// <summary>Waiver targets that waive route-suite coverage for a screen.</summary>
    static readonly HashSet<string> RouteSuiteWaiverCovers = new(StringComparer.Ordinal)
    {
        "ui-route-suite-missing",
        "litespec/core/ui-verification#run-route-health-on-every-route",
        "litespec/core/ui-verification",
    };

    /// <summary>
    ///     Initializes a new instance of the <see cref="RouteCoverageChecks"/> class.
    /// </summary>
    /// <param name="session">The state of the run.</param>
    public RouteCoverageChecks(UiSession session)
    {
        this.session = session;
    }

    // A React route is a file under src/routes with one address each, except the
    // files the router itself does not treat as addresses: the root layout, the
    // lazy half of a route, the generated route tree, and router-ignored
    // segments. The model reader states the same exclusions for the root, the
    // lazy half, and dash-prefixed segments; the generated tree stays untracked,
    // and a test colocated under routes is a test, not an address.
    /// <summary>
    ///     Every React route file under a routes directory.
    /// </summary>
    /// <param name="routes">The routes directory.</param>
    /// <returns>The route files.</returns>
    static List<string> ReactRouteFiles(string routes) =>
        FileWalk.Walk(routes, file =>
        {
            if (SourceFiles.TestDir.IsMatch(file) || SourceFiles.TestFile.IsMatch(file))
            {
                return false;
            }

            var name = Path.GetFileName(file);
            if (name.StartsWith("__root", StringComparison.Ordinal)
                || name.Contains(".lazy.", StringComparison.Ordinal)
                || name.StartsWith("routeTree.gen.", StringComparison.Ordinal)
                || IgnoredRouteSegment(PathText.Relative(routes, file)))
            {
                return false;
            }

            return ReactRouteExtension.IsMatch(name);
        });

    // A Svelte route is a folder holding +page.svelte. A server-only endpoint
    // renders no page, so the browser suite has nothing to visit there.
    /// <summary>
    ///     Every Svelte route file under a routes directory.
    /// </summary>
    /// <param name="routes">The routes directory.</param>
    /// <returns>The route files.</returns>
    static List<string> SvelteRouteFiles(string routes) =>
        FileWalk.Walk(routes, file =>
        {
            if (SourceFiles.TestDir.IsMatch(file))
            {
                return false;
            }

            if (!Path.GetFileName(file).Equals("+page.svelte", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return !IgnoredRouteSegment(PathText.Relative(routes, file));
        });

    /// <summary>
    ///     Whether a route path carries a router-ignored segment.
    /// </summary>
    /// <param name="relative">The route path relative to its routes directory.</param>
    /// <returns>True when a segment is router-ignored.</returns>
    static bool IgnoredRouteSegment(string relative) =>
        relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(part => part.StartsWith('-'));

    /// <summary>
    ///     Requires the route suite that visits every route of one frontend.
    /// </summary>
    /// <param name="label">The frontend label the findings name.</param>
    /// <param name="frontendRoot">The frontend root.</param>
    /// <param name="platform">The frontend platform.</param>
    public void ValidateRouteSuites(string label, string frontendRoot, string platform) =>
        ValidateRouteSuites(label, frontendRoot, platform, null, null);

    // The route suite is one specification per frontend that visits every
    // route the route tree discovers, and writes route-suite.json covering
    // every non-waived screen record for the frontend.
    // (litespec/core/ui-verification#run-route-health-on-every-route)
    /// <summary>
    ///     Requires the route suite specification and verifies <c>route-suite.json</c> covers every non-waived screen record for one frontend.
    /// </summary>
    /// <param name="label">The frontend label the findings name.</param>
    /// <param name="frontendRoot">The frontend root.</param>
    /// <param name="platform">The frontend platform.</param>
    /// <param name="entryPointId">The entry-point id declared on the frontend, or null.</param>
    /// <param name="routeSuitePath">The declared routeSuite path on the frontend, or null.</param>
    public void ValidateRouteSuites(
        string label,
        string frontendRoot,
        string platform,
        string? entryPointId,
        string? routeSuitePath)
    {
        var routes = Path.Combine(frontendRoot, "src", "routes");
        var files = platform == "svelte" ? SvelteRouteFiles(routes) : ReactRouteFiles(routes);

        if (files.Count > 0)
        {
            var suite = routeSuitePath is { Length: > 0 }
                ? Path.GetFullPath(Path.Combine(session.Root, routeSuitePath))
                : Path.Combine(frontendRoot, "tests", "routes", "every-route.spec.ts");

            if (!File.Exists(suite) && !Directory.Exists(suite)
                && RouteSpecFiles(frontendRoot, routeSuitePath).Count == 0
                && !HasExistingRouteSuiteJson(frontendRoot, routeSuitePath))
            {
                var expected = PathText.Relative(session.Root, suite);

                foreach (var file in files)
                {
                    session.Add("ui-route-suite-missing", $"[litespec/core/ui-verification#run-route-health-on-every-route] {label}: route '{PathText.Relative(session.Root, file)}' has no route suite at '{expected}'", file);
                }
            }
        }

        ValidateRouteSuiteJson(label, frontendRoot, entryPointId, routeSuitePath);
    }

    /// <summary>
    ///     Whether an existing <c>route-suite.json</c> stands in for the Playwright route specification when no <c>routeSuite</c> path is declared.
    /// </summary>
    /// <param name="frontendRoot">The frontend root.</param>
    /// <param name="routeSuitePath">The declared routeSuite path on the frontend, or null.</param>
    /// <returns>True when no routeSuite path is declared and a <c>route-suite.json</c> already exists.</returns>
    bool HasExistingRouteSuiteJson(string frontendRoot, string? routeSuitePath)
    {
        if (routeSuitePath is { Length: > 0 })
        {
            return false;
        }

        var (config, _) = session.GetModelData();

        return config is not null && ResolveRouteSuiteJson(config, frontendRoot, routeSuitePath) is not null;
    }

    /// <summary>The Playwright route specification files at the declared suite location, else below the frontend tests routes folder.</summary>
    /// <param name="frontendRoot">The frontend root.</param>
    /// <param name="routeSuitePath">The declared routeSuite path on the frontend, or null.</param>
    /// <returns>The <c>.spec.ts</c> files that make up the route suite, in path order.</returns>
    List<string> RouteSpecFiles(string frontendRoot, string? routeSuitePath)
    {
        var location = routeSuitePath is { Length: > 0 }
            ? session.FilePath(routeSuitePath)
            : Path.Combine(frontendRoot, "tests", "routes");

        if (File.Exists(location))
        {
            return location.EndsWith(".spec.ts", StringComparison.OrdinalIgnoreCase) ? [location] : [];
        }

        if (!Directory.Exists(location))
        {
            return [];
        }

        return FileWalk.Walk(location, file => file.EndsWith(".spec.ts", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Reads the route and screen coverage the Playwright route specifications state directly.</summary>
    /// <param name="frontendRoot">The frontend root.</param>
    /// <param name="routeSuitePath">The declared routeSuite path on the frontend, or null.</param>
    /// <returns>The covered routes, the covered screens, and whether any specification file was found.</returns>
    (HashSet<string> Routes, HashSet<string> Screens, bool HasSpec) ReadSpecCoverage(string frontendRoot, string? routeSuitePath)
    {
        var routes = new HashSet<string>(StringComparer.Ordinal);
        var screens = new HashSet<string>(StringComparer.Ordinal);
        var files = RouteSpecFiles(frontendRoot, routeSuitePath);

        foreach (var file in files)
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            CollectSpecCoverage(text, routes, screens);
        }

        return (routes, screens, files.Count > 0);
    }

    /// <summary>Collects the coverage one Playwright specification states: its <c>page.goto</c> targets, its <c>screen(...)</c> annotations, and its route tables.</summary>
    /// <param name="text">The specification source text.</param>
    /// <param name="routes">The normalized covered routes collected so far.</param>
    /// <param name="screens">The covered screen identifiers collected so far.</param>
    static void CollectSpecCoverage(string text, HashSet<string> routes, HashSet<string> screens)
    {
        foreach (Match match in GotoCall.Matches(text))
        {
            AddSpecValue(EscapeSequence.Replace(match.Groups[2].Value, "$1"), routes, screens);
        }

        foreach (Match match in ScreenCall.Matches(text))
        {
            screens.Add(match.Groups[2].Value);
        }

        foreach (Match match in RouteProperty.Matches(text))
        {
            AddSpecValue(match.Groups[2].Value, routes, screens);
        }

        foreach (Match match in RouteTable.Matches(text))
        {
            foreach (Match literal in StringLiteral.Matches(match.Groups[1].Value))
            {
                AddSpecValue(literal.Groups[2].Value, routes, screens);
            }
        }
    }

    /// <summary>Adds one specification value to the coverage: a route path, with each template hole as a parameter, or a screen identifier.</summary>
    /// <param name="value">The literal value the specification states.</param>
    /// <param name="routes">The normalized covered routes collected so far.</param>
    /// <param name="screens">The covered screen identifiers collected so far.</param>
    static void AddSpecValue(string value, HashSet<string> routes, HashSet<string> screens)
    {
        var resolved = TemplateHole.Replace(value.Trim(), "[param]");
        var cut = resolved.IndexOfAny(['?', '#']);

        if (cut >= 0)
        {
            resolved = resolved[..cut];
        }

        if (resolved.StartsWith("screen/", StringComparison.Ordinal))
        {
            screens.Add(resolved);
        }
        else if (resolved.StartsWith('/'))
        {
            routes.Add(NormalizeRoute(resolved));
        }
    }

    /// <summary>Whether a screen record names a dev-only gallery route, which no route suite must visit.</summary>
    /// <param name="screen">The screen record.</param>
    /// <returns>True when its route stands at or below <c>/dev/</c>; otherwise false.</returns>
    static bool IsDevGalleryScreen(Record screen)
    {
        var route = screen.Field(RecordFields.Route);
        return route is not null
            && (string.Equals(route, "/dev", StringComparison.Ordinal)
                || route.StartsWith("/dev/", StringComparison.Ordinal));
    }

    /// <summary>Parses <c>route-suite.json</c> and the Playwright route specifications and verifies every non-waived, non-dev <c>screen/*</c> record for the frontend is covered by either.</summary>
    /// <param name="label">The frontend label.</param>
    /// <param name="frontendRoot">The frontend root directory.</param>
    /// <param name="entryPointId">The entry-point id declared on the frontend, or null.</param>
    /// <param name="routeSuitePath">The declared routeSuite path on the frontend, or null.</param>
    void ValidateRouteSuiteJson(
        string label,
        string frontendRoot,
        string? entryPointId,
        string? routeSuitePath)
    {
        var (config, read) = session.GetModelData();

        if (config is null || read is null)
        {
            return;
        }

        var screens = FrontendScreens(config, read.Records, entryPointId)
            .Where(screen => !IsScreenWaived(screen) && !IsDevGalleryScreen(screen))
            .ToList();

        var (specRoutes, specScreens, hasSpec) = ReadSpecCoverage(frontendRoot, routeSuitePath);

        var suiteJson = ResolveRouteSuiteJson(config, frontendRoot, routeSuitePath);

        if (suiteJson is null)
        {
            if (screens.Count == 0)
            {
                return;
            }

            foreach (var screen in screens)
            {
                var route = screen.Field(RecordFields.Route);

                if (specScreens.Contains(screen.Id) || (route is { Length: > 0 } && RouteCovered(route, specRoutes)))
                {
                    continue;
                }

                var shownRoute = route is { Length: > 0 } ? route : "(missing route)";
                var message = hasSpec
                    ? $"[litespec/core/ui-verification#run-route-health-on-every-route] {label}: Playwright route suite does not cover screen '{screen.Id}' ({shownRoute})"
                    : $"[litespec/core/ui-verification#run-route-health-on-every-route] {label}: screen '{screen.Id}' has no route-suite.json covering route '{shownRoute}'";
                session.Add(
                    "ui-route-suite-missing",
                    message,
                    screen.File,
                    screen.Line,
                    screen.Id);
            }

            return;
        }

        JsonNode? parsed;

        try
        {
            parsed = JsonNode.Parse(File.ReadAllText(suiteJson));
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            session.Add(
                "ui-route-suite-missing",
                $"[litespec/core/ui-verification#run-route-health-on-every-route] {label}: route-suite.json at '{PathText.Relative(session.Root, suiteJson)}' could not be parsed ({exception.Message})",
                suiteJson);
            return;
        }

        if (parsed is not JsonObject obj)
        {
            session.Add(
                "ui-route-suite-missing",
                $"[litespec/core/ui-verification#run-route-health-on-every-route] {label}: route-suite.json at '{PathText.Relative(session.Root, suiteJson)}' must hold a JSON object",
                suiteJson);
            return;
        }

        if (obj["passed"] is JsonValue passedValue && passedValue.TryGetValue<bool>(out var passed) && !passed)
        {
            session.Add(
                "ui-route-suite-missing",
                $"[litespec/core/ui-verification#run-route-health-on-every-route] {label}: route-suite.json at '{PathText.Relative(session.Root, suiteJson)}' recorded a failing run",
                suiteJson);
        }

        if (screens.Count == 0)
        {
            return;
        }

        var (coveredRoutes, coveredScreens) = ReadCoverage(obj);
        coveredRoutes.UnionWith(specRoutes);
        coveredScreens.UnionWith(specScreens);

        foreach (var screen in screens)
        {
            var route = screen.Field(RecordFields.Route);

            if (coveredScreens.Contains(screen.Id) || (route is { Length: > 0 } && RouteCovered(route, coveredRoutes)))
            {
                continue;
            }

            var shownRoute = route is { Length: > 0 } ? route : "(missing route)";
            session.Add(
                "ui-route-suite-missing",
                $"[litespec/core/ui-verification#run-route-health-on-every-route] {label}: route-suite.json does not cover screen '{screen.Id}' ({shownRoute})",
                screen.File,
                screen.Line,
                screen.Id);
        }
    }

    /// <summary>Collects all written screen records belonging to the frontend.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="records">Every loaded record.</param>
    /// <param name="entryPointId">The declared entry point on the frontend, or null.</param>
    /// <returns>The frontend's screen records in identifier order.</returns>
    static List<Record> FrontendScreens(ConsumerConfig config, IReadOnlyList<Record> records, string? entryPointId)
    {
        HashSet<string> entryPoints;

        if (entryPointId is { Length: > 0 })
        {
            entryPoints = new HashSet<string>(StringComparer.Ordinal) { entryPointId };
        }
        else
        {
            var claimedElsewhere = new HashSet<string>(
                config.Frontends
                    .Select(candidate => candidate.EntryPoint)
                    .OfType<string>()
                    .Where(id => id.Length > 0),
                StringComparer.Ordinal);

            entryPoints = records
                .Where(record => record.Type == RecordTypes.EntryPoint
                    && string.Equals(record.Field(RecordFields.Kind), "browser", StringComparison.Ordinal)
                    && !claimedElsewhere.Contains(record.Id))
                .Select(record => record.Id)
                .ToHashSet(StringComparer.Ordinal);
        }

        return
        [
            .. records
                .Where(record => !record.Derived
                    && !record.IsEntry
                    && record.Type == RecordTypes.Screen
                    && FrontendRecords.EntryPointOf(record) is { } owner
                    && entryPoints.Contains(owner))
                .OrderBy(record => record.Id, StringComparer.Ordinal),
        ];
    }

    /// <summary>Finds the existing <c>route-suite.json</c> path from the frontend configuration, check results, or tests folder.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="frontendRoot">The frontend root directory.</param>
    /// <param name="routeSuitePath">The declared <c>routeSuite</c> path, or null.</param>
    /// <returns>The first existing <c>route-suite.json</c> file path, or null when none exists.</returns>
    string? ResolveRouteSuiteJson(ConsumerConfig config, string frontendRoot, string? routeSuitePath)
    {
        var candidates = new List<string>();

        if (routeSuitePath is { Length: > 0 })
        {
            var resolved = session.FilePath(routeSuitePath);
            candidates.Add(resolved.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                ? resolved
                : Path.Combine(resolved, "route-suite.json"));
        }

        if (!string.IsNullOrEmpty(config.CheckResultsDir))
        {
            candidates.Add(Path.Combine(config.CheckResultsDir, "route-suite.json"));
        }

        candidates.Add(Path.Combine(frontendRoot, "tests", "routes", "route-suite.json"));

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Extracts covered route paths and screen identifiers from a parsed <c>route-suite.json</c> object.</summary>
    /// <param name="obj">The parsed JSON object.</param>
    /// <returns>The covered route paths and screen identifiers.</returns>
    static (HashSet<string> Routes, HashSet<string> Screens) ReadCoverage(JsonObject obj)
    {
        var routes = new HashSet<string>(StringComparer.Ordinal);
        var screens = new HashSet<string>(StringComparer.Ordinal);

        if (obj["routes"] is JsonArray routeArray)
        {
            foreach (var entry in routeArray)
            {
                if (entry is JsonValue routeValue && routeValue.TryGetValue<string>(out var routeText) && routeText.Length > 0)
                {
                    if (routeText.StartsWith("screen/", StringComparison.Ordinal))
                    {
                        screens.Add(routeText);
                    }
                    else
                    {
                        routes.Add(NormalizeRoute(routeText));
                    }
                }
                else if (entry is JsonObject routeObject)
                {
                    var path = StringOf(routeObject, "path") ?? StringOf(routeObject, "route");

                    if (path is { Length: > 0 })
                    {
                        routes.Add(NormalizeRoute(path));
                    }

                    var screen = StringOf(routeObject, "screen") ?? StringOf(routeObject, "subject");

                    if (screen is { Length: > 0 } && screen.StartsWith("screen/", StringComparison.Ordinal))
                    {
                        screens.Add(screen);
                    }
                }
            }
        }

        if (obj["screens"] is JsonArray screenArray)
        {
            foreach (var entry in screenArray)
            {
                if (entry is JsonValue screenValue && screenValue.TryGetValue<string>(out var screenText) && screenText.Length > 0)
                {
                    screens.Add(screenText);
                }
            }
        }

        // Playwright suites write one run per visited route instead of a routes
        // list. A run that failed visited nothing the screen can claim, so it
        // adds no coverage and the screen stays uncovered.
        if (obj["runs"] is JsonArray runArray)
        {
            foreach (var entry in runArray)
            {
                if (entry is JsonValue runValue && runValue.TryGetValue<string>(out var runText) && runText.Length > 0)
                {
                    if (runText.StartsWith("screen/", StringComparison.Ordinal))
                    {
                        screens.Add(runText);
                    }
                    else
                    {
                        routes.Add(NormalizeRoute(runText));
                    }
                }
                else if (entry is JsonObject run)
                {
                    if (IsFailedRun(run))
                    {
                        continue;
                    }

                    var path = StringOf(run, "route") ?? StringOf(run, "path") ?? StringOf(run, "url");

                    if (path is { Length: > 0 })
                    {
                        if (path.StartsWith("screen/", StringComparison.Ordinal))
                        {
                            screens.Add(path);
                        }
                        else
                        {
                            routes.Add(NormalizeRoute(path));
                        }
                    }

                    var screen = StringOf(run, "screen")
                        ?? StringOf(run, "subject")
                        ?? StringOf(run, "screenId")
                        ?? StringOf(run, "id");

                    if (screen is { Length: > 0 } && screen.StartsWith("screen/", StringComparison.Ordinal))
                    {
                        screens.Add(screen);
                    }
                }
            }
        }

        return (routes, screens);
    }

    /// <summary>Whether one <c>runs[]</c> entry records a failed visit.</summary>
    /// <param name="run">The run entry.</param>
    /// <returns>True when <c>passed</c> is false or the status names a failure.</returns>
    static bool IsFailedRun(JsonObject run)
    {
        if (run["passed"] is JsonValue passedValue)
        {
            if (passedValue.TryGetValue<bool>(out var passed))
            {
                return !passed;
            }

            if (passedValue.TryGetValue<string>(out var passedText)
                && string.Equals(passedText, "false", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        var status = StringOf(run, "status") ?? StringOf(run, "result");
        return status is not null
            && (string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "fail", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "error", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Reads an optional non-empty string property from a JSON object.</summary>
    /// <param name="obj">The JSON object.</param>
    /// <param name="key">The property name.</param>
    /// <returns>The string value, or null.</returns>
    static string? StringOf(JsonObject obj, string key) =>
        obj[key] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;

    /// <summary>Normalizes a route path with a leading slash and no trailing slash past root.</summary>
    /// <param name="route">The raw route path.</param>
    /// <returns>The normalized route path.</returns>
    static string NormalizeRoute(string route)
    {
        var trimmed = route.Trim();

        if (!trimmed.StartsWith('/'))
        {
            trimmed = "/" + trimmed;
        }

        return trimmed.Length > 1 ? trimmed.TrimEnd('/') : trimmed;
    }

    /// <summary>Whether a screen route template is covered by any visited route path in <c>route-suite.json</c>.</summary>
    /// <param name="screenRoute">The route declared on the screen record.</param>
    /// <param name="coveredRoutes">The normalized routes recorded in <c>route-suite.json</c>.</param>
    /// <returns>True when an exact or parameter-matched route exists in <paramref name="coveredRoutes"/>.</returns>
    static bool RouteCovered(string screenRoute, HashSet<string> coveredRoutes)
    {
        var normalized = NormalizeRoute(screenRoute);

        if (coveredRoutes.Contains(normalized))
        {
            return true;
        }

        var templateSegments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (!templateSegments.Any(IsParameterSegment))
        {
            return false;
        }

        foreach (var candidate in coveredRoutes)
        {
            var candidateSegments = candidate.Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (candidateSegments.Length != templateSegments.Length)
            {
                continue;
            }

            var match = true;

            for (var index = 0; index < templateSegments.Length; index++)
            {
                if (IsParameterSegment(templateSegments[index]))
                {
                    if (candidateSegments[index].Length == 0)
                    {
                        match = false;
                        break;
                    }
                }
                else if (!string.Equals(templateSegments[index], candidateSegments[index], StringComparison.Ordinal))
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a route segment is a parameter placeholder such as <c>{id}</c>, <c>[id]</c>, or <c>:id</c>.</summary>
    /// <param name="segment">The route segment.</param>
    /// <returns>True when the segment holds a route parameter.</returns>
    static bool IsParameterSegment(string segment) =>
        (segment.StartsWith('{') && segment.EndsWith('}'))
        || (segment.StartsWith('[') && segment.EndsWith(']'))
        || segment.StartsWith(':')
        || segment == "*";

    /// <summary>Whether a screen record is covered by a live waiver for route-suite verification.</summary>
    /// <param name="screen">The screen record.</param>
    /// <returns>True when a non-expired waiver covers this screen.</returns>
    bool IsScreenWaived(Record screen)
    {
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var relative = PathText.Relative(session.Root, screen.File);

        foreach (var waiver in session.Waivers)
        {
            if (!waiver.Covers.Any(RouteSuiteWaiverCovers.Contains))
            {
                continue;
            }

            if (waiver.ExpiresOn is JsonValue expiresValue
                && expiresValue.TryGetValue<string>(out var expiresOn)
                && ExpiryDate.IsMatch(expiresOn)
                && string.CompareOrdinal(expiresOn, today) < 0)
            {
                continue;
            }

            if (waiver.AppliesTo is { Count: > 0 } applies && applies.Contains(screen.Id, StringComparer.Ordinal))
            {
                return true;
            }

            if (waiver.Paths is { Count: > 0 } paths && paths.Any(pattern => PathMatches(pattern, relative)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tests whether a waiver glob pattern matches a root-relative path.</summary>
    /// <param name="pattern">The waiver glob pattern.</param>
    /// <param name="relative">The root-relative path.</param>
    /// <returns>True when the glob pattern matches the path.</returns>
    static bool PathMatches(string pattern, string relative)
    {
        var normalized = pattern.Replace('\\', '/').TrimStart('/');

        if (normalized.EndsWith('/'))
        {
            normalized += "**";
        }

        var matcher = new Matcher(StringComparison.Ordinal);
        matcher.AddInclude(normalized);
        return matcher.Match(relative.Replace('\\', '/')).HasMatches;
    }
}
