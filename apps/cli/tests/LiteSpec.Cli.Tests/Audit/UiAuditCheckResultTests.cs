using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests that <c>litespec verify --ui</c> writes the route-suite check result the check reads.</summary>
[Collection("AuditBrowser")]
public sealed class UiAuditCheckResultTests
{
    /// <summary>An audit with no findings writes a passing route-suite check result and exits zero.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an audit with no findings writes a passing route-suite check result and exits zero")]
    public void AuditWithNoFindingsWritesPassingResult()
    {
        using var consumer = TestCli.Temp("audit-result");
        Assert.Equal(0, TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path).Status);
        var routes = WriteRoutes(consumer.Path);
        AuditBrowser.Runner = (_, _, _, _) => Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run([], ["expenses--light--390.png"]));

        try
        {
            var result = TestCli.RunInProcess(
                "verify", "--ui", "--base-url", "http://localhost:4173", "--routes", routes,
                "--root", consumer.Path, "--out", Path.Combine(consumer.Path, "ui-audit"));

            Assert.Equal(0, result.Status);
            var json = ReadResult(consumer.Path);
            Assert.Equal("route-suite", json["check"]!.GetValue<string>());
            Assert.True(json["passed"]!.GetValue<bool>());
            Assert.True(json["value"]!.GetValue<string>().Length > 0);
            var recorded = Assert.Single(json["routes"]!.AsArray())!.AsObject();
            Assert.Equal("/expenses", recorded["path"]!.GetValue<string>());
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>An audit with --states forwards the states and writes state-scoped audit output.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an audit with --states forwards the states and writes state-scoped audit output")]
    public void AuditWithStatesForwardsStatesAndWritesReport()
    {
        using var consumer = TestCli.Temp("audit-states");
        Assert.Equal(0, TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path).Status);
        TestRecords.Write(
            consumer.Path,
            ".litespec/behavior/entry-points/library-app/entry-point.yaml",
            """{"type":"entry-point","id":"entry-point/library-app","title":"Library App","summary":"Readers browse loans.","kind":"browser","authentication":["session"],"audience":["actor/reader"],"languages":["nl","en"]}""");
        TestRecords.Write(
            consumer.Path,
            ".litespec/behavior/entry-points/library-app/screens/library-app.loan-list/library-app.loan-list.yaml",
            """{"type":"screen","id":"screen/library-app.loan-list","title":"Loan List","summary":"Lists active loans.","route":"/loans","job":"Find an active loan.","offers":[],"leadsTo":[]}""");

        AuditOptions? captured = null;
        AuditBrowser.Runner = (options, _, _, _) =>
        {
            captured = options;
            return Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run(
                [new AuditRawFinding("default-locale-mismatch", "html", "Document element has no lang attribute; expected 'nl'.", "/loans", "light", 1440, "anonymous")],
                ["loans--anonymous--light--1440.png"]));
        };

        try
        {
            var outDir = Path.Combine(consumer.Path, "ui-audit");
            var result = TestCli.RunInProcess(
                "verify", "--ui", "--base-url", "http://localhost:4173",
                "--states", "anonymous,authenticated",
                "--widths", "1440", "--schemes", "light",
                "--root", consumer.Path, "--out", outDir);

            Assert.Equal(1, result.Status);
            Assert.NotNull(captured);
            Assert.Equal(["anonymous", "authenticated"], captured!.States);
            Assert.Equal("nl", captured.DefaultLanguage);

            var report = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(outDir, "audit.json")))!;
            Assert.Equal(["anonymous", "authenticated"], report["states"]!.AsArray().Select(node => node!.GetValue<string>()));
            var finding = Assert.Single(report["findings"]!.AsArray())!.AsObject();
            Assert.Equal("anonymous", finding["state"]!.GetValue<string>());
            Assert.Equal("default-locale-mismatch", finding["code"]!.GetValue<string>());

            var checkResult = ReadResult(consumer.Path);
            var routeEntry = Assert.Single(checkResult["routes"]!.AsArray())!.AsObject();
            Assert.Equal("/loans", routeEntry["path"]!.GetValue<string>());
            Assert.Equal("screen/library-app.loan-list", routeEntry["screen"]!.GetValue<string>());
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>An audit with findings writes a failing route-suite check result and exits one.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an audit with findings writes a failing route-suite check result and exits one")]
    public void AuditWithFindingsWritesFailingResult()
    {
        using var consumer = TestCli.Temp("audit-result");
        Assert.Equal(0, TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path).Status);
        var routes = WriteRoutes(consumer.Path);
        AuditBrowser.Runner = (_, _, _, _) => Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run(
            [new AuditRawFinding("raw-text-leak", "main", "The page shows raw text 'undefined'.", "/expenses", "light", 390)],
            ["expenses--light--390.png"]));

        try
        {
            var result = TestCli.RunInProcess(
                "verify", "--ui", "--base-url", "http://localhost:4173", "--routes", routes,
                "--root", consumer.Path, "--out", Path.Combine(consumer.Path, "ui-audit"));

            Assert.Equal(1, result.Status);
            var json = ReadResult(consumer.Path);
            Assert.Equal("route-suite", json["check"]!.GetValue<string>());
            Assert.False(json["passed"]!.GetValue<bool>());
            Assert.True(json["value"]!.GetValue<string>().Length > 0);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>An audit with findings and fail-on none still writes a failing route-suite check result and exits zero.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an audit with findings and fail-on none still writes a failing route-suite check result and exits zero")]
    public void AuditWithFindingsAndFailOnNoneWritesFailingResult()
    {
        using var consumer = TestCli.Temp("audit-result");
        Assert.Equal(0, TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path).Status);
        var routes = WriteRoutes(consumer.Path);
        AuditBrowser.Runner = (_, _, _, _) => Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run(
            [new AuditRawFinding("raw-text-leak", "main", "The page shows raw text 'undefined'.", "/expenses", "light", 390)],
            ["expenses--light--390.png"]));

        try
        {
            var result = TestCli.RunInProcess(
                "verify", "--ui", "--base-url", "http://localhost:4173", "--routes", routes,
                "--fail-on", "none", "--root", consumer.Path, "--out", Path.Combine(consumer.Path, "ui-audit"));

            Assert.Equal(0, result.Status);
            var json = ReadResult(consumer.Path);
            Assert.Equal("route-suite", json["check"]!.GetValue<string>());
            Assert.False(json["passed"]!.GetValue<bool>());
            Assert.True(json["value"]!.GetValue<string>().Length > 0);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>Route path comparison normalizes trailing slashes and detects redirects to another pathname.</summary>
    /// <param name="routePath">The requested route path.</param>
    /// <param name="landedPathname">The landed window pathname.</param>
    /// <param name="expected">Whether the landed pathname matches the requested route.</param>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Theory(DisplayName = "route redirect comparison normalizes trailing slashes and detects redirects")]
    [InlineData("/assets", "/assets", true)]
    [InlineData("/assets/", "/assets", true)]
    [InlineData("/assets", "/assets/", true)]
    [InlineData("/", "/", true)]
    [InlineData("/assets", "/sign-in", false)]
    [InlineData("/assets", "/", false)]
    [InlineData("/assets", null, false)]
    public void MatchesRequestedRouteHandlesTrailingSlashesAndRedirects(string routePath, string? landedPathname, bool expected)
    {
        Assert.Equal(expected, AuditBrowser.MatchesRequestedRoute(routePath, landedPathname));
    }

    /// <summary>Domain state checking skips anonymous passes when a non-anonymous session state also runs, while still checking anonymous-only and authenticated passes.</summary>
    /// <param name="states">The configured session states, comma-separated, or null.</param>
    /// <param name="isAnonymous">Whether the current pass is anonymous.</param>
    /// <param name="width">The current viewport width.</param>
    /// <param name="scheme">The current color scheme.</param>
    /// <param name="hasDeclaredStates">Whether the route declares domain states.</param>
    /// <param name="expected">Whether domain state checking should run.</param>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Theory(DisplayName = "domain state check skips anonymous pass only when a non-anonymous state also runs")]
    [InlineData("anonymous,authenticated", true, 390, "light", true, false)]
    [InlineData("anonymous,authenticated", false, 390, "light", true, true)]
    [InlineData("anonymous", true, 390, "light", true, true)]
    [InlineData(null, true, 390, "light", true, true)]
    [InlineData("anonymous,authenticated", false, 1440, "light", true, false)]
    [InlineData("anonymous,authenticated", false, 390, "dark", true, false)]
    [InlineData("anonymous,authenticated", false, 390, "light", false, false)]
    public void ShouldCheckStatesSkipsAnonymousWhenAuthenticatedRuns(
        string? states,
        bool isAnonymous,
        int width,
        string scheme,
        bool hasDeclaredStates,
        bool expected)
    {
        var route = new AuditRoute("/loans", "screen/library-app.loan-list", StateNames: hasDeclaredStates ? ["empty", "error"] : null);
        var options = new AuditOptions(
            "http://localhost:4173",
            null,
            [390, 1440],
            ["light", "dark"],
            null,
            "ui-audit",
            "blocking",
            null,
            null,
            states?.Split(','));

        Assert.Equal(expected, AuditBrowser.ShouldCheckStates(route, options, width, scheme, isAnonymous));
    }

    /// <summary>Writes a routes file with one route.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The routes file path.</returns>
    static string WriteRoutes(string root)
    {
        var routes = Path.Combine(root, "routes.yaml");
        File.WriteAllText(routes, "- path: /expenses\n  name: Expense list\n");
        return routes;
    }

    /// <summary>Reads the route-suite check result the audit wrote.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>The parsed check result.</returns>
    static JsonObject ReadResult(string root)
    {
        var file = Path.Combine(ConsumerConfig.Load(root).CheckResultsDir, "route-suite.json");
        return (JsonObject)JsonNode.Parse(File.ReadAllText(file))!;
    }
}
