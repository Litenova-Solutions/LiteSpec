using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for audit route collection: the screen records and the routes file.</summary>
public sealed class AuditRoutesTests
{

    /// <summary>Collection reads the static screen routes and skips the route with a parameter.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "collection reads the static screen routes and skips the route with a parameter")]
    public void CollectsStaticScreenRoutes()
    {
        using var prepared = ModelFixture.Prepare("large");
        var config = ConsumerConfig.Load(prepared.Path);
        var records = RecordReader.Read(config).Records;

        var routes = AuditRoutes.Collect(records);

        // The static screens of the large fixture records, with the command use cases each one offers. The
        // parameterized loan route stays out because it holds a parameter.
        Assert.Equal(
            [
                "/ screen/library-app.start ",
                "/holds/new screen/library-app.place-hold use-case/lending.place-hold",
                "/loans screen/library-app.loans use-case/lending.register-copy,use-case/lending.borrow-copy,use-case/lending.extend-loan,use-case/lending.return-copy,use-case/lending.place-hold,use-case/lending.cancel-hold,use-case/lending.retire-copy",
                "/shelf-check screen/library-app.shelf-check use-case/lending.register-copy,use-case/lending.retire-copy",
                "/sign-in screen/library-app.sign-in ",
            ],
            routes.Select(route => $"{route.Path} {route.Subject} {string.Join(",", route.OfferedIds)}").ToArray());
    }

    /// <summary>Offered query use cases are excluded from route offers while command use cases remain.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "offered query use cases are excluded from route offers while command use cases remain")]
    public void ExcludesQueryUseCasesFromOfferedIds()
    {
        var records = new[]
        {
            Screen("screen/app.expenses", """{"route":"/expenses","offers":["use-case/spending.list-expenses","use-case/spending.submit-expense"]}"""),
            TestModel.Record("use-case", "use-case/spending.list-expenses", "list-expenses.yaml", """{"kind":"query"}"""),
            TestModel.Record("use-case", "use-case/spending.submit-expense", "submit-expense.yaml", """{"kind":"command"}"""),
        };

        var routes = AuditRoutes.Collect(records);

        var route = Assert.Single(routes);
        Assert.Equal(["use-case/spending.submit-expense"], route.OfferedIds);
    }

    /// <summary>A route holding a parameter marker is skipped.</summary>
    /// <param name="path">The route path.</param>
    /// <param name="parameters">Whether the path holds a parameter.</param>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Theory(DisplayName = "a route holding a parameter marker is skipped")]
    [InlineData("/expenses/{expenseId}", true)]
    [InlineData("/expenses/:expenseId", true)]
    [InlineData("/expenses/[expenseId]", true)]
    [InlineData("/expenses/*", true)]
    [InlineData("/expenses", false)]
    [InlineData("/expenses/new", false)]
    public void DetectsRoutesWithParameters(string path, bool parameters)
    {
        Assert.Equal(parameters, AuditRoutes.HasParameters(path));
    }

    /// <summary>A YAML routes file reads in file order, naming each route by its name or its path.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a YAML routes file reads in file order, naming each route by its name or its path")]
    public void ReadsYamlRoutesFile()
    {
        using var folder = TestCli.Temp("audit-routes");
        var file = Path.Combine(folder.Path, "routes.yaml");
        File.WriteAllText(file, "- path: /expenses\n  name: Expense list\n- path: /expenses/new\n");

        var (routes, error) = AuditRoutes.ReadFile(file);

        Assert.Null(error);
        Assert.Equal(
            [
                new AuditRoute("/expenses", "Expense list"),
                new AuditRoute("/expenses/new", "/expenses/new"),
            ],
            routes);
    }

    /// <summary>A JSON routes file reads like a YAML one.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a JSON routes file reads like a YAML one")]
    public void ReadsJsonRoutesFile()
    {
        using var folder = TestCli.Temp("audit-routes");
        var file = Path.Combine(folder.Path, "routes.json");
        File.WriteAllText(file, "[{\"path\": \"/expenses\", \"name\": \"Expense list\"}]");

        var (routes, error) = AuditRoutes.ReadFile(file);

        Assert.Null(error);
        Assert.Equal([new AuditRoute("/expenses", "Expense list")], routes);
    }

