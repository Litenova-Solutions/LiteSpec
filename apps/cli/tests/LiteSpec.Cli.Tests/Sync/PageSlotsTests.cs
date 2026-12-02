using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> resolves the home and form slot values from the screen record and the built model.</summary>
public sealed class PageSlotsTests
{
    /// <summary>The Claimwick expense home resolves its metric, its work list with its row target, and its onboarding step naming a screen with no route.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExpenseHomeResolvesMetricsWorkListsAndOnboarding()
    {
        using var temp = TestCli.Temp("page-slots");
        var model = PageModel(temp.Path);

        var slots = HomeSlots.From(model.ById["screen/claimwick-app.home"], model);

        Assert.Equal("screen/claimwick-app.home", slots.Id);
        Assert.Equal("home", slots.ScreenName);
        Assert.Equal("/", slots.Route);
        Assert.Equal("en", slots.Locale);
        Assert.Null(slots.SummaryChart);

        var metric = Assert.Single(slots.Metrics);
        Assert.Equal("spending", metric.QueryModule);
        Assert.Equal("expenseTotalsQueryOptions", metric.QueryOptions);
        Assert.Equal("submitted", metric.Field);
        Assert.Null(metric.Label);

        var list = Assert.Single(slots.WorkLists);
        Assert.Equal("waiting-approval", list.Key);
        Assert.Equal("spending", list.QueryModule);
        Assert.Equal("listExpensesQueryOptions", list.QueryOptions);
        Assert.Equal("ListExpensesRow", list.RowType);
        Assert.Equal("toListExpensesRows", list.Mapper);
        Assert.Equal("Expenses", list.Items);
        var column = Assert.Single(list.Columns);
        Assert.Equal("state", column.Field);
        Assert.Equal("stateBadge", column.As);
        Assert.Equal("`/expenses/${row.expenseId}`", list.RowHref);
        Assert.Equal("expenseId", list.RowKey);

        var step = Assert.Single(slots.OnboardingSteps);
        Assert.Equal("expense-setup", step.Key);
        Assert.Equal("/expenses/setup", step.Href);
    }

