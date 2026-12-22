using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers;
using LiteSpec.Cli.Model.Ui;
using Record = LiteSpec.Cli.Model.Records.Record;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Tests for <see cref="FrontendRefusalChecks"/>, the Playwright route suite coverage of <see cref="RouteCoverageChecks"/>, and the frontend closed-folder relaxations.</summary>
public sealed class FrontendRefusalCheckTests
{
    /// <summary>A refusal switch that leaves one declared refusal unhandled reports frontend-refusal-unhandled for that code.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "frontend refusal switch missing a declared refusal reports frontend-refusal-unhandled")]
    public void UnhandledDeclaredRefusalIsReported()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = ModelWith(root.Path, BorrowCopyModelRecords());

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/refusal.ts"),
                4,
                "borrowCopy",
                ["lending.copy-not-available"],
                false));

        var finding = Assert.Single(findings);
        Assert.Equal("frontend-refusal-unhandled", finding.Code);
        Assert.Equal("lending.borrow-limit-reached", finding.Subject);
    }

    /// <summary>Two switches for one use case that together cover every declared refusal report nothing.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "frontend refusal switches covering every declared refusal pass")]
    public void FullyHandledRefusalSwitchesPass()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = ModelWith(root.Path, BorrowCopyModelRecords());

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/refusal.ts"),
                4,
                "borrowCopy",
                ["lending.copy-not-available"],
                false),
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/state.svelte.ts"),
                9,
                "borrow-copy",
                ["lending.borrow-limit-reached"],
                false));

        Assert.Empty(findings);
    }

    /// <summary>A switch that delegates to the shared refusal presenter reports nothing, even with no cases.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "frontend refusal switch through the shared presenter passes")]
    public void SharedPresenterSwitchPasses()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = ModelWith(root.Path, BorrowCopyModelRecords());

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/refusal.ts"),
                4,
                "borrowCopy",
                [],
                true));

        Assert.Empty(findings);
    }

    /// <summary>A switch attributed by a full refusal-handler facet identifier resolves to that use case.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "frontend refusal switch with a facet identifier resolves its use case")]
    public void FacetIdentifierResolvesUseCase()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = ModelWith(root.Path, BorrowCopyModelRecords());

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/refusal.ts"),
                4,
                "use-case/library.borrow-copy#refusal-handler",
                ["lending.borrow-limit-reached"],
                false));

        var finding = Assert.Single(findings);
        Assert.Equal("lending.copy-not-available", finding.Subject);
    }

    /// <summary>A switch in a screen slice that handles nothing reports each refusal its offered use case declares.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "frontend screen slice switch is checked against the offered use case refusals")]
    public void ScreenSliceSwitchCheckedAgainstOffers()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = ModelWith(
            root.Path,
            [.. BorrowCopyModelRecords(),
            RecordOf(
                "screen",
                "screen/library-app.loan-detail",
                """{"type":"screen","id":"screen/library-app.loan-detail","title":"Loan Detail","route":"/loans/{loanId}","offers":["use-case/library.borrow-copy"]}""")]);

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/view.ts"),
                7,
                "presentDetailRefusal",
                [],
                false));

        Assert.Equal(2, findings.Count);
        Assert.Contains(findings, finding => finding.Subject == "lending.copy-not-available");
        Assert.Contains(findings, finding => finding.Subject == "lending.borrow-limit-reached");
    }

    /// <summary>A generated per-use-case command slice switch resolves to its own use case, not to the screen: it is checked only against that use case's refusals.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "frontend split command slice switch resolves to its use case, not the screen")]
    public void SplitCommandSliceResolvesToItsUseCaseNotScreen()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = LoanDetailModelWithTwoCommands(root.Path);

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/commands/borrow-copy.generated.ts"),
                29,
                "refusalCopyForBorrowCopy",
                ["lending.copy-not-available"],
                false));

        var finding = Assert.Single(findings);
        Assert.Equal("lending.borrow-limit-reached", finding.Subject);
        Assert.Contains("use-case/library.borrow-copy", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("screen/library-app.loan-detail", finding.Message, StringComparison.Ordinal);

        var complete = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/commands/borrow-copy.generated.ts"),
                29,
                "refusalCopyForBorrowCopy",
                ["lending.copy-not-available", "lending.borrow-limit-reached"],
                false));

        Assert.Empty(complete);
    }

    /// <summary>A generated per-use-case command slice switch whose enclosing name names no use case still resolves by its file stem to its own use case.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "frontend split command slice stem resolves to its use case without a helper name")]
    public void SplitCommandSliceStemResolvesToItsUseCase()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = LoanDetailModelWithTwoCommands(root.Path);

        var complete = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/commands/borrow-copy.generated.ts"),
                29,
                "presentSliceRefusal",
                ["lending.copy-not-available", "lending.borrow-limit-reached"],
                false));

        Assert.Empty(complete);

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/commands/borrow-copy.generated.ts"),
                29,
                "presentSliceRefusal",
                ["lending.copy-not-available"],
                false));

        var finding = Assert.Single(findings);
        Assert.Equal("lending.borrow-limit-reached", finding.Subject);
        Assert.Contains("use-case/library.borrow-copy", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A switch marked with an exact screen route facet resolves directly to that screen's offered use-case refusals even outside a screens folder.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "frontend refusal switch with a screen route facet resolves its offered use case refusals")]
    public void ScreenRouteFacetMarkResolvesOfferedUseCaseRefusals()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = ModelWith(
            root.Path,
            [.. BorrowCopyModelRecords(),
            RecordOf(
                "screen",
                "screen/library-app.loan-detail",
                """{"type":"screen","id":"screen/library-app.loan-detail","title":"Loan Detail","route":"/loans/{loanId}","offers":["use-case/library.borrow-copy"]}""")]);

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/misc/refusal-handler.ts"),
                5,
                "presentDetailRefusal",
                ["lending.borrow-limit-reached"],
                false,
                ["screen/library-app.loan-detail#route"],
                "route"));

        var finding = Assert.Single(findings);
        Assert.Equal("lending.copy-not-available", finding.Subject);

        var directFindings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/misc/direct-route.ts"),
                9,
                "screen/library-app.loan-detail#route",
                ["lending.copy-not-available"],
                false));

        var directFinding = Assert.Single(directFindings);
        Assert.Equal("lending.borrow-limit-reached", directFinding.Subject);
    }

    /// <summary>A switch that names no declared use case or screen reports nothing, and a derived generic refusal counts as declared.</summary>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "unresolved frontend refusal switch passes and derived refusals are required")]
    public void UnresolvedSwitchPassesAndDerivedRefusalIsRequired()
    {
        using var root = TestCli.Temp("frontend-refusals");
        var model = ModelWith(root.Path, BorrowCopyModelRecords());
        model.DerivedRefusals["use-case/library.borrow-copy"] = ["lending.derived-generic"];

        var unresolved = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/misc/tool.ts"),
                2,
                "unknownThing",
                [],
                false));
        Assert.Empty(unresolved);

        var findings = RunRefusals(model,
            new RefusalSwitchFact(
                Path.Combine(root.Path, "apps/web/src/lib/screens/loan-detail/refusal.ts"),
                4,
                "borrowCopy",
                ["lending.copy-not-available", "lending.borrow-limit-reached"],
                false));

        var finding = Assert.Single(findings);
        Assert.Equal("lending.derived-generic", finding.Subject);
    }

    /// <summary>Runs the frontend refusal check over the given switches and keeps its findings.</summary>
    /// <param name="model">The project model holding the records.</param>
    /// <param name="switches">The refusal switches to check.</param>
    /// <returns>The frontend-refusal-unhandled findings.</returns>
    static List<Finding> RunRefusals(ProjectModel model, params RefusalSwitchFact[] switches)
    {
        var findings = new List<Finding>();
        FrontendRefusalChecks.CheckSwitches(model, switches, findings);
        return findings.Where(finding => finding.Code == "frontend-refusal-unhandled").ToList();
    }

    /// <summary>The borrow-copy use case with one refusal in its results and one result entry, as the small library fixture states them.</summary>
    /// <returns>The use case and result entry records.</returns>
    static Record[] BorrowCopyModelRecords() =>
    [
        RecordOf(
            "use-case",
            "use-case/library.borrow-copy",
            """{"type":"use-case","id":"use-case/library.borrow-copy","title":"Borrow copy","kind":"command","results":[{"id":"result/borrow-copy.borrowed","outcome":"success"},{"id":"result/borrow-copy.copy-unavailable","outcome":"refusal","refusal":"refusal/lending.copy-not-available"}]}"""),
        RecordOf(
            "result",
            "result/borrow-copy.borrow-limit-reached",
            """{"type":"result","id":"result/borrow-copy.borrow-limit-reached","outcome":"refusal","refusal":"refusal/lending.borrow-limit-reached"}""",
            "use-case/library.borrow-copy"),
    ];

    /// <summary>The loan-detail screen offering borrow-copy and extend-loan, each with its own declared refusals.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <returns>The project model.</returns>
    static ProjectModel LoanDetailModelWithTwoCommands(string root) => ModelWith(
        root,
        [.. BorrowCopyModelRecords(),
        RecordOf(
            "use-case",
            "use-case/library.extend-loan",
            """{"type":"use-case","id":"use-case/library.extend-loan","title":"Extend loan","kind":"command","results":[{"id":"result/extend-loan.extended","outcome":"success"},{"id":"result/extend-loan.extend-not-allowed","outcome":"refusal","refusal":"refusal/lending.extend-not-allowed"}]}"""),
        RecordOf(
            "screen",
            "screen/library-app.loan-detail",
            """{"type":"screen","id":"screen/library-app.loan-detail","title":"Loan Detail","route":"/loans/{loanId}","offers":["use-case/library.borrow-copy","use-case/library.extend-loan"]}""")]);

    /// <summary>Builds one model record from its JSON fields.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record identifier.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <param name="pageId">The carrying page identifier for an entry record, or null.</param>
    /// <returns>The model record.</returns>
    static Record RecordOf(string type, string id, string json, string? pageId = null)
    {
        using var document = JsonDocument.Parse(json);
        return new Record
        {
            Type = type,
            Id = id,
            File = Path.Combine("records", id.Replace('/', Path.DirectorySeparatorChar) + ".yaml"),
            Line = 1,
            Raw = document.RootElement.Clone(),
            PageId = pageId,
        };
    }

    /// <summary>Builds a project model over a minimal consumer with a Svelte frontend.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="records">The records the model holds.</param>
    /// <returns>The project model.</returns>
    static ProjectModel ModelWith(string root, params Record[] records)
    {
        WriteFile(
            root,
            ".litespec/project.yaml",
            """
            schemaVersion: 1
            project:
              name: Library
            size: small
            shape: server
            stacks:
            - dotnet
            - svelte
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            frontends:
            - name: web
              path: apps/web
              platform: svelte
            """);
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.AddRange(records);
        return model;
    }

    /// <summary>Writes a file under the temporary consumer root.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="relative">The forward-slash relative path.</param>
    /// <param name="content">The file text.</param>
    static void WriteFile(string root, string relative, string content)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    /// <summary>A Playwright route specification whose goto targets visit every screen route covers them with no route-suite.json.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "Playwright spec goto targets cover every screen without route-suite.json")]
    public void SpecGotoTargetsCoverScreens()
    {
        using var root = CreateRouteConsumer(
            "apps/web/tests/routes/every-route.spec.ts",
            """
            import { test } from "@playwright/test";
            test("loans", async ({ page }) => { await page.goto("/loans"); });
            test("loan detail", async ({ page }) => { await page.goto(`/loans/${loanId}`); });
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "ui-route-suite-missing");
    }

    /// <summary>A Playwright specification naming screens through screen annotations and a route table covers them, at a declared spec file path.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "Playwright spec screen annotations and route table cover every screen")]
    public void SpecAnnotationsAndRouteTableCoverScreens()
    {
        using var root = CreateRouteConsumer(
            "apps/web/tests/routes/loans.spec.ts",
            """
            import { test } from "@playwright/test";
            const routes = ["/loans/loan-101"];
            test("loans", async ({ page }) => {
              screen("screen/library-app.loan-list");
              await page.goto(routes[0]);
            });
            """,
            routeSuiteValue: "apps/web/tests/routes/loans.spec.ts");

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "ui-route-suite-missing");
    }

    /// <summary>A Playwright specification that visits only one screen route reports the uncovered screen.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "partial Playwright spec coverage reports the uncovered screen")]
    public void PartialSpecCoverageReportsUncoveredScreen()
    {
        using var root = CreateRouteConsumer(
            "apps/web/tests/routes/every-route.spec.ts",
            """
            import { test } from "@playwright/test";
            test("loans", async ({ page }) => { await page.goto("/loans"); });
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-route-suite-missing");
        Assert.Equal("screen/library-app.loan-detail", finding.Subject);
        Assert.Contains("Playwright route suite does not cover", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A dev-only gallery screen needs no route suite coverage beside the product screens.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "dev gallery screen is exempt from route suite coverage")]
    public void DevGalleryScreenIsExemptFromCoverage()
    {
        using var root = CreateRouteConsumer(
            "apps/web/tests/routes/every-route.spec.ts",
            """
            import { test } from "@playwright/test";
            test("loans", async ({ page }) => { await page.goto("/loans"); });
            test("loan detail", async ({ page }) => { await page.goto("/loans/loan-101"); });
            """,
            includeDevScreen: true);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "ui-route-suite-missing");
    }

    /// <summary>Creates a temporary consumer with two product screens, an optional dev gallery screen, and one Playwright route specification.</summary>
    /// <param name="specRelative">The specification path under the root.</param>
    /// <param name="specContent">The specification source text.</param>
    /// <param name="routeSuiteValue">The declared routeSuite path value.</param>
    /// <param name="includeDevScreen">Whether a dev gallery screen record stands beside the product screens.</param>
    /// <returns>The temporary consumer folder.</returns>
    static TempFolder CreateRouteConsumer(
        string specRelative,
        string specContent,
        string routeSuiteValue = "apps/web/tests/routes",
        bool includeDevScreen = false)
    {
        var root = TestCli.Temp("frontend-route-spec");
        WriteFile(
            root.Path,
            ".litespec/project.yaml",
            $$"""
            schemaVersion: 1
            project:
              name: Library
            size: small
            shape: server
            stacks:
            - dotnet
            - svelte
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            frontends:
            - name: web
              path: apps/web
              platform: svelte
              entryPoint: entry-point/library-app
              routeSuite: {{routeSuiteValue}}
              ui:
                profile: application-balanced
            """);
        TestRecords.Write(
            root.Path,
            ".litespec/behavior/entry-points/library-app/entry-point.yaml",
            """{"type":"entry-point","id":"entry-point/library-app","title":"Library App","summary":"Readers browse loans.","kind":"browser","authentication":["session"],"audience":["actor/reader"]}""");
        TestRecords.Write(
            root.Path,
            ".litespec/behavior/entry-points/library-app/screens/library-app.loan-list/library-app.loan-list.yaml",
            """{"type":"screen","id":"screen/library-app.loan-list","title":"Loan List","summary":"Lists active loans.","route":"/loans","job":"Find an active loan.","offers":[],"leadsTo":[]}""");
        TestRecords.Write(
            root.Path,
            ".litespec/behavior/entry-points/library-app/screens/library-app.loan-detail/library-app.loan-detail.yaml",
            """{"type":"screen","id":"screen/library-app.loan-detail","title":"Loan Detail","summary":"Shows one loan.","route":"/loans/{loanId}","job":"Inspect one loan.","offers":[],"leadsTo":[]}""");

        if (includeDevScreen)
        {
            TestRecords.Write(
                root.Path,
                ".litespec/behavior/entry-points/library-app/screens/library-app.ui-gallery/library-app.ui-gallery.yaml",
                """{"type":"screen","id":"screen/library-app.ui-gallery","title":"UI Gallery","summary":"Presents every component.","route":"/dev/ui-gallery","job":"Present components.","offers":[],"leadsTo":[]}""");
        }

        WriteFile(root.Path, "apps/web/src/routes/loans/+page.svelte", "<h1>Loans</h1>\n");
        WriteFile(root.Path, specRelative, specContent);
        return root;
    }

    /// <summary>A use case slice holding only types and its mark reports nothing when its routes import the api hooks directly.</summary>
    /// <proves>litespec/packs/svelte/structure#keep-one-fixed-file-name-per-module-role</proves>
    [Fact(DisplayName = "types-only use case slice passes when routes import api hooks directly")]
    public void TypesOnlySlicePassesWithDirectApiRoutes()
    {
        using var root = TestCli.Temp("frontend-closed-folders");
        var model = ClosedFolderModel(root.Path);
        WriteFile(root.Path, "apps/web/src/lib/modules/lending/loans/borrow-copy/types.ts", "export type BorrowCopyRow = { id: string };\n");
        WriteFile(root.Path, "apps/web/src/lib/modules/lending/loans/borrow-copy/litespec.ts", "export const litespec = { implements: \"use-case/library.borrow-copy\" } as const;\n");
        WriteFile(
            root.Path,
            "apps/web/src/routes/loans/+page.svelte",
            "import { borrowCopy } from \"@library/api\";\n<h1>Loans</h1>\n");

        var drift = RunClosedFolders(model);

        Assert.DoesNotContain(drift, finding => finding.Message.Contains("borrow-copy", StringComparison.Ordinal));
    }

    /// <summary>The same types-only use case slice reports drift when no route imports the api hooks directly.</summary>
    /// <proves>litespec/packs/svelte/structure#keep-one-fixed-file-name-per-module-role</proves>
    [Fact(DisplayName = "types-only use case slice reports drift without direct api route imports")]
    public void TypesOnlySliceReportsWithoutDirectApiRoutes()
    {
        using var root = TestCli.Temp("frontend-closed-folders");
        var model = ClosedFolderModel(root.Path);
        WriteFile(root.Path, "apps/web/src/lib/modules/lending/loans/borrow-copy/types.ts", "export type BorrowCopyRow = { id: string };\n");
        WriteFile(root.Path, "apps/web/src/lib/modules/lending/loans/borrow-copy/litespec.ts", "export const litespec = { implements: \"use-case/library.borrow-copy\" } as const;\n");
        WriteFile(
            root.Path,
            "apps/web/src/routes/loans/+page.svelte",
            "import { borrowCopy } from \"../../lib/modules/lending/index.ts\";\n<h1>Loans</h1>\n");

        var drift = RunClosedFolders(model);

        Assert.Contains(drift, finding => finding.Message.Contains("borrow-copy", StringComparison.Ordinal));
    }

    /// <summary>A use case slice holding a mutation facet file instead of a command file reports nothing.</summary>
    /// <proves>litespec/packs/svelte/structure#keep-one-fixed-file-name-per-module-role</proves>
    [Fact(DisplayName = "facet slice file satisfies the use case slice shape")]
    public void FacetSliceFileSatisfiesUseCaseShape()
    {
        using var root = TestCli.Temp("frontend-closed-folders");
        var model = ClosedFolderModel(root.Path);
        WriteFile(root.Path, "apps/web/src/lib/modules/lending/loans/borrow-copy/mutation.ts", "export function borrowCopyMutation() { return null; }\n");
        WriteFile(root.Path, "apps/web/src/lib/modules/lending/loans/borrow-copy/types.ts", "export type BorrowCopyRow = { id: string };\n");
        WriteFile(root.Path, "apps/web/src/lib/modules/lending/loans/borrow-copy/litespec.ts", "export const litespec = { implements: \"use-case/library.borrow-copy#mutation\" } as const;\n");

        var drift = RunClosedFolders(model);

        Assert.DoesNotContain(drift, finding => finding.Message.Contains("borrow-copy", StringComparison.Ordinal));
    }

    /// <summary>A dev gallery screen slice presents plain Svelte components beside its cells, while a product screen slice reports the same file.</summary>
    /// <proves>litespec/packs/svelte/structure#keep-one-fixed-file-name-per-module-role</proves>
    [Fact(DisplayName = "dev gallery screen presents plain svelte files and product screens report them")]
    public void DevGalleryScreenPresentsPlainSvelteFiles()
    {
        using var root = TestCli.Temp("frontend-closed-folders");
        var model = ClosedFolderModel(root.Path);
        WriteFile(root.Path, "apps/web/src/lib/screens/ui-gallery/button-cell.svelte", "<button>Run</button>\n");
        WriteFile(root.Path, "apps/web/src/lib/screens/ui-gallery/panel.svelte", "<section>Panel</section>\n");
        WriteFile(root.Path, "apps/web/src/lib/screens/loan-list/panel.svelte", "<section>Panel</section>\n");
        WriteFile(root.Path, "apps/web/src/routes/dev/ui-gallery/+page.svelte", "<h1>Gallery</h1>\n");

        var drift = RunClosedFolders(model);

        Assert.DoesNotContain(drift, finding => finding.Message.Contains("ui-gallery/panel.svelte", StringComparison.Ordinal));
        Assert.Contains(drift, finding => finding.Message.Contains("loan-list/panel.svelte", StringComparison.Ordinal));
    }

    /// <summary>Builds a project model holding the lending module record over a minimal consumer.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <returns>The project model.</returns>
    static ProjectModel ClosedFolderModel(string root)
    {
        var model = ModelWith(
            root,
            RecordOf("module", "module/lending", """{"type":"module","id":"module/lending","title":"Lending"}"""));
        return model;
    }

    /// <summary>Runs the closed-folder checks and keeps their placement drift findings.</summary>
    /// <param name="model">The project model holding the records.</param>
    /// <returns>The code-placement-drift findings.</returns>
    static List<Finding> RunClosedFolders(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);
        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }
}