    /// <summary>A routes file that does not parse reports why.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a routes file that does not parse reports why")]
    public void ReportsUnparseableRoutesFile()
    {
        using var folder = TestCli.Temp("audit-routes");
        var file = Path.Combine(folder.Path, "routes.json");
        File.WriteAllText(file, "{oops");

        var (routes, error) = AuditRoutes.ReadFile(file);

        Assert.Null(routes);
        Assert.StartsWith($"Routes file '{file}' is not valid YAML or JSON", error);
    }

    /// <summary>A routes file holding no list reports why.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a routes file holding no list reports why")]
    public void ReportsRoutesFileWithoutList()
    {
        using var folder = TestCli.Temp("audit-routes");
        var file = Path.Combine(folder.Path, "routes.yaml");
        File.WriteAllText(file, "path: /expenses\n");

        var (routes, error) = AuditRoutes.ReadFile(file);

        Assert.Null(routes);
        Assert.Equal($"Routes file '{file}' holds no list of routes: write a list of entries with a path.", error);
    }

    /// <summary>A routes entry without a path reports its position.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a routes entry without a path reports its position")]
    public void ReportsRoutesEntryWithoutPath()
    {
        using var folder = TestCli.Temp("audit-routes");
        var file = Path.Combine(folder.Path, "routes.yaml");
        File.WriteAllText(file, "- path: /expenses\n- name: New expense\n");

        var (routes, error) = AuditRoutes.ReadFile(file);

        Assert.Null(routes);
        Assert.Equal($"Routes file '{file}' entry 2 needs a path.", error);
    }

