using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Cli.PlanWaves;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>
///     Proves the trace context section of the task packet, the screen gaps
///     section of the check, and the wave partitioning section of the impact
///     with a git diff, across records, code, OpenAPI metadata, screens, and tests.
/// </summary>
public sealed class ServeTraceAndGapsTests
{
    const string BorrowId = "use-case/lending.borrow-copy";

    /// <summary>The task packet trace context traverses records, code facets, OpenAPI operations, screens, and test proof planes in text and JSON.</summary>
    [Fact]
    public void TraceReturnsShortestCrossLayerPathsInJsonAndText()
    {
        using var prepared = ModelFixture.Prepare("large");
        var openApiPath = Path.Combine(prepared.Path, "apps", "web", "openapi.json");
        Directory.CreateDirectory(Path.GetDirectoryName(openApiPath)!);
        File.WriteAllText(
            openApiPath,
            """
            {
              "openapi": "3.1.0",
              "paths": {
                "/api/lending/loans": {
                  "post": {
                    "operationId": "BorrowCopy",
                    "x-litespec-use-case": "use-case/lending.borrow-copy",
                    "x-litespec-kind": "command",
                    "x-litespec-permissions": ["permission/lending.borrow"],
                    "x-litespec-refusals": [{"code": "lending.copy-not-available", "status": 409, "category": "conflict"}]
                  }
                }
              }
            }
            """);

        var projectPath = Path.Combine(prepared.Path, ".litespec", "project.yaml");
        var projectText = File.ReadAllText(projectPath);
        File.WriteAllText(
            projectPath,
            projectText.Replace(
                "platform: svelte",
                "platform: svelte\n  client:\n    contract: apps/web/openapi.json\n    generated: apps/web/src/lib/api",
                StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(prepared.Path, "apps", "web", "src", "lib", "api"));

        using var state = new ServeModel(ConsumerConfig.Load(prepared.Path));

        var model = state.Model;
        model.Implements.Add(new ImplementsLink("apps/web/src/lib/modules/lending/borrow.ts", BorrowId, "frontend-part", "mutation"));
        model.Proves.Add(new ProvesLink("Library.Tests.BorrowHttpTests.BorrowSucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds", true, true, false, "http"));
        model.Screens.Add(new CodeScreen(
            "web",
            "/borrow",
            "src/routes/borrow/+page.svelte",
            [new GeneratedOperation("BorrowCopy", "POST", "/api/lending/loans")],
            [BorrowId],
            ScreenId: "screen/library.borrow")
        {
            Calls = [new ScreenCall("BorrowCopy", BorrowId)],
        });

        var (jsonText, jsonError) = ServeTools.TaskPacketText(state, BorrowId, "json", depth: 3);
        Assert.False(jsonError);
        var payload = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(JsonNode.Parse(jsonText))["traceContext"]);
        Assert.Equal(BorrowId, payload["recordId"]!.GetValue<string>());
        var layers = Assert.IsType<JsonObject>(payload["layers"]);
        Assert.NotEmpty(Assert.IsType<JsonArray>(layers["record"]));
        Assert.NotEmpty(Assert.IsType<JsonArray>(layers["code"]));
        Assert.NotEmpty(Assert.IsType<JsonArray>(layers["openapi"]));
        Assert.NotEmpty(Assert.IsType<JsonArray>(layers["screen"]));
        Assert.NotEmpty(Assert.IsType<JsonArray>(layers["test"]));

        var openApiTargets = Assert.IsType<JsonArray>(layers["openapi"])
            .OfType<JsonObject>()
            .Select(item => item["id"]!.GetValue<string>())
            .ToList();
        Assert.Contains("POST /api/lending/loans", openApiTargets);

        var (facetText, facetError) = ServeTools.TaskPacketText(state, BorrowId, "json", depth: 2, facet: "mutation");
        Assert.False(facetError);
        var facetPayload = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(JsonNode.Parse(facetText))["traceContext"]);
        var facetCode = Assert.IsType<JsonArray>(facetPayload["layers"]!["code"]).OfType<JsonObject>().ToList();
        Assert.Single(facetCode);
        Assert.Contains("#mutation", facetCode[0]["id"]!.GetValue<string>(), StringComparison.Ordinal);

