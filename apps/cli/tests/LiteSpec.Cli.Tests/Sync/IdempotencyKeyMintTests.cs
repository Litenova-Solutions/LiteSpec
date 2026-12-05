using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves a generated route creates the idempotency key input once per command run and fails loud on any other unsupplied input.</summary>
public sealed class IdempotencyKeyMintTests
{
    /// <summary>A form command creates its key input with the random source when no route parameter and no field supplies it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FormCommandMintsItsKeyInput()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var slots = FormSlots.From(model.ById["screen/test-app.new-loan"], model);

        var key = Assert.Single(slots.CommandInputs, input => input.Name == "requestId");
        Assert.True(key.Mint);
        Assert.Null(key.PageParam);

        var amount = Assert.Single(slots.CommandInputs, input => input.Name == "amount");
        Assert.False(amount.Mint);
    }

    /// <summary>A record in-place command creates its key input while the other identifier comes from the address.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordCommandMintsItsKeyInputFromTheAddress()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var slots = RecordSlots.From(model.ById["screen/test-app.expense-record"], model);
        var command = Assert.Single(slots.Commands);

        var expense = Assert.Single(command.Inputs, input => input.Name == "expense");
        Assert.False(expense.Mint);
        Assert.Equal("expenseId", expense.PageParam);

        var receipt = Assert.Single(command.Inputs, input => input.Name == "receipt");
        Assert.True(receipt.Mint);
        Assert.Null(receipt.PageParam);

        var rendered = RecordPageRouteRenderer.Render(slots, RecordPageType(), Frontend());
        Assert.Contains("expense: data.expenseId", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("receipt: crypto.randomUUID()", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>An unsupplied identifier that names no key placeholder fails loudly naming the screen, the command and the input.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnsuppliedIdentifierOutsideTheKeyFailsLoud()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var failure = Assert.Throws<InvalidOperationException>(() => FormSlots.From(model.ById["screen/test-app.broken-loan"], model));

        Assert.Contains("screen/test-app.broken-loan", failure.Message, StringComparison.Ordinal);
        Assert.Contains("use-case/test.create-loan", failure.Message, StringComparison.Ordinal);
        Assert.Contains("borrower", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A record command input the screen query also takes is left to the module helper, the way the query reads it, while the address still supplies the record identifier.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordCommandLeavesTheQueryScopeInputToTheModuleHelper()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var slots = RecordSlots.From(model.ById["screen/test-app.scoped-expense"], model);
        var command = Assert.Single(slots.Commands);

        var expense = Assert.Single(command.Inputs);
        Assert.Equal("expense", expense.Name);
        Assert.Equal("expenseId", expense.PageParam);

        var rendered = RecordPageRouteRenderer.Render(slots, RecordPageType(), Frontend());
        Assert.Contains("approveExpenseCommand({ expense: data.expenseId })", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("account:", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A record command input that neither the address, the screen query nor the key supplies still fails loudly naming the screen, the command and the input.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordCommandInputOutsideTheQueryScopeFailsLoud()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var failure = Assert.Throws<InvalidOperationException>(() => RecordSlots.From(model.ById["screen/test-app.assigned-expense"], model));

        Assert.Contains("screen/test-app.assigned-expense", failure.Message, StringComparison.Ordinal);
        Assert.Contains("use-case/test.assign-expense", failure.Message, StringComparison.Ordinal);
        Assert.Contains("approver", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A record command input identifying a record the entry point session holds is left to the module helper, while the address still supplies the record identifier.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordCommandLeavesTheSessionHeldInputToTheModuleHelper()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var slots = RecordSlots.From(model.ById["screen/test-app.branch-expense"], model);
        var command = Assert.Single(slots.Commands);

        var expense = Assert.Single(command.Inputs);
        Assert.Equal("expense", expense.Name);

        var rendered = RecordPageRouteRenderer.Render(slots, RecordPageType(), Frontend());
        Assert.Contains("renewExpenseCommand({ expense: data.expenseId })", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("branch:", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A record command input the loaded record holds as a top-level field is read from the record, and the command runs only once the record has loaded.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordCommandReadsTheInputTheLoadedRecordHolds()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var slots = RecordSlots.From(model.ById["screen/test-app.versioned-expense"], model);
        var command = Assert.Single(slots.Commands);

        var version = Assert.Single(command.Inputs, input => input.Name == "version");
        Assert.Equal("version", version.LoadedField);

        var rendered = RecordPageRouteRenderer.Render(slots, RecordPageType(), Frontend());
        Assert.Contains("if (record != null) void settleExpenseCommand({ expense: data.expenseId, version: record.version })", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A field that only the rows of a loaded list hold supplies no command input, so the command still fails loud.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordCommandInputOnlyAListRowHoldsFailsLoud()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var failure = Assert.Throws<InvalidOperationException>(() => RecordSlots.From(model.ById["screen/test-app.row-state-expense"], model));

        Assert.Contains("use-case/test.restate-expense", failure.Message, StringComparison.Ordinal);
        Assert.Contains("'state'", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A key input the loaded record holds is read from the record, never created, so a repeated run carries the version the person saw.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void KeyInputTheLoadedRecordHoldsIsNotMinted()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var slots = RecordSlots.From(model.ById["screen/test-app.closing-expense"], model);
        var command = Assert.Single(slots.Commands);

        var version = Assert.Single(command.Inputs, input => input.Name == "version");
        Assert.False(version.Mint);
        Assert.Equal("version", version.LoadedField);

        var rendered = RecordPageRouteRenderer.Render(slots, RecordPageType(), Frontend());
        Assert.Contains("closeExpenseCommand({ expense: data.expenseId, version: record.version })", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("crypto.randomUUID()", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A key input that a section field supplies is typed by the person, never created.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void KeyInputSuppliedByAFieldIsNotMinted()
    {
        using var temp = TestCli.Temp("mint-key");
        var model = MintModel(temp.Path);

        var slots = FormSlots.From(model.ById["screen/test-app.typed-loan"], model);

        var key = Assert.Single(slots.CommandInputs, input => input.Name == "requestId");
        Assert.False(key.Mint);
        Assert.Null(key.PageParam);
    }

    /// <summary>One project model holding the entry point, the keyed commands, and the form and record screens.</summary>
    /// <param name="root">The temporary project root.</param>
    /// <returns>The model with the mint records.</returns>
    static ProjectModel MintModel(string root)
    {
        if (!File.Exists(Path.Combine(root, ".litespec/project.yaml")))
        {
            Directory.CreateDirectory(Path.Combine(root, ".litespec"));
            File.WriteAllText(
                Path.Combine(root, ".litespec/project.yaml"),
                """
                {
                  "owners": ["test-team"],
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
            "entry-point/test-app",
            """{"kind":"browser","languages":["en"],"session":{"holds":["aggregate/test.branch"]}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.create-loan",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"requestId","type":"id","origin":"caller"},{"name":"amount","type":"decimal","origin":"caller"},{"name":"borrower","type":"id","origin":"caller","required":true}],"idempotency":{"mode":"key","key":"{requestId}","scope":"account","replay":"returns-first-result"}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.attach-receipt",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"expense","type":"id","origin":"caller"},{"name":"receipt","type":"id","origin":"caller"}],"idempotency":{"mode":"key","key":"{receipt}","scope":"account","replay":"returns-first-result"}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.read-expense",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.expense"],"outputs":{"expenses":{"name":"expenses","items":{"fields":[{"name":"expenseId"},{"name":"state"}]},"unique":["expenseId"]}}}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.new-loan",
            "/loans/new",
            "FormPage",
            """{"command":"use-case/test.create-loan","sections":[{"title":"Loan","fields":["amount","borrower"]}],"cancelTo":"screen/test-app.loan-list"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.typed-loan",
            "/loans/typed",
            "FormPage",
            """{"command":"use-case/test.create-loan","sections":[{"title":"Loan","fields":["requestId","amount","borrower"]}],"cancelTo":"screen/test-app.loan-list"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.broken-loan",
            "/loans/broken",
            "FormPage",
            """{"command":"use-case/test.create-loan","sections":[{"title":"Loan","fields":["amount"]}],"cancelTo":"screen/test-app.loan-list"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.loan-list",
            "/loans",
            "ListPage",
            """{"query":"use-case/test.read-expense"}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.expense-record",
            "/expenses/{expenseId}",
            "RecordPage",
            """{"query":"use-case/test.read-expense","title":"expenseId","state":"state","commands":["use-case/test.attach-receipt"],"sections":[{"title":"Expense","fields":[{"field":"expenseId"},{"field":"state"}]}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.read-scoped-expense",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.expense"],"inputs":[{"name":"account","type":"id","origin":"caller"},{"name":"expense","type":"id","origin":"caller"}],"outputs":{"expenses":{"name":"expenses","items":{"fields":[{"name":"expenseId"},{"name":"state"}]},"unique":["expenseId"]}}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.approve-expense",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"account","type":"id","origin":"caller"},{"name":"expense","type":"id","origin":"caller"}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.assign-expense",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"account","type":"id","origin":"caller"},{"name":"expense","type":"id","origin":"caller"},{"name":"approver","type":"id","origin":"caller"}]}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.scoped-expense",
            "/scoped/{expenseId}",
            "RecordPage",
            """{"query":"use-case/test.read-scoped-expense","title":"expenseId","state":"state","commands":["use-case/test.approve-expense"],"sections":[{"title":"Expense","fields":[{"field":"expenseId"},{"field":"state"}]}]}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.assigned-expense",
            "/assigned/{expenseId}",
            "RecordPage",
            """{"query":"use-case/test.read-scoped-expense","title":"expenseId","state":"state","commands":["use-case/test.assign-expense"],"sections":[{"title":"Expense","fields":[{"field":"expenseId"},{"field":"state"}]}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.renew-expense",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"branch","type":"id","identifies":"aggregate/test.branch","origin":"caller","required":true},{"name":"expense","type":"id","origin":"caller"}]}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.branch-expense",
            "/branch/{expenseId}",
            "RecordPage",
            """{"query":"use-case/test.read-expense","title":"expenseId","state":"state","commands":["use-case/test.renew-expense"],"sections":[{"title":"Expense","fields":[{"field":"expenseId"},{"field":"state"}]}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.read-versioned-expense",
            """{"kind":"query","via":["entry-point/test-app"],"reads":["aggregate/test.expense"],"outputs":{"include":{"expense":{"fields":[{"name":"expenseId","type":"id"},{"name":"state","type":"text"},{"name":"version","type":"text"}]}}}}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.settle-expense",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"expense","type":"id","origin":"caller"},{"name":"version","type":"text","origin":"caller","required":true}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.close-expense",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"expense","type":"id","origin":"caller"},{"name":"version","type":"text","origin":"caller","required":true}],"idempotency":{"mode":"key","key":"{expense}-{version}","scope":"account","replay":"returns-first-result"}}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.closing-expense",
            "/closing/{expenseId}",
            "RecordPage",
            """{"query":"use-case/test.read-versioned-expense","title":"expenseId","state":"state","commands":["use-case/test.close-expense"],"sections":[{"title":"Expense","fields":[{"field":"expenseId"},{"field":"state"}]}]}""",
            root));
        model.Records.Add(Rec(
            "use-case",
            "use-case/test.restate-expense",
            """{"kind":"command","via":["entry-point/test-app"],"inputs":[{"name":"expense","type":"id","origin":"caller"},{"name":"state","type":"text","origin":"caller","required":true}]}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.versioned-expense",
            "/versioned/{expenseId}",
            "RecordPage",
            """{"query":"use-case/test.read-versioned-expense","title":"expenseId","state":"state","commands":["use-case/test.settle-expense"],"sections":[{"title":"Expense","fields":[{"field":"expenseId"},{"field":"state"}]}]}""",
            root));
        model.Records.Add(PageScreen(
            "screen/test-app.row-state-expense",
            "/row-state/{expenseId}",
            "RecordPage",
            """{"query":"use-case/test.read-expense","title":"expenseId","state":"state","commands":["use-case/test.restate-expense"],"sections":[{"title":"Expense","fields":[{"field":"expenseId"},{"field":"state"}]}]}""",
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
                "{\"entryPoint\":\"entry-point/test-app\","
                + (route is null ? "" : "\"route\":" + JsonSerializer.Serialize(route) + ",")
                + "\"offers\":[],\"serves\":[],\"leadsTo\":[],"
                + "\"job\":\"The reader checks the loans.\""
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

    /// <summary>The RecordPage definition the renderer reads, with the regions the route fills.</summary>
    /// <returns>The page type definition.</returns>
    static LiteSpec.Cli.Model.Ui.PageTypeDefinition RecordPageType() =>
        new(
            "RecordPage", true, true, "medium", 6, "Which one is this, and what can I do with it?",
            [
                new("query", "detailQuery", true, null, null, null, null, null, []),
                new("title", "field", true, null, null, null, null, null, []),
                new("commands", "commands", false, null, null, null, null, null, []),
            ],
            null);

    /// <summary>One frontend the renderer reads, rooted at the working directory.</summary>
    /// <returns>The frontend paths.</returns>
    static FrontendInfo Frontend() =>
        new("web", ".", "src/routes", "src/lib/modules", "src/lib/app");
}