    /// <summary>Parameterized detail and edit routes resolve from cast entries: braces, brackets and a colon name all fill.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "parameterized detail and edit routes resolve from cast entries")]
    public void ResolvesParameterizedRoutesFromCastEntries()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}","offers":["use-case/spending.read-expense"]}"""),
            Screen("screen/app.expense-edit", """{"route":"/expenses/{expenseId}/edit","offers":["use-case/spending.submit-expense"]}"""),
            Screen("screen/app.fare", """{"route":"/fares/{trainFareId}"}"""),
            Screen("screen/app.person-detail", """{"route":"/people/[personId]"}"""),
            Screen("screen/app.party-detail", """{"route":"/parties/:partyId"}"""),
            CastEntry("figure", "figure/expense-1"),
            CastEntry("figure", "figure/train-fare"),
            CastEntry("person", "person/ava"),
            CastEntry("party", "party/harbor-and-pine"),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(warnings);
        Assert.Equal(
            [
                "/expenses/expense-1 screen/app.expense-record use-case/spending.read-expense",
                "/expenses/expense-1/edit screen/app.expense-edit use-case/spending.submit-expense",
                "/fares/train-fare screen/app.fare ",
                "/parties/harbor-and-pine screen/app.party-detail ",
                "/people/ava screen/app.person-detail ",
            ],
            routes.Select(route => $"{route.Path} {route.Subject} {string.Join(",", route.OfferedIds)}").ToArray());
    }

    /// <summary>An aggregate named by the parameter stem resolves from the first cast entry of that aggregate.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an aggregate named by the parameter stem resolves from the first cast entry of that aggregate")]
    public void ResolvesParameterizedRouteThroughMatchingAggregate()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}"}"""),
            TestModel.Record("aggregate", "aggregate/spending.expense", "aggregate.yaml", "{}"),
            CastEntry("figure", "figure/expense-1"),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(warnings);
        Assert.Equal(["/expenses/expense-1"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>An explicit routeParameters value wins over the cast entry, on the screen record and on the cast page.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an explicit routeParameters value wins over the cast entry")]
    public void ResolvesParameterizedRoutesFromExplicitRouteParams()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}","routeParameters":{"expenseId":"explicit-9"}}"""),
            Screen("screen/app.receipt", """{"route":"/receipts/{receiptId}"}"""),
            TestModel.Record("cast", "cast/app", "cast.yaml", """{"routeParameters":{"receiptId":"receipt-7"}}"""),
            CastEntry("figure", "figure/expense-1"),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(warnings);
        Assert.Equal(
            ["/expenses/explicit-9", "/receipts/receipt-7"],
            routes.Select(route => route.Path).ToArray());
    }

    /// <summary>Route parameter values declared as name and value entries resolve like the object form.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "route parameter values declared as name and value entries resolve")]
    public void ResolvesParameterizedRouteFromRouteParamsArray()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}","routeParameters":[{"name":"expenseId","value":"array-3"}]}"""),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(warnings);
        Assert.Equal(["/expenses/array-3"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>An empty routeParameters value does not resolve; the cast entry fills the parameter instead.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an empty routeParameters value falls back to the cast entry")]
    public void EmptyRouteParamsValueFallsBackToCastEntry()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}","routeParameters":{"expenseId":""}}"""),
            CastEntry("figure", "figure/expense-1"),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(warnings);
        Assert.Equal(["/expenses/expense-1"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>A parameterized route no cast entry resolves is left out and reports a warning naming the parameter.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a parameterized route no cast entry resolves reports a warning naming the parameter")]
    public void ReportsWarningForUnresolvedParameterizedRoute()
    {
        var records = new[]
        {
            Screen("screen/claimwick-app.expense-record", """{"route":"/expenses/{expenseId}"}"""),
            CastEntry("person", "person/ava"),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(routes);
        Assert.Equal(
            ["Warning: screen 'screen/claimwick-app.expense-record' route '/expenses/{expenseId}' was not audited: cast.yaml holds no entry for parameter 'expenseId' and no routeParameters value names it. Pass --routes with a concrete path to audit this route."],
            warnings);
    }

    /// <summary>A route with two parameters where one resolves is still left out, and the warning names only the unresolved one.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a route with one unresolved parameter is left out and the warning names only that parameter")]
    public void ReportsWarningNamingOnlyTheUnresolvedParameter()
    {
        var records = new[]
        {
            Screen("screen/app.report-expense", """{"route":"/reports/{reportId}/expenses/{expenseId}"}"""),
            CastEntry("figure", "figure/expense-1"),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(routes);
        Assert.Equal(
            ["Warning: screen 'screen/app.report-expense' route '/reports/{reportId}/expenses/{expenseId}' was not audited: cast.yaml holds no entry for parameter 'reportId' and no routeParameters value names it. Pass --routes with a concrete path to audit this route."],
            warnings);
    }

    /// <summary>A catch-all route has no parameter name to resolve and reports a warning for the star.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a catch-all route reports a warning for the star")]
    public void ReportsWarningForCatchAllRoute()
    {
        var records = new[]
        {
            Screen("screen/app.files", """{"route":"/files/*"}"""),
            CastEntry("figure", "figure/expense-1"),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(routes);
        Assert.Equal(
            ["Warning: screen 'screen/app.files' route '/files/*' was not audited: cast.yaml holds no entry for parameter '*' and no routeParameters value names it. Pass --routes with a concrete path to audit this route."],
            warnings);
    }

    /// <summary>Commands scoped to screen modes are omitted from unconditional route offers, while unmodeled commands remain.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "mode-scoped offers are excluded from unconditional route offers while shared commands remain")]
    public void ExcludesModeScopedOffersFromUnconditionalOffers()
    {
        var records = new[]
        {
            Screen(
                "screen/claimwick-app.expense",
                """{"route":"/expenses","offers":["use-case/spending.read-expense","use-case/spending.download-receipt","use-case/spending.submit-expense","use-case/spending.approve-expense"],"modes":[{"name":"draft","label":"Draft","offers":["use-case/spending.submit-expense"]},{"name":"submitted","label":"Submitted","offers":["use-case/spending.approve-expense"]}]}"""),
            TestModel.Record("use-case", "use-case/spending.read-expense", "read.yaml", """{"kind":"query"}"""),
            TestModel.Record("use-case", "use-case/spending.download-receipt", "download.yaml", """{"kind":"command"}"""),
            TestModel.Record("use-case", "use-case/spending.submit-expense", "submit.yaml", """{"kind":"command"}"""),
            TestModel.Record("use-case", "use-case/spending.approve-expense", "approve.yaml", """{"kind":"command"}"""),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records);

        Assert.Empty(warnings);
        var route = Assert.Single(routes);
        Assert.Equal(["use-case/spending.download-receipt"], route.OfferedIds.ToArray());
    }

    /// <summary>Builds one screen record from its JSON fields.</summary>
    /// <param name="id">The screen id.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The screen record the file reader yields.</returns>
    static Record Screen(string id, string json) =>
        TestModel.Record("screen", id, "screen.yaml", json);

    /// <summary>Builds one cast entry record.</summary>
    /// <param name="type">The cast entry type.</param>
    /// <param name="id">The cast entry id.</param>
    /// <returns>The cast entry record the file reader yields.</returns>
    static Record CastEntry(string type, string id) =>
        TestModel.Record(type, id, "cast.yaml", "{}");

}