        var (planeText, planeError) = ServeTools.TaskPacketText(state, BorrowId, "json", depth: 3, plane: "http");
        Assert.False(planeError);
        var planePayload = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(JsonNode.Parse(planeText))["traceContext"]);
        var planeTests = Assert.IsType<JsonArray>(planePayload["layers"]!["test"]).OfType<JsonObject>().ToList();
        Assert.NotEmpty(planeTests);
        Assert.All(planeTests, t => Assert.Contains("#http", t["id"]!.GetValue<string>(), StringComparison.Ordinal));

        var (humanText, humanError) = ServeTools.TaskPacketText(state, BorrowId, "text", depth: 3);
        Assert.False(humanError);
        Assert.Contains("Trace context:", humanText, StringComparison.Ordinal);
        Assert.Contains($"Trace for {BorrowId}", humanText, StringComparison.Ordinal);
        Assert.Contains("OpenAPI (", humanText, StringComparison.Ordinal);
        Assert.Contains("POST /api/lending/loans", humanText, StringComparison.Ordinal);
    }

    /// <summary>The task packet rejects an unknown target, a non-positive trace depth, an invalid facet, an invalid plane, and an unknown format.</summary>
    [Fact]
    public void TraceRejectsInvalidArguments()
    {
        using var prepared = ModelFixture.Prepare("small");
        using var state = new ServeModel(ConsumerConfig.Load(prepared.Path));

        var (missingText, missingErr) = ServeTools.TaskPacketText(state, "use-case/lending.missing");
        Assert.True(missingErr);
        Assert.Contains("No record or implements link names target", missingText, StringComparison.Ordinal);

        var (depthText, depthErr) = ServeTools.TaskPacketText(state, BorrowId, "text", depth: 0);
        Assert.True(depthErr);
        Assert.Contains("positive integer", depthText, StringComparison.Ordinal);

        var (facetText, facetErr) = ServeTools.TaskPacketText(state, BorrowId, "text", facet: "BadFacet!");
        Assert.True(facetErr);
        Assert.Contains("Invalid facet", facetText, StringComparison.Ordinal);

        var (planeText, planeErr) = ServeTools.TaskPacketText(state, BorrowId, "text", plane: "quantum");
        Assert.True(planeErr);
        Assert.Contains("Invalid plane", planeText, StringComparison.Ordinal);

        var (formatText, formatErr) = ServeTools.TaskPacketText(state, BorrowId, "yaml");
        Assert.True(formatErr);
        Assert.Contains("Unknown format", formatText, StringComparison.Ordinal);
    }

    /// <summary>The screen gaps computation reports all six structured gap kinds with file+line fix packets.</summary>
    [Fact]
    public void ScreenGapsReportsAllSixGapKindsWithFileAndLine()
    {
        using var prepared = ModelFixture.Prepare("large");
        var frontend = Assert.Single(ConsumerConfig.Load(prepared.Path).Frontends);
        var routeRel = "src/routes/kiosk/+page.svelte";
        var routeAbs = Path.Combine(frontend.Path, "src", "routes", "kiosk", "+page.svelte");
        var loaderAbs = Path.Combine(frontend.Path, "src", "routes", "kiosk", "+page.ts");
        Directory.CreateDirectory(Path.GetDirectoryName(routeAbs)!);
        File.WriteAllText(routeAbs, "<!-- <implements>screen/library.kiosk</implements> -->\n<div>Kiosk</div>\n");
        File.WriteAllText(loaderAbs, "export const load = async () => {\n  await prefetch();\n};\n");

        // Configure OpenAPI contract declaring invalidates on borrow-copy.
        var openApiPath = Path.Combine(prepared.Path, "apps", "web", "openapi.json");
        Directory.CreateDirectory(Path.GetDirectoryName(openApiPath)!);
        File.WriteAllText(
            openApiPath,
            """
            {
              "openapi": "3.1.0",
              "paths": {
                "/api/lending/borrow": {
                  "post": {
                    "operationId": "BorrowCopy",
                    "x-litespec-use-case": "use-case/lending.borrow-copy",
                    "x-litespec-kind": "command",
                    "x-litespec-invalidates": ["use-case/lending.list-loans"]
                  }
                }
              }
            }
            """);

        // Add a screen record offering both a query (list-loans) and a mutation (borrow-copy), plus a permission.
        var screenYaml = Path.Combine(prepared.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "kiosk", "kiosk.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(screenYaml)!);
        File.WriteAllText(
            screenYaml,
            """
            type: screen
            id: screen/library.kiosk
            title: Kiosk
            owner: lending-team
            status: approved
            entryPoint: entry-point/library-app
            route: /kiosk
            permissions:
              - permission/lending.borrow
            offers:
              - use-case/lending.borrow-copy
              - use-case/lending.list-loans
            """);
        File.WriteAllText(Path.ChangeExtension(screenYaml, ".md"), "# Kiosk\n\nKiosk screen.\n");

        var listLoansYaml = Path.Combine(prepared.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "list-loans", "list-loans.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(listLoansYaml)!);
        File.WriteAllText(
            listLoansYaml,
            """
            type: use-case
            id: use-case/lending.list-loans
            title: List loans
            owner: lending-team
            status: approved
            kind: query
            """);
        File.WriteAllText(Path.ChangeExtension(listLoansYaml, ".md"), "# List loans\n\nLists loans.\n");

        var projectPath = Path.Combine(prepared.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectPath,
            File.ReadAllText(projectPath).Replace(
                "platform: svelte",
                "platform: svelte\n  client:\n    contract: apps/web/openapi.json\n    generated: apps/web/src/lib/api",
                StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(prepared.Path, "apps", "web", "src", "lib", "api"));

        using var state = new ServeModel(ConsumerConfig.Load(prepared.Path));
        var model = state.Model;

        // Seed screen and fe-reader facts directly to verify deterministic gap extraction.
        model.Screens.Add(new CodeScreen(frontend.Name, "/kiosk", routeRel, [], [], ScreenId: "screen/library.kiosk", Line: 1));
        var facts = new ModelBuilder.FrontendCodingFacts(
            new Dictionary<string, TsConfigFlagsFact>(StringComparer.Ordinal),
            [new InvalidationFact(routeAbs, 20, "borrowCopy", [])],
            [new PrefetchFact(loaderAbs, 2, "listLoans", HasCatch: false)],
            [],
            [new RefusalSwitchFact(routeAbs, 12, BorrowId, [], UsesSharedPresenter: false)]);

        var (jsonText, jsonErr) = ServeScreenGapTools.ScreenGapsText(state, "screen/library.kiosk", "json", facts);
        Assert.False(jsonErr);

        var payload = Assert.IsType<JsonObject>(JsonNode.Parse(jsonText));
        Assert.Equal("screen/library.kiosk", payload["screenId"]!.GetValue<string>());
        var gaps = Assert.IsType<JsonArray>(payload["gaps"]).OfType<JsonObject>().ToList();
        var kinds = gaps.Select(g => g["kind"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);

        Assert.Contains("missing-query-call", kinds);
        Assert.Contains("missing-mutation-call", kinds);
        Assert.Contains("missing-permission-gate", kinds);
        Assert.Contains("missing-refusal-case", kinds);
        Assert.Contains("missing-invalidation", kinds);
        Assert.Contains("uncaught-prefetch", kinds);

        Assert.All(gaps, gap =>
        {
            Assert.True(gap["file"]!.GetValue<string>().Length > 0);
            Assert.True(gap["line"]!.GetValue<int>() >= 1);
            Assert.True(gap["fix"]!.GetValue<string>().Length > 0);
        });

        var (humanText, humanErr) = ServeScreenGapTools.ScreenGapsText(state, "screen/library.kiosk", "text", facts);
        Assert.False(humanErr);
        Assert.Contains("Screen gaps for screen/library.kiosk:", humanText, StringComparison.Ordinal);
        Assert.Contains("[uncaught-prefetch]", humanText, StringComparison.Ordinal);
    }

    /// <summary>The screen gaps computation returns zero gaps when calls, permissions, refusals, invalidations, and prefetches are satisfied, and errors on unknown screen and unknown format.</summary>
    [Fact]
    public void ScreenGapsPassesWhenSatisfiedAndRejectsUnknownScreen()
    {
        using var prepared = ModelFixture.Prepare("large");
        var frontend = Assert.Single(ConsumerConfig.Load(prepared.Path).Frontends);
        var routeRel = "src/routes/kiosk/+page.svelte";
        var routeAbs = Path.Combine(frontend.Path, "src", "routes", "kiosk", "+page.svelte");
        var loaderAbs = Path.Combine(frontend.Path, "src", "routes", "kiosk", "+page.ts");
        Directory.CreateDirectory(Path.GetDirectoryName(routeAbs)!);
        File.WriteAllText(routeAbs, "const canBorrow = hasPermission('permission/lending.borrow') && hasPermission('permission/borrow-copy');\n");
        File.WriteAllText(loaderAbs, "export const load = async () => { try { await prefetch(); } catch {} };\n");

        var screenYaml = Path.Combine(prepared.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "kiosk", "kiosk.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(screenYaml)!);
        File.WriteAllText(
            screenYaml,
            """
            type: screen
            id: screen/library.kiosk
            title: Kiosk
            owner: lending-team
            status: approved
            entryPoint: entry-point/library-app
            route: /kiosk
            permissions:
              - permission/lending.borrow
            offers:
              - use-case/lending.borrow-copy
            """);
        File.WriteAllText(Path.ChangeExtension(screenYaml, ".md"), "# Kiosk\n\nKiosk screen.\n");

        using var state = new ServeModel(ConsumerConfig.Load(prepared.Path));
        var model = state.Model;
        model.Screens.Add(new CodeScreen(frontend.Name, "/kiosk", routeRel, [], [BorrowId], ScreenId: "screen/library.kiosk", Line: 1));
        var facts = new ModelBuilder.FrontendCodingFacts(
            new Dictionary<string, TsConfigFlagsFact>(StringComparer.Ordinal),
            [],
            [new PrefetchFact(loaderAbs, 1, BorrowId, HasCatch: true)],
            [],
            [new RefusalSwitchFact(routeAbs, 5, BorrowId, [], UsesSharedPresenter: true)]);

        var (jsonText, jsonErr) = ServeScreenGapTools.ScreenGapsText(state, "screen/library.kiosk", "json", facts);
        Assert.False(jsonErr);
        var payload = Assert.IsType<JsonObject>(JsonNode.Parse(jsonText));
        Assert.Equal(0, payload["gapCount"]!.GetValue<int>());

        var (missingText, missingErr) = ServeScreenGapTools.ScreenGapsText(state, "screen/library.missing", "text");
        Assert.True(missingErr);
        Assert.Contains("No screen record", missingText, StringComparison.Ordinal);

        var (fmtText, fmtErr) = ServeScreenGapTools.ScreenGapsText(state, "screen/library.kiosk", "xml");
        Assert.True(fmtErr);
        Assert.Contains("Unknown format", fmtText, StringComparison.Ordinal);
    }

    /// <summary>The impact wave partitioning diff filters to changed-record transitive impact slices and an invalid diff ref is an error.</summary>
    [Fact]
    public void ImpactWavePartitioningDiffFiltersToTransitivelyImpactedSlices()
    {
        using var prepared = ModelFixture.Prepare("small");
        InitGitRepo(prepared.Path);

        // Editing aggregate/lending.hold impacts only aggregate/lending.hold (not copy or loan).
        // No other slice depends on the hold slice, so the diff filter keeps
        // the edited slice alone. A loan use case no longer isolates that
        // way: the completed copy transitions name the loan use cases, so
        // the copy and hold slices now reach a loan edit transitively.
        var holdFile = Path.Combine(prepared.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "aggregate.yaml");
        File.WriteAllText(holdFile, File.ReadAllText(holdFile).Replace("title: Hold", "title: Hold updated", StringComparison.Ordinal));

        using (var state = new ServeModel(ConsumerConfig.Load(prepared.Path)))
        {
            var (holdText, holdErr) = ServeTools.ImpactText(state, BorrowId, "json", "HEAD");
            Assert.False(holdErr);
            var holdReport = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(JsonNode.Parse(holdText))["waves"]);
            Assert.Equal("HEAD", holdReport["diff"]!.GetValue<string>());
            var holdSlices = Assert.IsType<JsonArray>(holdReport["slices"]).OfType<JsonObject>().Select(s => s["id"]!.GetValue<string>()).ToList();
            Assert.Equal(["aggregate/lending.hold"], holdSlices);

            // Invalid git ref reports an error.
            var (badText, badErr) = ServeTools.ImpactText(state, BorrowId, "json", "nonexistent-ref-xyz");
            Assert.True(badErr);
            Assert.Contains("Cannot read changes", badText, StringComparison.Ordinal);
        }

        // Now reset the hold edit and instead edit aggregate/lending.copy: loan and hold both depend on copy, so all 3 transitively impact.
        RunGit(prepared.Path, "checkout", "--", ".");
        var copyFile = Path.Combine(prepared.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "copies", "aggregate.yaml");
        File.WriteAllText(copyFile, File.ReadAllText(copyFile).Replace("title: Copy", "title: Copy updated", StringComparison.Ordinal));

        using (var state = new ServeModel(ConsumerConfig.Load(prepared.Path)))
        {
            var (copyText, copyErr) = ServeTools.ImpactText(state, BorrowId, "json", "HEAD");
            Assert.False(copyErr);
            var copyReport = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(JsonNode.Parse(copyText))["waves"]);
            var copySlices = Assert.IsType<JsonArray>(copyReport["slices"]).OfType<JsonObject>().Select(s => s["id"]!.GetValue<string>()).ToList();
            Assert.Contains("aggregate/lending.copy", copySlices);
            Assert.Contains("aggregate/lending.loan", copySlices);
            Assert.Contains("aggregate/lending.hold", copySlices);
        }
    }

    /// <summary>
    ///     Permission gaps stay reported when only UI text or unrelated identifiers match a verb,
    ///     multi-mutation invalidations stay isolated per command, and shared presenters apply per offered use case.
    /// </summary>
    [Fact]
    public void ScreenGapsEnforcesAnchoredPermissionsMultiMutationIsolationAndPerUseCasePresenters()
    {
        using var prepared = ModelFixture.Prepare("large");
        var frontend = Assert.Single(ConsumerConfig.Load(prepared.Path).Frontends);
        var routeRel = "src/routes/desk/+page.svelte";
        var routeAbs = Path.Combine(frontend.Path, "src", "routes", "desk", "+page.svelte");
        Directory.CreateDirectory(Path.GetDirectoryName(routeAbs)!);

        // Plain UI copy ("Borrow") and camelCase helper ("borrowCopy") must NOT suppress missing-permission-gate.
        File.WriteAllText(
            routeAbs,
            "<div>Borrow copy</div>\n<script>const borrowCopy = () => {};</script>\n");

        var openApiPath = Path.Combine(prepared.Path, "apps", "web", "openapi.json");
        Directory.CreateDirectory(Path.GetDirectoryName(openApiPath)!);
        File.WriteAllText(
            openApiPath,
            """
            {
              "openapi": "3.1.0",
              "paths": {
                "/api/lending/borrow": {
                  "post": {
                    "operationId": "BorrowCopy",
                    "x-litespec-use-case": "use-case/lending.borrow-copy",
                    "x-litespec-kind": "command",
                    "x-litespec-invalidates": ["use-case/lending.list-loans"]
                  }
                },
                "/api/lending/return": {
                  "post": {
                    "operationId": "ReturnCopy",
                    "x-litespec-use-case": "use-case/lending.return-copy",
                    "x-litespec-kind": "command",
                    "x-litespec-invalidates": ["use-case/lending.list-loans"]
                  }
                }
              }
            }
            """);

        var screenYaml = Path.Combine(prepared.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "desk", "desk.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(screenYaml)!);
        File.WriteAllText(
            screenYaml,
            """
            type: screen
            id: screen/library.desk
            title: Desk
            owner: lending-team
            status: approved
            entryPoint: entry-point/library-app
            route: /desk
            offers:
              - use-case/lending.borrow-copy
              - use-case/lending.return-copy
              - use-case/lending.list-loans
            """);
        File.WriteAllText(Path.ChangeExtension(screenYaml, ".md"), "# Desk\n\nDesk screen.\n");

        var listLoansYaml = Path.Combine(prepared.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "list-loans", "list-loans.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(listLoansYaml)!);
        File.WriteAllText(
            listLoansYaml,
            """
            type: use-case
            id: use-case/lending.list-loans
            title: List loans
            owner: lending-team
            status: approved
            kind: query
            """);
        File.WriteAllText(Path.ChangeExtension(listLoansYaml, ".md"), "# List loans\n\nLists loans.\n");

        var projectPath = Path.Combine(prepared.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectPath,
            File.ReadAllText(projectPath).Replace(
                "platform: svelte",
                "platform: svelte\n  client:\n    contract: apps/web/openapi.json\n    generated: apps/web/src/lib/api",
                StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(prepared.Path, "apps", "web", "src", "lib", "api"));

        using var state = new ServeModel(ConsumerConfig.Load(prepared.Path));
        var model = state.Model;
        const string returnId = "use-case/lending.return-copy";
        model.Screens.Add(new CodeScreen(frontend.Name, "/desk", routeRel, [], [BorrowId, returnId, "use-case/lending.list-loans"], ScreenId: "screen/library.desk", Line: 1));

        // borrowCopy invalidates listLoans, returnCopy does NOT; borrowCopy uses shared presenter, returnCopy has an empty switch.
        var facts = new ModelBuilder.FrontendCodingFacts(
            new Dictionary<string, TsConfigFlagsFact>(StringComparer.Ordinal),
            [new InvalidationFact(routeAbs, 10, "borrowCopy", ["listLoans"])],
            [],
            [],
            [
                new RefusalSwitchFact(routeAbs, 15, BorrowId, [], UsesSharedPresenter: true),
                new RefusalSwitchFact(routeAbs, 25, returnId, [], UsesSharedPresenter: false),
            ]);

        var (jsonText, jsonErr) = ServeScreenGapTools.ScreenGapsText(state, "screen/library.desk", "json", facts);
        Assert.False(jsonErr);
        var gaps = Assert.IsType<JsonArray>(Assert.IsType<JsonObject>(JsonNode.Parse(jsonText))["gaps"]).OfType<JsonObject>().ToList();

        Assert.Contains(gaps, g => g["kind"]!.GetValue<string>() == "missing-permission-gate" && g["subject"]!.GetValue<string>() == "permission/borrow-copy");
        Assert.Contains(gaps, g => g["kind"]!.GetValue<string>() == "missing-invalidation" && g["subject"]!.GetValue<string>() == $"{returnId} -> use-case/lending.list-loans");
        Assert.DoesNotContain(gaps, g => g["kind"]!.GetValue<string>() == "missing-invalidation" && g["subject"]!.GetValue<string>() == $"{BorrowId} -> use-case/lending.list-loans");
        Assert.Contains(gaps, g => g["kind"]!.GetValue<string>() == "missing-refusal-case" && g["subject"]!.GetValue<string>() == "lending.loan-not-active");
        Assert.DoesNotContain(gaps, g => g["kind"]!.GetValue<string>() == "missing-refusal-case" && g["subject"]!.GetValue<string>() == "lending.copy-not-available");

        // Now verify anchored permissions.BorrowCopy satisfies the permission gate.
        File.WriteAllText(routeAbs, "<script>if (can(permissions.BorrowCopy)) {}</script>\n");
        var (anchoredText, anchoredErr) = ServeScreenGapTools.ScreenGapsText(state, "screen/library.desk", "json", facts);
        Assert.False(anchoredErr);
        var anchoredGaps = Assert.IsType<JsonArray>(Assert.IsType<JsonObject>(JsonNode.Parse(anchoredText))["gaps"]).OfType<JsonObject>().ToList();
        Assert.DoesNotContain(anchoredGaps, g => g["kind"]!.GetValue<string>() == "missing-permission-gate");
    }

    /// <summary>The task packet trace context preserves faceted branches even when a shorter un-faceted path reaches the same intermediate node first, and combines facet and plane filters.</summary>
    [Fact]
    public void TraceFacetPreservesBranchesBeyondUnfacetedShortcutAndCombinesWithPlane()
    {
        using var prepared = ModelFixture.Prepare("large");
        using var state = new ServeModel(ConsumerConfig.Load(prepared.Path));
        var model = state.Model;

        // aggregate/lending.copy is reached in 1 un-faceted hop from BorrowId, AND in 2 hops through bridge.ts#mutation.
        model.Implements.Add(new ImplementsLink("apps/web/src/lib/modules/lending/bridge.ts", BorrowId, "frontend-part", "mutation"));
        model.Implements.Add(new ImplementsLink("apps/web/src/lib/modules/lending/bridge.ts", "aggregate/lending.copy", "frontend-part", "mutation"));
        model.Proves.Add(new ProvesLink("Library.Tests.BorrowHttpTests.BorrowSucceeds", "scenario/borrow-copy.borrowing-an-available-copy-succeeds", true, true, false, "http"));

        var (facetText, facetErr) = ServeTools.TaskPacketText(state, BorrowId, "json", depth: 3, facet: "mutation");
        Assert.False(facetErr);
        var facetPayload = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(JsonNode.Parse(facetText))["traceContext"]);
        var recordTargets = Assert.IsType<JsonArray>(facetPayload["layers"]!["record"])
            .OfType<JsonObject>()
            .Select(item => item["id"]!.GetValue<string>())
            .ToList();
        Assert.Contains("aggregate/lending.copy", recordTargets);
        Assert.Contains("rule/lending.copy-barcode-unique", recordTargets);

        var (combinedText, combinedErr) = ServeTools.TaskPacketText(state, BorrowId, "json", depth: 3, facet: "mutation", plane: "http");
        Assert.False(combinedErr);
        var combinedLayers = Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(Assert.IsType<JsonObject>(JsonNode.Parse(combinedText))["traceContext"])["layers"]);
        Assert.NotEmpty(Assert.IsType<JsonArray>(combinedLayers["code"]));
        Assert.NotEmpty(Assert.IsType<JsonArray>(combinedLayers["test"]));
    }

    /// <summary>The check screen gaps section reports the gaps of the screen on a touched route path and omits screens off the touched paths.</summary>
    [Fact]
    public void CheckIncludesScreenGapsForTouchedScreenPath()
    {
        using var prepared = ModelFixture.Prepare("large");
        var frontend = Assert.Single(ConsumerConfig.Load(prepared.Path).Frontends);
        var routeRel = "src/routes/kiosk/+page.svelte";
        var routeAbs = Path.Combine(frontend.Path, "src", "routes", "kiosk", "+page.svelte");
        Directory.CreateDirectory(Path.GetDirectoryName(routeAbs)!);
        File.WriteAllText(routeAbs, "<!-- <implements>screen/library.kiosk</implements> -->\n<div>Kiosk</div>\n");

        var screenYaml = Path.Combine(prepared.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "kiosk", "kiosk.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(screenYaml)!);
        File.WriteAllText(
            screenYaml,
            """
            type: screen
            id: screen/library.kiosk
            title: Kiosk
            owner: lending-team
            status: approved
            entryPoint: entry-point/library-app
            route: /kiosk
            permissions:
              - permission/lending.borrow
            offers:
              - use-case/lending.borrow-copy
              - use-case/lending.list-loans
            """);
        File.WriteAllText(Path.ChangeExtension(screenYaml, ".md"), "# Kiosk\n\nKiosk screen.\n");

        var listLoansYaml = Path.Combine(prepared.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "list-loans", "list-loans.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(listLoansYaml)!);
        File.WriteAllText(
            listLoansYaml,
            """
            type: use-case
            id: use-case/lending.list-loans
            title: List loans
            owner: lending-team
            status: approved
            kind: query
            """);
        File.WriteAllText(Path.ChangeExtension(listLoansYaml, ".md"), "# List loans\n\nLists loans.\n");

        using var state = new ServeModel(ConsumerConfig.Load(prepared.Path));
        state.Model.Screens.Add(new CodeScreen(frontend.Name, "/kiosk", routeRel, [], [], ScreenId: "screen/library.kiosk", Line: 1));

        var (touchedText, touchedErr) = ServeTools.CheckText(state, [routeAbs]);
        Assert.False(touchedErr);
        Assert.Contains("Screen gaps for screen/library.kiosk:", touchedText, StringComparison.Ordinal);
        Assert.Contains("missing-query-call", touchedText, StringComparison.Ordinal);
        Assert.Contains("missing-mutation-call", touchedText, StringComparison.Ordinal);

        var (untouchedText, untouchedErr) = ServeTools.CheckText(state, [Path.Combine(prepared.Path, "apps", "api")]);
        Assert.False(untouchedErr);
        Assert.DoesNotContain("Screen gaps for screen/library.kiosk:", untouchedText, StringComparison.Ordinal);
    }

    static void InitGitRepo(string root)
    {
        RunGit(root, "init");
        RunGit(root, "config", "user.email", "test@example.com");
        RunGit(root, "config", "user.name", "Test User");
        RunGit(root, "add", ".");
        RunGit(root, "commit", "-m", "initial");
    }

    static void RunGit(string root, params string[] args)
    {
        var result = ProcessRunner.Git(root, args);
        Assert.True(result.Status == 0, $"git {string.Join(' ', args)} failed: {result.Error}");
    }
}