    /// <summary>An onboarding step naming a screen with no route fails loudly naming the screen, the region and the target.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OnboardingStepWithoutRoutedScreenFailsLoud()
    {
        using var temp = TestCli.Temp("page-slots");
        var model = PageModel(temp.Path);
        model.Records.Add(PageScreen(
            "screen/claimwick-app.broken-home",
            "/broken",
            "HomePage",
            """{"workLists":[{"title":"Waiting approval","query":"use-case/spending.list-expenses","columns":[{"field":"state","as":"stateBadge"}],"rowOpens":"screen/claimwick-app.expense-record"}],"onboarding":{"message":"File a first expense to fill this home.","steps":["screen/claimwick-app.unrouted-setup"]}}""",
            temp.Path));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.unrouted-setup",
            null,
            "FormPage",
            """{"command":"use-case/spending.submit-expense"}""",
            temp.Path));

        var screen = model.ById["screen/claimwick-app.broken-home"];

        var failure = Assert.Throws<InvalidOperationException>(() => HomeSlots.From(screen, model));

        Assert.Contains("screen/claimwick-app.broken-home", failure.Message, StringComparison.Ordinal);
        Assert.Contains("onboarding.steps", failure.Message, StringComparison.Ordinal);
        Assert.Contains("screen/claimwick-app.unrouted-setup", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A work list naming no routed row target fails loudly naming the screen, the region and the target.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WorkListWithoutRoutedRowTargetFailsLoud()
    {
        using var temp = TestCli.Temp("page-slots");
        var model = PageModel(temp.Path);
        model.Records.Add(PageScreen(
            "screen/claimwick-app.broken-work-home",
            "/broken-work",
            "HomePage",
            """{"workLists":[{"title":"Waiting approval","query":"use-case/spending.list-expenses","columns":[{"field":"state","as":"stateBadge"}],"rowOpens":"screen/claimwick-app.unrouted-setup"}]}""",
            temp.Path));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.unrouted-setup",
            null,
            "FormPage",
            """{"command":"use-case/spending.submit-expense"}""",
            temp.Path));

        var screen = model.ById["screen/claimwick-app.broken-work-home"];

        var failure = Assert.Throws<InvalidOperationException>(() => HomeSlots.From(screen, model));

        Assert.Contains("screen/claimwick-app.broken-work-home", failure.Message, StringComparison.Ordinal);
        Assert.Contains("workLists.rowOpens", failure.Message, StringComparison.Ordinal);
        Assert.Contains("screen/claimwick-app.unrouted-setup", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A home screen with a summary chart resolves the category beside its series, and an onboarding step naming a routed screen reads its route.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SpendingHomeChartResolvesCategoryBesideItsSeries()
    {
        using var temp = TestCli.Temp("page-slots");
        var model = PageModel(temp.Path);

        var slots = HomeSlots.From(model.ById["screen/claimwick-app.spending-home"], model);

        Assert.NotNull(slots.SummaryChart);
        var chart = slots.SummaryChart!;
        Assert.Equal("spending", chart.QueryModule);
        Assert.Equal("monthlySpendingQueryOptions", chart.QueryOptions);
        Assert.Equal("Months", chart.Items);
        Assert.Equal("month", chart.Category);
        Assert.Equal(new[] { "travel", "meals" }, chart.Series.Select(entry => entry.Field).ToArray());
        Assert.Equal("Meals", chart.Series[1].Label);

        var step = Assert.Single(slots.OnboardingSteps);
        Assert.Equal("expense-list", step.Key);
        Assert.Equal("/expenses", step.Href);
    }

    /// <summary>The Claimwick new expense form resolves its submit command, its sections, its caller inputs with the minted identifier, and its cancel target.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NewExpenseFormResolvesCommandInputsAndCancelTarget()
    {
        using var temp = TestCli.Temp("page-slots");
        var model = PageModel(temp.Path);

        var slots = FormSlots.From(model.ById["screen/claimwick-app.new-expense"], model);

        Assert.Equal("screen/claimwick-app.new-expense", slots.Id);
        Assert.Equal("new-expense", slots.ScreenName);
        Assert.Equal("/expenses/new", slots.Route);
        Assert.Equal("en", slots.Locale);
        Assert.Equal("spending", slots.CommandModule);
        Assert.Equal("submitExpenseCommand", slots.CommandMethod);
        Assert.Equal("", slots.QueryModule);
        Assert.Null(slots.Lines);
        Assert.Empty(slots.Variants);

        var section = Assert.Single(slots.Sections);
        Assert.Equal("Expense", section.Title);
        Assert.Equal(new[] { "amount", "currency", "receipt" }, section.Fields.ToArray());

        Assert.Equal(
            new[] { "expenseId", "amount", "currency", "receipt" },
            slots.CommandInputs.Select(input => input.Name).ToArray());
        Assert.True(slots.CommandInputs[0].Mint);
        Assert.All(slots.CommandInputs.Skip(1), input => Assert.False(input.Mint));

        Assert.Equal("/expenses", slots.CancelHref);
    }

    /// <summary>A form screen whose command names no use case in the model resolves no command inputs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FormWithUnknownCommandResolvesNoCommandInputs()
    {
        using var temp = TestCli.Temp("page-slots");
        var model = PageModel(temp.Path);

        var slots = FormSlots.From(model.ById["screen/claimwick-app.refund-expense"], model);

        Assert.Equal("spending", slots.CommandModule);
        Assert.Equal("noSuchCommandCommand", slots.CommandMethod);
        Assert.Empty(slots.CommandInputs);
    }

    /// <summary>A list filter naming a field the query takes no caller input for fails loudly instead of writing a route with a value the query never receives.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ListFilterOnUnknownFieldFailsLoud()
    {
        using var temp = TestCli.Temp("page-slots");
        var model = PageModel(temp.Path);
        model.Records.Add(PageScreen(
            "screen/claimwick-app.filtered-loans",
            "/loans",
            "ListPage",
            """{"query":"use-case/spending.list-expenses","columns":[{"field":"state"}],"filters":["state"]}""",
            temp.Path));

        var screen = model.ById["screen/claimwick-app.filtered-loans"];

        var failure = Assert.Throws<InvalidOperationException>(() => ListSlots.From(screen, model));
        Assert.Contains("screen/claimwick-app.filtered-loans", failure.Message, StringComparison.Ordinal);
        Assert.Contains("state", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>An edit form loads through its detail query, omits the optional receipt no field supplies, and reads its lines and variant.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EditExpenseFormLoadsThroughItsDetailQuery()
    {
        using var temp = TestCli.Temp("page-slots");
        var model = PageModel(temp.Path);

        var slots = FormSlots.From(model.ById["screen/claimwick-app.edit-expense"], model);

        Assert.Equal("spending", slots.QueryModule);
        Assert.Equal("readExpenseQueryOptions", slots.QueryOptions);

        Assert.Equal(
            new[] { "expenseId", "amount", "currency" },
            slots.CommandInputs.Select(input => input.Name).ToArray());
        Assert.All(slots.CommandInputs, input => Assert.False(input.Mint));

        Assert.NotNull(slots.Lines);
        var lines = slots.Lines!;
        Assert.Equal("receiptLines", lines.Field);
        Assert.Equal(new[] { "description", "spentOn" }, lines.Columns.Select(column => column.Field).ToArray());
        Assert.Equal("date", lines.Columns[1].As);

        var variant = Assert.Single(slots.Variants);
        Assert.Equal("submitMileage", variant.Value);
        Assert.Equal("Mileage claim", variant.Label);
        Assert.Equal("spending", variant.CommandModule);
        Assert.Equal("submitMileageCommand", variant.CommandMethod);
        Assert.Equal(new[] { "Trip" }, variant.Sections.Select(section => section.Title).ToArray());
        Assert.Equal(
            new[] { "expenseId", "distance" },
            variant.CommandInputs.Select(input => input.Name).ToArray());
        Assert.All(variant.CommandInputs, input => Assert.False(input.Mint));

        Assert.Equal("/expenses", slots.CancelHref);
    }

    /// <summary>One project model holding the Claimwick entry point, the expense queries and commands, and the home and form screens.</summary>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The model with the page slot records.</returns>
    static ProjectModel PageModel(string root)
    {
        if (!File.Exists(Path.Combine(root, ".litespec/project.yaml")))
        {
            Directory.CreateDirectory(Path.Combine(root, ".litespec"));
            File.WriteAllText(
                Path.Combine(root, ".litespec/project.yaml"),
                """
                {
                  "owners": ["claimwick-team"],
                  "frontends": [
                      { "name": "web", "path": "apps/web", "platform": "svelte" }
                    ], "paths": {
                  }
                }
                """);
        }

        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec(
            "entry-point",
            "entry-point/claimwick-app",
            """{"kind":"browser","languages":["en"]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/spending.expense-totals",
            """{"kind":"query","via":["entry-point/claimwick-app"],"reads":["aggregate/spending.expense"],"outputs":[{"name":"submitted"},{"name":"approved"}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/spending.list-expenses",
            """{"kind":"query","via":["entry-point/claimwick-app"],"reads":["aggregate/spending.expense"],"outputs":{"expenses":{"name":"expenses","items":{"fields":[{"name":"expenseId"},{"name":"amount"},{"name":"state"},{"name":"submittedAt"}]}},"unique":["expenseId"]}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/spending.monthly-spending",
            """{"kind":"query","via":["entry-point/claimwick-app"],"reads":["aggregate/spending.expense"],"outputs":{"months":{"name":"months","items":{"fields":[{"name":"month"},{"name":"travel"},{"name":"meals"}]}}}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/spending.read-expense",
            """{"kind":"query","via":["entry-point/claimwick-app"],"reads":["aggregate/spending.expense"],"outputs":{"expenses":{"name":"expenses","items":{"fields":[{"name":"expenseId"},{"name":"amount"},{"name":"currency"}]}},"unique":["expenseId"]}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/spending.submit-expense",
            """{"kind":"command","via":["entry-point/claimwick-app"],"inputs":[{"name":"expenseId","type":"id","origin":"caller"},{"name":"amount","type":"decimal","origin":"caller"},{"name":"currency","type":"text","origin":"caller"},{"name":"receipt","type":"id","origin":"caller","required":false},{"name":"employee","type":"id","origin":"verified-claim"}],"idempotency":{"mode":"key","key":"{expenseId}","scope":"account","replay":"returns-first-result"}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/spending.submit-mileage",
            """{"kind":"command","via":["entry-point/claimwick-app"],"inputs":[{"name":"expenseId","type":"id","origin":"caller"},{"name":"distance","type":"decimal","origin":"caller"}]}""",
            root));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.home",
            "/",
            "HomePage",
            """{"metrics":[{"query":"use-case/spending.expense-totals","field":"submitted"}],"workLists":[{"title":"Waiting approval","query":"use-case/spending.list-expenses","columns":[{"field":"state","as":"stateBadge"}],"rowOpens":"screen/claimwick-app.expense-record"}],"onboarding":{"message":"File a first expense to fill this home.","steps":["screen/claimwick-app.expense-setup"]}}""",
            root));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.spending-home",
            "/spending",
            "HomePage",
            """{"workLists":[{"title":"Waiting approval","query":"use-case/spending.list-expenses","columns":[{"field":"state","as":"stateBadge"}],"rowOpens":"screen/claimwick-app.expense-record"}],"summaryChart":{"query":"use-case/spending.monthly-spending","series":[{"field":"travel"},{"field":"meals","label":"Meals"}]},"onboarding":{"message":"File a first expense to fill this home.","steps":["screen/claimwick-app.expense-list"]}}""",
            root));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.expense-list",
            "/expenses",
            "ListPage",
            """{"query":"use-case/spending.list-expenses"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.expense-record",
            "/expenses/{expenseId}",
            "RecordPage",
            """{"query":"use-case/spending.list-expenses"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.expense-setup",
            "/expenses/setup",
            "FormPage",
            """{"command":"use-case/spending.submit-expense"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.new-expense",
            "/expenses/new",
            "FormPage",
            """{"command":"use-case/spending.submit-expense","sections":[{"title":"Expense","fields":["amount","currency","receipt"]}],"cancelTo":"screen/claimwick-app.expense-list"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.refund-expense",
            "/expenses/refund",
            "FormPage",
            """{"command":"use-case/spending.no-such-command","sections":[{"title":"Expense","fields":["amount"]}],"cancelTo":"screen/claimwick-app.expense-list"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/claimwick-app.edit-expense",
            "/expenses/{expenseId}/edit",
            "FormPage",
            """{"command":"use-case/spending.submit-expense","load":"use-case/spending.read-expense","sections":[{"title":"Expense","fields":["amount","currency"]}],"lines":[{"field":"receiptLines","columns":[{"field":"description"},{"field":"spentOn","as":"date"}]}],"variants":[{"label":"Mileage claim","command":"use-case/spending.submit-mileage","sections":[{"title":"Trip","fields":["distance"]}]}],"cancelTo":"screen/claimwick-app.expense-list"}""",
            root));

        return model;
    }

    /// <summary>One screen record with the slots the slot resolution reads.</summary>
    /// <param name="id">The screen record id.</param>
    /// <param name="route">The screen route, or null when the screen states none.</param>
    /// <param name="pageType">The page type the screen follows.</param>
    /// <param name="slotsJson">The slots object.</param>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The screen record.</returns>
    static Record PageScreen(
        string id,
        string? route,
        string pageType,
        string slotsJson,
        string root) =>
        new()
        {
            Type = "screen",
            Id = id,
            Title = id,
            File = "screen.md",
            Line = 1,
            Raw = JsonElement.Parse(
                "{\"entryPoint\":\"entry-point/claimwick-app\","
                + (route is null ? "" : "\"route\":" + JsonSerializer.Serialize(route) + ",")
                + "\"offers\":[],\"serves\":[],\"leadsTo\":[],"
                + "\"job\":\"The employee checks the expenses home.\""
                + ",\"pageType\":" + JsonSerializer.Serialize(pageType)
                + ",\"slots\":" + slotsJson
                + ",\"states\":[{\"name\":\"Ready\",\"shows\":\"The screen shows its ready state.\"}]}"),
        };

    /// <summary>One record with parsed raw fields.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="fields">The raw record fields.</param>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The record.</returns>
    static Record Rec(string type, string id, string fields, string root)
    {
        using var document = JsonDocument.Parse(fields);

        return new Record
        {
            Type = type,
            Id = id,
            Title = id,
            File = Path.Combine(root, $"{type}.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }
}
