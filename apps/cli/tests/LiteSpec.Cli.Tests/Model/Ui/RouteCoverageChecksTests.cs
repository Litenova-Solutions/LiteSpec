using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Ui;

/// <summary>Tests for <see cref="RouteCoverageChecks"/> parsing <c>route-suite.json</c> against non-waived screen records.</summary>
public sealed class RouteCoverageChecksTests
{
    /// <summary>A route-suite.json covering all non-waived screens (including parameter matches) passes cleanly.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "route-suite.json covering every non-waived screen passes cleanly")]
    public void RouteSuiteCoveringAllScreensPasses()
    {
        using var root = CreateConsumerWithScreens();
        WriteFile(root.Path, ".litespec/proof/checks/route-suite.json", """
            {
              "check": "route-suite",
              "passed": true,
              "value": "No findings across 2 routes.",
              "routes": [
                { "path": "/loans", "subject": "screen/library-app.loan-list" },
                { "path": "/loans/loan-101", "subject": "/loans/loan-101" }
              ]
            }
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "ui-route-suite-missing");
    }

    /// <summary>Missing route-suite.json when non-waived screens exist reports ui-route-suite-missing for each screen.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "missing route-suite.json reports each uncovered screen")]
    public void MissingRouteSuiteJsonReportsUncoveredScreens()
    {
        using var root = CreateConsumerWithScreens();

        var report = UiValidator.Validate(root.Path);

        var missing = report.Problems.Where(problem => problem.Code == "ui-route-suite-missing").ToList();
        Assert.Equal(2, missing.Count);
        Assert.Contains(missing, problem => problem.Subject == "screen/library-app.loan-list");
        Assert.Contains(missing, problem => problem.Subject == "screen/library-app.loan-detail");
    }

    /// <summary>Partial route-suite.json reports only the uncovered non-waived screen.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "partial route-suite.json reports only uncovered screens")]
    public void PartialRouteSuiteJsonReportsUncoveredScreen()
    {
        using var root = CreateConsumerWithScreens();
        WriteFile(root.Path, ".litespec/proof/checks/route-suite.json", """
            {
              "check": "route-suite",
              "passed": true,
              "value": "No findings across 1 route.",
              "routes": [
                { "path": "/loans", "subject": "screen/library-app.loan-list" }
              ]
            }
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-route-suite-missing");
        Assert.Equal("screen/library-app.loan-detail", finding.Subject);
    }

    /// <summary>A live waiver covering a screen exempts it from route-suite.json coverage.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "live waiver excludes a screen from route-suite.json coverage")]
    public void WaivedScreenIsExcludedFromCoverageRequirement()
    {
        using var root = CreateConsumerWithScreens();
        WriteFile(root.Path, ".litespec/proof/checks/route-suite.json", """
            {
              "check": "route-suite",
              "passed": true,
              "value": "No findings across 1 route.",
              "routes": [
                { "path": "/loans", "subject": "screen/library-app.loan-list" }
              ]
            }
            """);
        TestRecords.Write(
            root.Path,
            ".litespec/governance/waivers/loan-detail-pending/loan-detail-pending.yaml",
            """{"type":"waiver","id":"waiver/loan-detail-pending","title":"Loan Detail Pending","kind":"gap","waives":["ui-route-suite-missing"],"appliesTo":["screen/library-app.loan-detail"],"reason":"The detail page is not seeded yet.","consequences":"Detail route stays unmeasured until seeded.","closedBy":["screen/library-app.loan-detail"],"expiresOn":"2099-01-01","exitWhen":"Loan detail route is seeded and audited."}""");

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "ui-route-suite-missing");
    }

    /// <summary>A route-suite.json recording passed: false reports ui-route-suite-missing.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "failing route-suite.json reports ui-route-suite-missing")]
    public void FailingRouteSuiteJsonReportsFinding()
    {
        using var root = CreateConsumerWithScreens();
        WriteFile(root.Path, ".litespec/proof/checks/route-suite.json", """
            {
              "check": "route-suite",
              "passed": false,
              "value": "1 finding across 2 routes.",
              "routes": [
                { "path": "/loans", "subject": "screen/library-app.loan-list" },
                { "path": "/loans/loan-101", "subject": "screen/library-app.loan-detail" }
              ]
            }
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-route-suite-missing");
        Assert.Contains("failing run", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A route-suite.json whose runs[] entries passed covers every screen, by screen id and by route.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "route-suite.json runs entries cover every non-waived screen")]
    public void RunsCoveringAllScreensPass()
    {
        using var root = CreateConsumerWithScreens();
        WriteFile(root.Path, ".litespec/proof/checks/route-suite.json", """
            {
              "passed": true,
              "runs": [
                { "screen": "screen/library-app.loan-list", "route": "/loans", "passed": true },
                { "route": "/loans/loan-101", "passed": true }
              ]
            }
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "ui-route-suite-missing");
    }

    /// <summary>A failed runs[] entry covers nothing, so its screen stays uncovered.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a failed route-suite run does not cover its screen")]
    public void FailedRunDoesNotCover()
    {
        using var root = CreateConsumerWithScreens();
        WriteFile(root.Path, ".litespec/proof/checks/route-suite.json", """
            {
              "passed": true,
              "runs": [
                { "screen": "screen/library-app.loan-list", "route": "/loans", "passed": true },
                { "screen": "screen/library-app.loan-detail", "route": "/loans/loan-101", "passed": false }
              ]
            }
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-route-suite-missing");
        Assert.Equal("screen/library-app.loan-detail", finding.Subject);
    }

    /// <summary>Creates a temporary consumer with a Svelte frontend and two screen records.</summary>
    /// <returns>The temporary consumer folder.</returns>
    static TempFolder CreateConsumerWithScreens()
    {
        var root = TestCli.Temp("ui-route-coverage");
        WriteFile(root.Path, ".litespec/project.yaml", """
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
              routeSuite: apps/web/tests/routes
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
        WriteFile(root.Path, "apps/web/src/routes/loans/+page.svelte", "<h1>Loans</h1>\n");
        WriteFile(root.Path, "apps/web/tests/routes/every-route.spec.ts", "import { test } from \"@playwright/test\";\ntest(\"loans\", async () => {});\n");
        return root;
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
}
