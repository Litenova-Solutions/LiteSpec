using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The screen checks: every page has its screen record, a screen's offers
///     match its computed calls, a screen serves only steps its use cases serve,
///     every browser or device step has a screen, browser proofs confirm and are not duplicated, and a use case is
///     reached on each frontend that serves its entry point.
/// </summary>
internal static class ScreenChecks
{
    /// <summary>Reports screen-unimplemented, screen-offers-drift, screen-serves-drift, step-screen-missing, reader-missing, proves-duplicate, a route outside its stack's routes root, frontend-refusal-unknown and frontend-permission-unknown.</summary>
    /// <param name="model">The loaded project model that holds every record, each screen and each browser test.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        CheckScreenImplemented(model, findings);
        CheckRouteRecorded(model, findings);
        CheckRoutePlaced(model, findings);
        CheckScreenCalls(model, findings);
        CheckScreenServes(model, findings);
        CheckStepUnscreened(model, findings);
        CheckBrowserProofs(model, findings);
        CheckProvesDuplicated(model, findings);
        CheckRouteSuiteMarks(model, findings);
        CheckFrontendMarkScope(model, findings);
        CheckFrontendRefusals(model, findings);
        CheckFrontendPermissions(model, findings);
    }

    /// <summary>
    ///     A frontend mark naming a use case or screen outside that frontend's
    ///     own entry points is <c>mark-unknown</c>: the generated records
    ///     file of that frontend does not hold the id.
    /// </summary>
    /// <param name="model">The loaded project model that holds each marked element and every frontend entry point.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendMarkScope(ProjectModel model, List<Finding> findings)
    {
        foreach (var element in model.Code.Elements.Where(element =>
            element.Kind is CodeKind.FrontendModule or CodeKind.FrontendRoute))
        {
            var frontend = model.Config.Frontends.FirstOrDefault(candidate =>
                element.File.StartsWith(candidate.Path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

            if (frontend is null)
            {
                continue;
            }

            var entryPoints = new HashSet<string>(FrontendRecords.EntryPointsOf(model, frontend), StringComparer.Ordinal);

            foreach (var mark in element.Marks)
            {
                if (!model.ById.TryGetValue(mark.RecordId, out var record))
                {
                    continue;
                }

                var inScope = record.Type switch
                {
                    RecordTypes.UseCase => record.Ids(RecordFields.Via).Any(entryPoints.Contains),
                    RecordTypes.Screen => FrontendRecords.EntryPointOf(record) is { } point && entryPoints.Contains(point),
                    _ => true,
                };

                if (!inScope)
                {
                    findings.Add(new Finding(
                        "mark-unknown",
                        $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RecordId}', which is outside frontend '{frontend.Name}'s entry points.",
                        mark.File, mark.Line, mark.RecordId)
                    {
                        Reader = ReaderForElement(model, element),
                        ReaderIsQualified = ReaderForElement(model, element) == Finding.TypeScriptReader
                            ? model.TypeScriptQualified
                            : true,
                    });
                }
            }
        }
    }

    /// <summary>
    ///     The route suite and the visual goldens each frontend names prove UI
    ///     provisions, patterns or quality requirements, never a scenario: a
    ///     test there with no <c>proves</c> annotation is <c>mark-missing</c>,
    ///     and one naming a scenario is <c>mark-unknown</c>.
    /// </summary>
    /// <param name="model">The loaded project model that holds each frontend and each browser test.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRouteSuiteMarks(ProjectModel model, List<Finding> findings)
    {
        foreach (var frontend in model.Config.Frontends)
        {
            var named = new[] { frontend.RouteSuite, frontend.VisualGoldens }
                .OfType<string>()
                .ToList();

            if (named.Count == 0)
            {
                continue;
            }

            foreach (var test in model.BrowserTests.Where(test => test.Frontend == frontend.Name))
            {
                if (!named.Any(path => UnderPath(test.File, path)))
                {
                    continue;
                }

                var qualified = test.Reader == Finding.TypeScriptReader ? model.TypeScriptQualified : true;

                if (test.Proves.Count == 0)
                {
                    findings.Add(new Finding(
                        "mark-missing",
                        $"Browser test '{test.Title}' in frontend '{frontend.Name}'s route suite or visual goldens carries no proves annotation.",
                        test.File, test.Line, null)
                    {
                        Reader = test.Reader,
                        ReaderIsQualified = qualified,
                    });
                }

                foreach (var claim in test.Proves.Where(claim => claim.StartsWith("scenario/", StringComparison.Ordinal)))
                {
                    findings.Add(new Finding(
                        "mark-unknown",
                        $"Browser test '{test.Title}' in frontend '{frontend.Name}'s route suite or visual goldens proves '{claim}', which is a scenario.",
                        test.File, test.Line, claim)
                    {
                        Reader = test.Reader,
                        ReaderIsQualified = qualified,
                    });
                }
            }
        }
    }

    /// <summary>Decides whether a file is the named path or sits beneath it, with the platform path comparison.</summary>
    /// <param name="file">The test file path under test.</param>
    /// <param name="path">The suite or goldens path the frontend names.</param>
    /// <returns>True when the file equals the path or sits under it; otherwise false.</returns>
    private static bool UnderPath(string file, string path)
    {
        var comparison = Path.DirectorySeparatorChar == '\\'
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        return string.Equals(file, path, comparison)
            || file.StartsWith(path.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, comparison);
    }

    /// <summary>The computed screens (routes) naming the screen record.</summary>
    /// <param name="model">The loaded project model that holds each computed screen.</param>
    /// <param name="screenId">The screen record identifier the computed screen must name.</param>
    /// <returns>Each computed screen that names the record.</returns>
    private static IReadOnlyList<CodeScreen> ReadScreensFor(ProjectModel model, string screenId) =>
        [.. model.Screens.Where(screen => screen.ScreenId == screenId)];

    /// <summary>Reports each screen record that no route element marks.</summary>
    /// <param name="model">The loaded project model that holds each screen record and route element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckScreenImplemented(ProjectModel model, List<Finding> findings)
    {
        var implementedScreens = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in model.Code.Elements)
        {
            if (element.Kind != CodeKind.FrontendRoute)
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                implementedScreens.Add(mark.RecordId);
            }
        }

        foreach (var screen in model.RecordsOfType(RecordTypes.Screen))
        {
            if (implementedScreens.Contains(screen.Id))
            {
                continue;
            }

            findings.Add(new Finding(
                "screen-unimplemented",
                $"Screen '{screen.Id}' has no route carrying its mark.",
                screen.File, screen.Line, SubjectOf(screen))
            {
                Reader = ReaderForScreen(model, screen),
                ReaderIsQualified = QualifiedForScreen(model, screen),
            });
        }
    }

    /// <summary>Reports each route element that carries no screen mark or marks no screen record.</summary>
    /// <param name="model">The loaded project model that holds each route element and screen record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRouteRecorded(ProjectModel model, List<Finding> findings)
    {
        foreach (var element in model.Code.Elements.Where(element => element.Kind == CodeKind.FrontendRoute))
        {
            var reader = ReaderForElement(model, element);
            var qualified = reader == Finding.TypeScriptReader ? model.TypeScriptQualified : true;

            if (element.Marks.Count == 0)
            {
                findings.Add(new Finding(
                    "behavior-unrecorded",
                    $"Route '{element.Class}' carries no screen mark.",
                    element.File, element.Line, null)
                {
                    Reader = reader,
                    ReaderIsQualified = qualified,
                });
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (!model.ById.TryGetValue(mark.RecordId, out var record) || record.Type != RecordTypes.Screen)
                {
                    findings.Add(new Finding(
                        "behavior-unrecorded",
                        $"Route '{element.Class}' marks '{mark.RecordId}', which names no screen.",
                        mark.File, mark.Line, mark.RecordId.Length > 0 ? mark.RecordId : null)
                    {
                        Reader = reader,
                        ReaderIsQualified = qualified,
                    });
                }
            }
        }
    }

    /// <summary>Reports each route entry outside its stack's routes root: the web routes root. A route in no declared frontend states no root, so it is left out.</summary>
    /// <param name="model">The loaded project model that holds each frontend and route element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRoutePlaced(ProjectModel model, List<Finding> findings)
    {
        foreach (var element in model.Code.Elements.Where(element => element.Kind == CodeKind.FrontendRoute))
        {
            var frontend = model.Config.Frontends.FirstOrDefault(candidate =>
                element.File.StartsWith(candidate.Path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

            if (frontend is null || RoutesRootOf(frontend) is not { } root)
            {
                continue;
            }

            if (UnderPath(element.File, root) || IsLiteUiScreenFile(frontend, element.File))
            {
                continue;
            }

            var reader = ReaderForElement(model, element);
            var mark = element.Marks.Count > 0 ? element.Marks[0] : null;
            var subject = mark is not null && mark.RecordId.Length > 0 ? mark.RecordId : null;
            var file = mark?.File ?? element.File;
            var line = mark?.Line ?? element.Line;
            var shown = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            findings.Add(new Finding(
                "code-placement-drift",
                $"Route '{element.Class}' sits outside the '{shown}/' root.",
                file, line, subject)
            {
                Reader = reader,
                ReaderIsQualified = reader == Finding.TypeScriptReader ? model.TypeScriptQualified : true,
            });
        }
    }

    /// <summary>The routes root of one frontend: the web routes root.</summary>
    /// <param name="frontend">The frontend whose routes root is wanted.</param>
    /// <returns>The absolute routes root, or null when the platform states none.</returns>
    private static string? RoutesRootOf(FrontendConfig frontend) =>
        frontend.Platform.ToLowerInvariant() switch
        {
            "svelte" => frontend.RoutesRoot,
            _ => null,
        };

    /// <summary>Whether a Svelte route file is a LiteUI screen component (<c>*Screen.svelte</c> or <c>*Screen.generated.svelte</c>) inside <c>src/</c>.</summary>
    /// <param name="frontend">The owning frontend declaration.</param>
    /// <param name="filePath">The absolute route file path.</param>
    /// <returns>True when the file is a LiteUI screen inside the frontend's <c>src/</c> directory.</returns>
    private static bool IsLiteUiScreenFile(FrontendConfig frontend, string filePath)
    {
        if (!string.Equals(frontend.Platform, "svelte", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var srcRoot = Path.Combine(frontend.Path, "src");
        var fileName = Path.GetFileName(filePath);
        return UnderPath(filePath, srcRoot)
            && (fileName.EndsWith("Screen.svelte", StringComparison.Ordinal)
                || fileName.EndsWith("Screen.generated.svelte", StringComparison.Ordinal));
    }

    /// <summary>Reports each screen whose offers miss a reached use case or lack an offer for a use case its routes' own files reach: a layout call or a link to another screen satisfies an offer but never requires one.</summary>
    /// <param name="model">The loaded project model that holds each screen record and computed screen.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckScreenCalls(ProjectModel model, List<Finding> findings)
    {
        var screens = model.RecordsOfType(RecordTypes.Screen).ToList();
        var readScreensByScreenId = model.Screens
            .Where(screen => screen.ScreenId is not null)
            .GroupBy(screen => screen.ScreenId!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<CodeScreen>)[.. group], StringComparer.Ordinal);

        foreach (var screen in screens)
        {
            if (!readScreensByScreenId.TryGetValue(screen.Id, out var routes) || routes.Count == 0)
            {
                continue;
            }

            var offers = new HashSet<string>(screen.Ids(RecordFields.Offers), StringComparer.Ordinal);
            var reached = new HashSet<string>(routes.SelectMany(route => route.UseCases), StringComparer.Ordinal);
            var own = new HashSet<string>(routes.SelectMany(route => route.OwnUseCases()), StringComparer.Ordinal);

            foreach (var pattern in routes.SelectMany(route => route.LinkedPatterns).Distinct(StringComparer.Ordinal))
            {
                if (pattern.StartsWith("screen/", StringComparison.Ordinal))
                {
                    if (pattern != screen.Id
                        && model.ById.TryGetValue(pattern, out var direct)
                        && direct.Type == RecordTypes.Screen)
                    {
                        reached.UnionWith(direct.Ids(RecordFields.Offers));
                    }

                    continue;
                }

                foreach (var linked in screens)
                {
                    if (linked.Id == screen.Id || !LinkMatchesRoute(pattern, linked.Field(RecordFields.Route)))
                    {
                        continue;
                    }

                    reached.UnionWith(linked.Ids(RecordFields.Offers));
                }
            }

            var missing = offers.Except(reached).Order(StringComparer.Ordinal).ToList();
            var extra = own.Except(offers).Order(StringComparer.Ordinal).ToList();

            if (missing.Count == 0 && extra.Count == 0)
            {
                continue;
            }

            var parts = new List<string>();

            foreach (var id in missing)
            {
                parts.Add($"offers '{id}' but its route does not call it");
            }

            foreach (var id in extra)
            {
                parts.Add($"calls '{id}' but does not offer it");
            }

            var first = routes[0];

            findings.Add(new Finding(
                "screen-offers-drift",
                $"Screen '{screen.Id}' {string.Join("; ", parts)}.",
                ScreenFile(model, first.File), first.Line, SubjectOf(screen))
            {
                Reader = first.Reader,
                ReaderIsQualified = first.Reader == Finding.TypeScriptReader ? model.TypeScriptQualified : true,
            });
        }
    }

    /// <summary>Decides whether a screen link pattern names a screen record's route: a <c>*</c> pattern segment matches any one route segment, a <c>{param}</c> route segment matches any one pattern segment, and other segments match by ordinal equality. Segment counts must be equal; a trailing slash and a query string are ignored.</summary>
    /// <param name="pattern">The link pattern as the route makes it.</param>
    /// <param name="route">The screen record route under test, or null when the screen names none.</param>
    /// <returns>True when the pattern names the route; otherwise false.</returns>
    private static bool LinkMatchesRoute(string pattern, string? route)
    {
        if (string.IsNullOrEmpty(route))
        {
            return false;
        }

        var patternSegments = LinkSegments(pattern);
        var routeSegments = LinkSegments(route);

        if (patternSegments is null || routeSegments is null || patternSegments.Length != routeSegments.Length)
        {
            return false;
        }

        for (var index = 0; index < patternSegments.Length; index++)
        {
            var held = patternSegments[index];
            var wanted = routeSegments[index];

            if (held == "*")
            {
                continue;
            }

            if (wanted.StartsWith('{') && wanted.EndsWith('}') && wanted.Length > 2)
            {
                continue;
            }

            if (!string.Equals(held, wanted, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The segments of a link pattern or a screen route: without its query and fragment, without a trailing slash, or null when it names no path from the root.</summary>
    /// <param name="path">The link pattern or screen route.</param>
    /// <returns>The path segments, or null when the path names no path from the root.</returns>
    private static string[]? LinkSegments(string path)
    {
        var end = path.IndexOfAny(['?', '#']);
        var kept = end >= 0 ? path[..end] : path;

        if (kept.Length > 1 && kept.EndsWith('/'))
        {
            kept = kept.TrimEnd('/');
        }

        if (!kept.StartsWith('/'))
        {
            return null;
        }

        return kept.Length == 1 ? [] : kept[1..].Split('/');
    }

    /// <summary>Reports each flow step a screen serves that none of its offered use cases serves.</summary>
    /// <param name="model">The loaded project model that holds each screen and use case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckScreenServes(ProjectModel model, List<Finding> findings)
    {
        foreach (var screen in model.RecordsOfType(RecordTypes.Screen))
        {
            var servedByOffers = new HashSet<string>(StringComparer.Ordinal);

            foreach (var useCaseId in screen.Ids(RecordFields.Offers))
            {
                if (model.ById.TryGetValue(useCaseId, out var useCase))
                {
                    servedByOffers.UnionWith(useCase.Ids(RecordFields.Serves));
                }
            }

            foreach (var step in screen.Ids(RecordFields.Serves))
            {
                if (!servedByOffers.Contains(step))
                {
                    findings.Add(new Finding(
                        "screen-serves-drift",
                        $"Screen '{screen.Id}' serves '{step}', which no use case it offers serves.",
                        screen.File, screen.Line, SubjectOf(screen)));
                }
            }
        }
    }

    /// <summary>Reports each flow step served by a browser or device use case that no screen serves.</summary>
    /// <param name="model">The loaded project model that holds each flow, screen and use case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStepUnscreened(ProjectModel model, List<Finding> findings)
    {
        var screened = new HashSet<string>(model.RecordsOfType(RecordTypes.Screen).SelectMany(screen => screen.Ids(RecordFields.Serves)), StringComparer.Ordinal);
        var browserServed = BrowserServedSteps(model);

        foreach (var flow in model.RecordsOfType(RecordTypes.Flow))
        {
            foreach (var step in flow.StepIds())
            {
                if (screened.Contains(step))
                {
                    continue;
                }

                if (browserServed.Contains(step))
                {
                    findings.Add(new Finding(
                        "step-screen-missing",
                        $"Flow step '{step}' is served by a browser or device use case but by no screen.",
                        flow.File, flow.Line, step));
                }
            }
        }
    }

    /// <summary>The flow steps a browser or device use case serves, computed once for every step.</summary>
    /// <param name="model">The loaded project model that holds each use case and entry point record.</param>
    /// <returns>The step identifiers a browser or device use case serves.</returns>
    private static HashSet<string> BrowserServedSteps(ProjectModel model)
    {
        var served = new HashSet<string>(StringComparer.Ordinal);

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            var viaBrowser = useCase.Ids(RecordFields.Via).Any(id =>
                model.ById.TryGetValue(id, out var point)
                && point.Type == RecordTypes.EntryPoint
                && point.Field(RecordFields.Kind) is "browser" or "device");

            if (!viaBrowser)
            {
                continue;
            }

            foreach (var step in useCase.Ids(RecordFields.Serves))
            {
                served.Add(step);
            }
        }

        return served;
    }

    /// <summary>Reports each browser test claim that its screens and assertions leave unreached or that names no provable record.</summary>
    /// <param name="model">The loaded project model that holds each browser test and record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckBrowserProofs(ProjectModel model, List<Finding> findings)
    {
        foreach (var test in model.BrowserTests)
        {
            foreach (var claim in test.Proves)
            {
                if (!IsBehaviorClaim(claim))
                {
                    continue;
                }

                if (!ModelBuilder.BrowserConfirm(model, test, claim))
                {
                    findings.Add(new Finding(
                        "proves-unreached",
                        $"Browser test '{test.Title}' claims '{claim}' but no goto reaches a screen offering its use case, or no assertion in the same test holds its result.",
                        test.File, test.Line, claim)
                    {
                        Reader = test.Reader,
                        ReaderIsQualified = test.Reader == Finding.TypeScriptReader ? model.TypeScriptQualified : true,
                    });
                }
            }

            foreach (var claim in test.Proves.Where(claim => !IsBehaviorClaim(claim)))
            {
                if (!model.ById.TryGetValue(claim, out var record)
                    || record.Type is not (RecordTypes.Requirement or RecordTypes.Decision or RecordTypes.ExternalSystem or RecordTypes.IntegrationEvent))
                {
                    if (!claim.StartsWith("litespec/", StringComparison.Ordinal))
                    {
                        findings.Add(new Finding(
                            "mark-unknown",
                            $"Browser test '{test.Title}' proves '{claim}', which matches no record a test may prove.",
                            test.File, test.Line, claim.Length > 0 ? claim : null)
                        {
                            Reader = test.Reader,
                            ReaderIsQualified = test.Reader == Finding.TypeScriptReader ? model.TypeScriptQualified : true,
                        });
                    }
                }
            }
        }
    }

    /// <summary>Reports each scenario that more than one unit or browser test carries a proves mark for.</summary>
    /// <param name="model">The loaded project model that holds each unit test and browser test.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckProvesDuplicated(ProjectModel model, List<Finding> findings)
    {
        var byScenario = new Dictionary<(string Scenario, string? Plane), List<(string Test, string File, int Line, string Reader)>>();

        void Add(string claim, string? plane, string test, string file, int line, string reader)
        {
            if (Identifiers.TrySplitFacet(claim, MarkVerb.Proves, out var baseId, out var splitPlane))
            {
                claim = baseId;
                plane ??= splitPlane;
            }

            if (!claim.StartsWith("scenario/", StringComparison.Ordinal))
            {
                return;
            }

            var key = (claim, plane);

            if (!byScenario.TryGetValue(key, out var list))
            {
                list = [];
                byScenario[key] = list;
            }

            list.Add((test, file, line, reader));
        }

        foreach (var test in model.Tests)
        {
            foreach (var claim in test.Claims)
            {
                var plane = test.ClaimPlanes.TryGetValue(claim, out var recordedPlane) ? recordedPlane : null;
                Add(claim, plane, test.Name, test.File, test.Line, Finding.RoslynReader);
            }
        }

        foreach (var test in model.BrowserTests)
        {
            foreach (var claim in test.Proves)
            {
                Add(claim, null, test.Title, test.File, test.Line, test.Reader);
            }
        }

        foreach (var (key, tests) in byScenario
            .OrderBy(entry => entry.Key.Scenario, StringComparer.Ordinal)
            .ThenBy(entry => entry.Key.Plane, StringComparer.Ordinal))
        {
            if (tests.Count <= 1)
            {
                continue;
            }

            var extra = tests[1];

            findings.Add(new Finding(
                "proves-duplicate",
                $"Scenario '{key.Scenario}' carries proves marks on more than one test ({string.Join(", ", tests.Select(test => $"'{test.Test}'"))}).",
                extra.File, extra.Line, key.Scenario)
            {
                Reader = extra.Reader,
                ReaderIsQualified = extra.Reader == Finding.TypeScriptReader ? model.TypeScriptQualified : true,
            });
        }
    }

    /// <summary>Reports each refusal code a browser test names that no use case refusal declares.</summary>
    /// <param name="model">The loaded project model that holds every result record and browser test.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendRefusals(ProjectModel model, List<Finding> findings)
    {
        var declared = DeclaredRefusalCodes(model);

        foreach (var test in model.BrowserTests
            .OrderBy(candidate => candidate.File, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Line))
        {
            foreach (var code in test.Codes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                if (declared.Contains(code))
                {
                    continue;
                }

                findings.Add(new Finding(
                    "frontend-refusal-unknown",
                    $"Browser test '{test.Title}' names refusal code '{code}', which no use case refusal declares.",
                    test.File, test.Line, null)
                {
                    Reader = test.Reader,
                    ReaderIsQualified = test.Reader == Finding.TypeScriptReader ? model.TypeScriptQualified : true,
                });
            }
        }
    }

    /// <summary>Every refusal code the use cases declare: each refusal result's wire code, each derived generic code, and the seven generic codes no file writes.</summary>
    /// <param name="model">The loaded project model that holds every result record and derived refusal.</param>
    /// <returns>The declared refusal codes.</returns>
    private static HashSet<string> DeclaredRefusalCodes(ProjectModel model)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var result in model.RecordsOfType(RecordTypes.Result)
            .Where(record => record.Field(RecordFields.Outcome) == "refusal"))
        {
            if (RefusalCode.Of(result) is { } code)
            {
                declared.Add(code);
            }
        }

        foreach (var codes in model.DerivedRefusals.Values)
        {
            declared.UnionWith(codes);
        }

        declared.UnionWith(Refusals.RefusalSetReader.DerivedCodes);

        return declared;
    }

    /// <summary>Reports each permission a frontend source names that no permission record declares.</summary>
    /// <param name="model">The loaded project model that holds every permission record and frontend.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendPermissions(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers(RecordLayer.Implementation, trace: true))
        {
            return;
        }

        var declared = DeclaredPermissionIds(model);
        var jobs = new List<(string Frontend, string File)>();

        foreach (var frontend in model.Config.Frontends.OrderBy(candidate => candidate.Name, StringComparer.Ordinal))
        {
            foreach (var file in FrontendSources(model, frontend).Order(StringComparer.Ordinal))
            {
                jobs.Add((frontend.Name, file));
            }
        }

        var perFile = new List<Finding>[jobs.Count];

        System.Threading.Tasks.Parallel.For(0, jobs.Count, index =>
        {
            var own = new List<Finding>();
            var job = jobs[index];
            CheckFrontendPermissionFile(model, job.Frontend, job.File, declared, own);
            perFile[index] = own;
        });

        foreach (var own in perFile)
        {
            findings.AddRange(own);
        }
    }

    /// <summary>Every permission identifier the permission records declare.</summary>
    /// <param name="model">The loaded project model that holds every permission set record.</param>
    /// <returns>The declared permission identifiers.</returns>
    private static HashSet<string> DeclaredPermissionIds(ProjectModel model)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.RecordsOfType(RecordTypes.PermissionSet)
            .Where(candidate => candidate.Raw.ValueKind == JsonValueKind.Object))
        {
            if (!record.Raw.TryGetProperty(RecordFields.Permissions, out var permissions)
                || permissions.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var entry in permissions.EnumerateArray())
            {
                if (Str(entry, RecordFields.Id) is { Length: > 0 } id
                    && Identifiers.TrySplit(id, out var prefix, out _, out var name)
                    && prefix == "permission"
                    && name.Length > 0)
                {
                    declared.Add(id);
                }
            }
        }

        // A permissions.yaml file holds its permissions as entries with no set identity of its own, so the
        // builder loads each entry as a permission record rather than as one permission-set record.
        declared.UnionWith(model.RecordsOfType(RecordTypes.Permission)
            .Where(candidate => candidate.Id.Length > 0)
            .Select(candidate => candidate.Id));

        return declared;
    }

    /// <summary>Every authored frontend source that can name a permission: the Svelte, TypeScript and JavaScript sources beside the generated records file and client, and the .NET sources.</summary>
    /// <param name="model">The loaded project model that supplies the consumer root.</param>
    /// <param name="frontend">The frontend whose sources are wanted.</param>
    /// <returns>The absolute source file paths.</returns>
    private static List<string> FrontendSources(ProjectModel model, FrontendConfig frontend)
    {
        if (!Directory.Exists(frontend.Path))
        {
            return [];
        }

        var generated = frontend.Client?.Generated;

        return FileWalk.Walk(frontend.Path, file =>
            {
                var extension = Path.GetExtension(file);

                if (!string.Equals(extension, ".svelte", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(extension, ".ts", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(extension, ".js", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(extension, ".cs", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(extension, ".razor", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (string.Equals(Path.GetFileName(file), "litespec-records.ts", StringComparison.Ordinal))
                {
                    return false;
                }

                return generated is null || !FileWalk.Within(generated, file);
            })
            .Select(file => Path.GetFullPath(file))
            .ToList();
    }

    /// <summary>Reports each permission identifier the frontend file names outside comments that no permission record declares, once per identifier per line.</summary>
    /// <param name="model">The loaded project model that supplies the consumer root and reader qualification.</param>
    /// <param name="frontend">The frontend name the finding names.</param>
    /// <param name="file">The absolute source file path.</param>
    /// <param name="declared">The declared permission identifiers.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFrontendPermissionFile(ProjectModel model, string frontend, string file, HashSet<string> declared, List<Finding> findings)
    {
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        if (!text.Contains("permission/", StringComparison.Ordinal))
        {
            return;
        }

        var reported = new HashSet<(int Line, string Id)>();

        foreach (Match match in PermissionReferenceRegex.Matches(CommentStripped(text)))
        {
            var id = match.Value;

            if (declared.Contains(id) || !reported.Add((LineOf(text, match.Index), id)))
            {
                continue;
            }

            var line = LineOf(text, match.Index);
            var typescript = IsWebSource(file);

            findings.Add(new Finding(
                "frontend-permission-unknown",
                $"Frontend '{frontend}' names permission '{id}', which no permission record declares.",
                file, line, null)
            {
                Reader = typescript ? Finding.TypeScriptReader : Finding.RoslynReader,
                ReaderIsQualified = typescript ? model.TypeScriptQualified : true,
            });
        }
    }

    /// <summary>A permission reference: the permission prefix with a kebab-case name.</summary>
    private static readonly Regex PermissionReferenceRegex =
        new(@"permission/[a-z0-9][a-z0-9-]*", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The source with its line, block and markup comments replaced by spaces, so a commented permission names nothing. A comment marker inside a string or template literal stays, so the <c>//</c> of a URL inside a literal names its permission. The length and the line breaks stay, so a match index still reads the original line.</summary>
    /// <param name="text">The source text.</param>
    /// <returns>The source text without comments.</returns>
    internal static string CommentStripped(string text)
    {
        var result = text.ToCharArray();
        ScanCode(text, result, 0, interpolation: false);

        return new string(result);
    }

    /// <summary>Scans normal code from the index, blanking each line, block and markup comment and skipping each string and template literal. Inside a template interpolation it stops past the closing brace.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="result">The source copy that receives the blanks.</param>
    /// <param name="at">The index to scan from.</param>
    /// <param name="interpolation">Whether the scan ends at the brace that closes a template interpolation.</param>
    /// <returns>The index past the last scanned character.</returns>
    private static int ScanCode(string text, char[] result, int at, bool interpolation)
    {
        var depth = interpolation ? 1 : 0;

        while (at < text.Length)
        {
            var current = text[at];

            if (current == '\'' || current == '"')
            {
                at = SkipQuoted(text, at);
                continue;
            }

            if (current == '`')
            {
                at = SkipTemplate(text, result, at);
                continue;
            }

            if (At(text, at, "//"))
            {
                at = BlankLineComment(text, result, at);
                continue;
            }

            if (At(text, at, "/*"))
            {
                at = BlankBlockComment(text, result, at);
                continue;
            }

            if (At(text, at, "<!--"))
            {
                at = BlankHtmlComment(text, result, at);
                continue;
            }

            if (interpolation && current == '{')
            {
                depth++;
            }
            else if (interpolation && current == '}')
            {
                depth--;

                if (depth == 0)
                {
                    return at + 1;
                }
            }

            at++;
        }

        return at;
    }

    /// <summary>Skips the quoted literal at the index: a backslash holds the next character in the literal, the matching quote ends it, and a line break ends an unterminated literal.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="at">The index of the opening quote.</param>
    /// <returns>The index past the literal.</returns>
    private static int SkipQuoted(string text, int at)
    {
        var quote = text[at];
        at++;

        while (at < text.Length)
        {
            var current = text[at];

            if (current == '\\')
            {
                at += 2;
                continue;
            }

            if (current == quote)
            {
                return at + 1;
            }

            if (current == '\n')
            {
                return at;
            }

            at++;
        }

        return at;
    }

    /// <summary>Skips the template literal at the index: a backslash holds the next character in the literal, the closing backtick ends it, and an interpolation scans as normal code.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="result">The source copy that receives the blanks.</param>
    /// <param name="at">The index of the opening backtick.</param>
    /// <returns>The index past the literal.</returns>
    private static int SkipTemplate(string text, char[] result, int at)
    {
        at++;

        while (at < text.Length)
        {
            var current = text[at];

            if (current == '\\')
            {
                at += 2;
                continue;
            }

            if (current == '`')
            {
                return at + 1;
            }

            if (current == '$' && At(text, at, "${"))
            {
                at = ScanCode(text, result, at + 2, interpolation: true);
                continue;
            }

            at++;
        }

        return at;
    }

    /// <summary>Blanks the line comment at the index up to its line break.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="result">The source copy that receives the blanks.</param>
    /// <param name="at">The index of the comment marker.</param>
    /// <returns>The index of the line break, or the end of the text.</returns>
    private static int BlankLineComment(string text, char[] result, int at)
    {
        while (at < text.Length && text[at] != '\n')
        {
            result[at] = ' ';
            at++;
        }

        return at;
    }

    /// <summary>Blanks the block comment at the index past its closing marker, keeping each line break.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="result">The source copy that receives the blanks.</param>
    /// <param name="at">The index of the comment marker.</param>
    /// <returns>The index past the comment.</returns>
    private static int BlankBlockComment(string text, char[] result, int at)
    {
        while (at < text.Length)
        {
            if (At(text, at, "*/"))
            {
                result[at] = ' ';
                result[at + 1] = ' ';

                return at + 2;
            }

            Blank(result, at);
            at++;
        }

        return at;
    }

    /// <summary>Blanks the markup comment at the index past its closing marker, keeping each line break.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="result">The source copy that receives the blanks.</param>
    /// <param name="at">The index of the comment marker.</param>
    /// <returns>The index past the comment.</returns>
    private static int BlankHtmlComment(string text, char[] result, int at)
    {
        while (at < text.Length)
        {
            if (At(text, at, "-->"))
            {
                result[at] = ' ';
                result[at + 1] = ' ';
                result[at + 2] = ' ';

                return at + 3;
            }

            Blank(result, at);
            at++;
        }

        return at;
    }

    /// <summary>Replaces one character with a space, keeping a line break so line numbers stay.</summary>
    /// <param name="result">The source copy that receives the blank.</param>
    /// <param name="at">The index to blank.</param>
    private static void Blank(char[] result, int at)
    {
        if (result[at] != '\n')
        {
            result[at] = ' ';
        }
    }

    /// <summary>Whether the token stands at the index.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="at">The index.</param>
    /// <param name="token">The comment marker.</param>
    /// <returns>True when the text at the index starts with the token; otherwise false.</returns>
    private static bool At(string text, int at, string token) =>
        at + token.Length <= text.Length
        && string.CompareOrdinal(text, at, token, 0, token.Length) == 0;

    /// <summary>Whether the file is a web source the TypeScript reader owns: Svelte, TypeScript or JavaScript.</summary>
    /// <param name="file">The source file path.</param>
    /// <returns>True for web sources; otherwise false.</returns>
    private static bool IsWebSource(string file)
    {
        var extension = Path.GetExtension(file);

        return string.Equals(extension, ".svelte", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".ts", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".js", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The 1-based line of a match in the source text.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="index">The match index the line is wanted for.</param>
    /// <returns>The 1-based line number.</returns>
    private static int LineOf(string text, int index)
    {
        var line = 1;

        for (var at = 0; at < index && at < text.Length; at++)
        {
            if (text[at] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    /// <summary>The reader of the route that marks the screen, or TypeScript when none does.</summary>
    /// <param name="model">The loaded project model that holds each computed screen.</param>
    /// <param name="screen">The screen record whose marking route reader is wanted.</param>
    /// <returns>The reader of the first computed screen for the record, or the TypeScript reader when none exists.</returns>
    private static string ReaderForScreen(ProjectModel model, Record screen)
    {
        var routes = ReadScreensFor(model, screen.Id);
        var route = routes.Count > 0 ? routes[0] : null;

        return route?.Reader ?? Finding.TypeScriptReader;
    }

    /// <summary>Decides whether findings on the screen carry a qualified reader.</summary>
    /// <param name="model">The loaded project model that holds the TypeScript qualification state.</param>
    /// <param name="screen">The screen record whose reader qualification is tested.</param>
    /// <returns>True when the marking reader is not TypeScript or the TypeScript reads are qualified; otherwise false.</returns>
    private static bool QualifiedForScreen(ProjectModel model, Record screen) =>
        ReaderForScreen(model, screen) != Finding.TypeScriptReader || model.TypeScriptQualified;

    /// <summary>The reader of the computed screen held in the element file, or TypeScript when none matches.</summary>
    /// <param name="model">The loaded project model that holds each computed screen.</param>
    /// <param name="element">The marked code element whose file decides the reader.</param>
    /// <returns>The matching screen reader, or the TypeScript reader when no screen file matches.</returns>
    private static string ReaderForElement(ProjectModel model, MarkedElement element)
    {
        var screen = model.Screens.FirstOrDefault(candidate =>
            string.Equals(ScreenFile(model, candidate.File), element.File, StringComparison.OrdinalIgnoreCase));

        return screen?.Reader ?? Finding.TypeScriptReader;
    }
}
