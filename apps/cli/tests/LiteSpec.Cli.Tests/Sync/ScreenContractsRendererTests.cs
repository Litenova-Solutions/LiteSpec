using System.Diagnostics;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the screen contracts renderer writes one typed contract per screen.</summary>
public sealed class ScreenContractsRendererTests
{
    /// <summary>Screens render ordered by route then id with the contract fields a route reads: href, offers, permissions and leadsTo.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScreensRenderOrderedByRouteThenIdWithContractFields()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.loan-record",
                "/loans/{loanId}",
                "detail",
                "DetailPage",
                ["use-case/lending.list-loans"],
                ["permission/read-loans"],
                [new ScreenContractsRenderer.LeadsToTarget("screen/library-app.loan-review", "/loans/{loanId}/review")],
                ["loading", "error"]),
            new(
                "screen/library-app.loan-list",
                "/loans",
                "list",
                "ListPage",
                ["use-case/lending.borrow-copy", "use-case/lending.list-loans"],
                ["permission/borrow-copy"],
                [],
                ["first-use", "no-results"]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.DoesNotContain(".svelte", text);
        Assert.DoesNotContain("@litespec/ui-svelte", text);
        Assert.Contains("export const screens = {", text);
        Assert.Contains("export type ScreenId = keyof typeof screens;", text);
        Assert.Contains("export type ScreenContract = (typeof screens)[ScreenId];", text);
        Assert.Contains("id: \"screen/library-app.loan-list\",", text);
        Assert.Contains("route: \"/loans\",", text);
        Assert.Contains("archetype: \"list\",", text);
        Assert.Contains("href: (): string => \"/loans\",", text);
        Assert.Contains("offers: [\"use-case/lending.borrow-copy\", \"use-case/lending.list-loans\"] as const,", text);
        Assert.Contains("permissions: [\"permission/borrow-copy\"] as const,", text);
        Assert.Contains("leadsTo: {} as const,", text);
        Assert.Contains("id: \"screen/library-app.loan-record\",", text);
        Assert.Contains("href: (params: { loanId: string | number }): string => `/loans/${params.loanId}`,", text);
        Assert.Contains("\"screen/library-app.loan-review\": (params: { loanId: string | number }): string => `/loans/${params.loanId}/review`,", text);
        Assert.True(
            text.IndexOf("screen/library-app.loan-list", StringComparison.Ordinal) < text.IndexOf("screen/library-app.loan-record", StringComparison.Ordinal),
            "Screens order by route then id.");
    }

    /// <summary>A leadsTo target with no route renders an empty builder, and a fixed target renders a fixed string.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void LeadsToWithoutARouteRendersAnEmptyBuilder()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.loan-list",
                "/loans",
                "list",
                "ListPage",
                [],
                [],
                [
                    new ScreenContractsRenderer.LeadsToTarget("screen/library-app.hosted", null),
                    new ScreenContractsRenderer.LeadsToTarget("screen/library-app.returns", "/returns"),
                ],
                ["empty"]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("leadsTo: {", text);
        Assert.Contains("\"screen/library-app.hosted\": (): string => \"\",", text);
        Assert.Contains("\"screen/library-app.returns\": (): string => \"/returns\",", text);
        Assert.Contains("offers: [] as const,", text);
        Assert.Contains("permissions: [] as const,", text);
        Assert.True(
            text.IndexOf("screen/library-app.hosted", StringComparison.Ordinal) < text.IndexOf("screen/library-app.returns", StringComparison.Ordinal),
            "Targets order by id.");
    }

    /// <summary>Literals escape quotes and parameter names sanitize to valid identifiers.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void LiteralsEscapeAndParameterNamesSanitize()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.shelf",
                "/shelf/{shelf-id}",
                "custom",
                "PageFrame",
                [],
                [],
                [],
                []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("href: (params: { shelf_id: string | number }): string => `/shelf/${params.shelf_id}`,", text);
    }

    /// <summary>Each record field type maps to the table column kind the specification gives it.</summary>
    /// <param name="recordType">The record field type.</param>
    /// <param name="expected">The column kind the specification gives that type.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("money", "money")]
    [InlineData("decimal", "quantity")]
    [InlineData("integer", "quantity")]
    [InlineData("date", "date")]
    [InlineData("date-time", "date-time")]
    [InlineData("id", "id")]
    [InlineData("text", "text")]
    [InlineData("email", "text")]
    [InlineData("boolean", "status")]
    [InlineData("duration", "text")]
    [InlineData("object", "text")]
    [InlineData("list", "text")]
    [InlineData("file", "text")]
    [InlineData("choice", "text")]
    public void EachRecordTypeMapsToItsColumnKind(string recordType, string expected)
    {
        Assert.Equal(expected, ScreenContractsRenderer.ColumnKindOf(recordType, isLifecycleState: false));
    }

    /// <summary>Each screen renders its declared display states in record order, and a screen with none renders an empty tuple.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScreensRenderTheirDisplayStatesInRecordOrder()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/library-app.loan-list", "/loans", "list", "ListPage", [], [], [], ["first-use", "no-results", "error"]),
            new("screen/library-app.start", "/", "landing", "LandingPage", [], [], [], []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("    states: [\"first-use\", \"no-results\", \"error\"] as const,", text);
        Assert.Contains("    states: [] as const,", text);
    }

    /// <summary>A list screen renders its filters, row identity, row target and page size; a null row target renders null.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ListScreenRendersItsFiltersIdentityRowTargetAndPageSize()
    {
        var list = new ScreenContractsRenderer.ScreenList(
            [new ScreenContractsRenderer.ScreenFilter("state", ["Submitted", "Approved"])],
            "expenseId",
            "screen/spending-app.expense-record",
            25);
        var withoutTarget = new ScreenContractsRenderer.ScreenList([], "expenseId", null, 10);
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/spending-app.expense-list", "/expenses", "list", "ListPage", [], [], [], ["first-use"], [], list),
            new("screen/library-app.loan-list", "/loans", "list", "ListPage", [], [], [], ["first-use"], [], withoutTarget),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains(
            "    list: {\n"
            + "      filters: [\n"
            + "        { name: \"state\", choices: [\"Submitted\", \"Approved\"] as const },\n"
            + "      ] as const,\n"
            + "      inputs: [] as const,\n"
            + "      identity: \"expenseId\",\n"
            + "      rowOpens: \"screen/spending-app.expense-record\",\n"
            + "      defaultLimit: 25,\n"
            + "    } as const,",
            text);
        Assert.Contains(
            "      filters: [] as const,\n"
            + "      inputs: [] as const,\n"
            + "      identity: \"expenseId\",\n"
            + "      rowOpens: null,\n"
            + "      defaultLimit: 10,\n",
            text);
        Assert.Equal(2, text.Split("    list: {").Length - 1);
    }

    /// <summary>A list over an unpaged query renders its list block with a null default limit, and a paged list renders its page size.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AnUnpagedListRendersANullDefaultLimitAndAPagedListItsPageSize()
    {
        var unpaged = new ScreenContractsRenderer.ScreenList([], "checkInId", null, null);
        var paged = new ScreenContractsRenderer.ScreenList([], "expenseId", null, 25);
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/library-app.check-in-list", "/check-ins", "list", "ListPage", [], [], [], ["first-use"], [], unpaged),
            new("screen/spending-app.expense-list", "/expenses", "list", "ListPage", [], [], [], ["first-use"], [], paged),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("      defaultLimit: null,\n", text);
        Assert.Contains("      defaultLimit: 25,\n", text);
        Assert.Equal(2, text.Split("    list: {").Length - 1);
    }

    /// <summary>A screen that is not a list renders neither columns nor a list block.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ANonListScreenRendersNoListBlock()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/spending-app.home", "/", "home", "HomePage", [], [], [], ["empty"]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var home = ScreenBlockOf(text, "screen/spending-app.home");

        Assert.DoesNotContain("list: {", home);
        Assert.DoesNotContain("columns:", home);
    }

    /// <summary>A choice that is the lifecycle state of the aggregate the query reads maps to status; no other type does.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ALifecycleChoiceMapsToStatus()
    {
        Assert.Equal("status", ScreenContractsRenderer.ColumnKindOf("choice", isLifecycleState: true));
        Assert.Equal("text", ScreenContractsRenderer.ColumnKindOf("text", isLifecycleState: true));
    }

    /// <summary>An unknown record type and an absent one fall back to text rather than inventing a kind.</summary>
    /// <param name="recordType">The unknown or absent record field type.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("uuid")]
    [InlineData(null)]
    public void AnUnknownOrAbsentRecordTypeFallsBackToText(string? recordType)
    {
        Assert.Equal("text", ScreenContractsRenderer.ColumnKindOf(recordType, isLifecycleState: false));
    }

    /// <summary>A list screen renders its columns in output order with the kind of each field; a screen with no list query renders no columns line.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ListScreenRendersColumnsInOutputOrderAndOtherScreensRenderNone()
    {
        var columns = new List<ScreenContractsRenderer.ScreenColumn>
        {
            new("expenseId", "id"),
            new("amount", "money"),
            new("submittedAt", "date-time"),
            new("hasReceipt", "text"),
        };
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/spending-app.expense-list", "/expenses", "list", "ListPage", [], [], [], ["first-use"], columns),
            new("screen/spending-app.home", "/", "home", "HomePage", [], [], [], ["loading"]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains(
            "    columns: [\n"
            + "      { name: \"expenseId\", kind: \"id\" },\n"
            + "      { name: \"amount\", kind: \"money\" },\n"
            + "      { name: \"submittedAt\", kind: \"date-time\" },\n"
            + "      { name: \"hasReceipt\", kind: \"text\" },\n"
            + "    ] as const,",
            text);
        Assert.Equal(1, text.Split("    columns: [").Length - 1);
        Assert.DoesNotContain("columns:", ScreenBlockOf(text, "screen/spending-app.home"));
    }

    /// <summary>A list query that returns no fields renders an empty columns array, distinct from no list query.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AListWithNoColumnsRendersAnEmptyArray()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/library-app.loan-list", "/loans", "list", "ListPage", [], [], [], ["first-use"], []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("    columns: [] as const,", text);
    }

    /// <summary>The entry point formats render once as typed data before the screens, and are absent when the frontend declares none.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EntryPointFormatsRenderOnceBeforeTheScreens()
    {
        var formats = new ScreenContractsRenderer.EntryPointFormats(
            "code-and-the-currency-s-own-decimals",
            "one-form-per-table-with-the-zone-stated-once");

        var text = ScreenContractsRenderer.RenderTypeScript([], formats);
        var without = ScreenContractsRenderer.RenderTypeScript([]);

        Assert.Contains(
            "export const entryPointFormats = {\n"
            + "  money: \"code-and-the-currency-s-own-decimals\",\n"
            + "  moment: \"one-form-per-table-with-the-zone-stated-once\",\n"
            + "} as const;",
            text);
        Assert.True(
            text.IndexOf("entryPointFormats", StringComparison.Ordinal) < text.IndexOf("export const screens", StringComparison.Ordinal),
            "The formats render before the screens.");
        Assert.DoesNotContain("entryPointFormats", without);
    }

    /// <summary>An empty screen set renders the empty map with the shared key and contract types.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyScreensRenderAnEmptyMap()
    {
        var text = ScreenContractsRenderer.RenderTypeScript([]);

        Assert.Contains("export const screens = {", text);
        Assert.Contains("} as const;", text);
        Assert.Contains("export type ScreenId = keyof typeof screens;", text);
        Assert.DoesNotContain("id: ", text);
    }

    /// <summary>A detail screen renders its read query, the route parameter that names the record, and its facts with their kinds in order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailScreenRendersItsReadQueryIdentityAndFacts()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.expense-record",
                "/expenses/{expenseId}",
                "detail",
                "DetailPage",
                ["use-case/spending.read-expense"],
                ["permission/read-expense"],
                [],
                ["loading", "not-found", "refused"],
                Detail: new ScreenContractsRenderer.ScreenDetail(
                    "use-case/spending.read-expense",
                    "expenseId",
                    [
                        new ScreenContractsRenderer.ScreenFact("expenseId", "id"),
                        new ScreenContractsRenderer.ScreenFact("description", "text"),
                        new ScreenContractsRenderer.ScreenFact("state", "status"),
                    ])),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("    detail: {\n      read: \"use-case/spending.read-expense\",\n      identity: \"expenseId\",\n", text);
        Assert.Contains("        { name: \"expenseId\", kind: \"id\" },\n        { name: \"description\", kind: \"text\" },\n        { name: \"state\", kind: \"status\" },\n", text);
    }

    /// <summary>A detail whose read query has no scalar facts renders an empty facts tuple, and a screen with no detail renders no detail block.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailWithoutFactsRendersAnEmptyTupleAndOtherScreensRenderNoDetail()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.loan",
                "/loans/{loan}",
                "detail",
                "DetailPage",
                ["use-case/lending.read-loan"],
                [],
                [],
                ["loading"],
                Detail: new ScreenContractsRenderer.ScreenDetail("use-case/lending.read-loan", "loan", [])),
            new(
                "screen/library-app.loans",
                "/loans",
                "list",
                "ListPage",
                [],
                [],
                [],
                []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("      facts: [] as const,\n", text);
        Assert.Equal(1, CountOf(text, "detail: {"));
    }

    /// <summary>A form renders its command and its fields in record order, with the control facts each record type states.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FormScreenRendersItsCommandAndFieldsInRecordOrder()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.new-expense",
                "/expenses/new",
                "form",
                "FormPage",
                ["use-case/spending.list-expenses", "use-case/spending.submit-expense"],
                [],
                [],
                ["submitting", "refused", "error"],
                Form: new ScreenContractsRenderer.ScreenCommand(
                    "use-case/spending.submit-expense",
                    [
                        new ScreenContractsRenderer.ScreenFormField("amount", "decimal", true),
                        new ScreenContractsRenderer.ScreenFormField(
                            "category",
                            "choice",
                            true,
                            Choices: ["Travel", "Meals"]),
                        new ScreenContractsRenderer.ScreenFormField(
                            "receipt",
                            "id",
                            false,
                            Identifies: "aggregate/spending.receipt"),
                    ])),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("    form: {\n      command: \"use-case/spending.submit-expense\",\n      fields: [\n", text);
        Assert.Contains("        { name: \"amount\", kind: \"decimal\", required: true },\n", text);
        Assert.Contains("        { name: \"category\", kind: \"choice\", required: true, choices: [\"Travel\", \"Meals\"] },\n", text);
        Assert.Contains("        { name: \"receipt\", kind: \"id\", required: false, identifies: \"aggregate/spending.receipt\" },\n", text);
        Assert.True(
            text.IndexOf("\"amount\"", StringComparison.Ordinal) < text.IndexOf("\"category\"", StringComparison.Ordinal)
            && text.IndexOf("\"category\"", StringComparison.Ordinal) < text.IndexOf("\"receipt\"", StringComparison.Ordinal),
            "Fields render in record order.");
    }

    /// <summary>A route-bound id field renders the route parameter that supplies it as its last property, and a field the caller sets renders none.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteBoundFieldRendersItsRouteParameterLast()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.expense-erasure",
                "/expenses/{expenseId}/erasure",
                "form",
                "FormPage",
                ["use-case/spending.erase-personal-data"],
                [],
                [],
                ["submitting", "refused", "error"],
                Form: new ScreenContractsRenderer.ScreenCommand(
                    "use-case/spending.erase-personal-data",
                    [
                        new ScreenContractsRenderer.ScreenFormField(
                            "expense",
                            "id",
                            true,
                            Identifies: "aggregate/spending.expense",
                            FromRoute: "expenseId"),
                        new ScreenContractsRenderer.ScreenFormField("reason", "text", false),
                    ])),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains(
            "        { name: \"expense\", kind: \"id\", required: true, identifies: \"aggregate/spending.expense\", fromRoute: \"expenseId\" },\n",
            text);
        Assert.Contains("        { name: \"reason\", kind: \"text\", required: false },\n", text);
    }

    /// <summary>A form whose command takes no caller input renders an empty fields tuple, and a non-form screen renders no form block.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FormWithoutInputsRendersAnEmptyTupleAndOtherScreensRenderNoForm()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.settle",
                "/settle",
                "form",
                "FormPage",
                ["use-case/spending.settle"],
                [],
                [],
                [],
                Form: new ScreenContractsRenderer.ScreenCommand("use-case/spending.settle", [])),
            new(
                "screen/spending-app.expense-list",
                "/expenses",
                "list",
                "ListPage",
                [],
                [],
                [],
                []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("      fields: [] as const,\n", text);
        Assert.Equal(1, CountOf(text, "form: {"));
    }

    /// <summary>A nested object field renders its fields, and a list field renders its item shape under the list's name.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FormFieldsNestObjectsAndListItems()
    {
        var item = new ScreenContractsRenderer.ScreenFormField(
            "lines",
            "object",
            false,
            Fields:
            [
                new ScreenContractsRenderer.ScreenFormField("sku", "text", true),
                new ScreenContractsRenderer.ScreenFormField("quantity", "integer", true),
            ]);
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.order",
                "/orders/new",
                "form",
                "FormPage",
                ["use-case/shop.place-order"],
                [],
                [],
                [],
                Form: new ScreenContractsRenderer.ScreenCommand(
                    "use-case/shop.place-order",
                    [
                        new ScreenContractsRenderer.ScreenFormField("lines", "list", true, Item: item),
                    ])),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains(
            "        { name: \"lines\", kind: \"list\", required: true, item: { name: \"lines\", kind: \"object\", required: false, fields: [{ name: \"sku\", kind: \"text\", required: true }, { name: \"quantity\", kind: \"integer\", required: true }] } },\n",
            text);
    }

    /// <summary>A file size limit reads its number and unit as bytes; a unit outside the record's four or a missing limit reads as none.</summary>
    /// <param name="text">The record limit text, or null when absent.</param>
    /// <param name="expected">The limit in bytes, or null when none reads.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("0 B", 0L)]
    [InlineData("1.5 KB", 1536L)]
    [InlineData("5 MB", 5242880L)]
    [InlineData("2 GB", 2147483648L)]
    [InlineData("5 TB", null)]
    [InlineData("5MB", null)]
    [InlineData(null, null)]
    public void FileSizeLimitsReadTheirRecordUnitsAsBytes(string? text, long? expected)
    {
        Assert.Equal(expected, ScreenContractsRenderer.MaxSizeBytesOf(text));
    }

    /// <summary>A settings screen renders one section for each command it offers in record order, and a settings screen with no command renders an empty list.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SettingsScreenRendersOneSectionPerCommandInRecordOrder()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.settings",
                "/settings",
                "settings",
                "SettingsPage",
                ["use-case/spending.change-receipt-threshold", "use-case/spending.change-reminder-preference"],
                [],
                [],
                ["submitting", "refused", "error"],
                Settings: new ScreenContractsRenderer.ScreenSettings(
                [
                    new ScreenContractsRenderer.ScreenCommand(
                        "use-case/spending.change-receipt-threshold",
                        [new ScreenContractsRenderer.ScreenFormField("threshold", "money", true)]),
                    new ScreenContractsRenderer.ScreenCommand("use-case/spending.change-reminder-preference", []),
                ])),
            new(
                "screen/library-app.preferences",
                "/preferences",
                "settings",
                "SettingsPage",
                [],
                [],
                [],
                [],
                Settings: new ScreenContractsRenderer.ScreenSettings([])),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var first = ScreenBlockOf(text, "screen/spending-app.settings");
        var empty = ScreenBlockOf(text, "screen/library-app.preferences");

        Assert.True(
            first.IndexOf("use-case/spending.change-receipt-threshold", StringComparison.Ordinal)
                < first.IndexOf("use-case/spending.change-reminder-preference", StringComparison.Ordinal),
            "Sections render in record order.");
        Assert.Contains("        { name: \"threshold\", kind: \"money\", required: true },\n", first);
        Assert.Contains("      sections: [] as const,\n", empty);
    }

    /// <summary>A report renders its query, its parameters, its columns and its exports; a workbench renders its read facts and one decision for each command.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReportAndWorkbenchRenderTheirBlocks()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.report",
                "/reports",
                "report",
                "ReportPage",
                ["use-case/reporting.list-reimbursed-expenses", "use-case/spending.export-expenses"],
                [],
                [],
                ["loading", "empty", "error", "refused"],
                Report: new ScreenContractsRenderer.ScreenReport(
                    "use-case/reporting.list-reimbursed-expenses",
                    [new ScreenContractsRenderer.ScreenFormField("from", "date", false)],
                    [
                        new ScreenContractsRenderer.ScreenColumn("expenseId", "id"),
                        new ScreenContractsRenderer.ScreenColumn("amount", "quantity"),
                    ],
                    ["use-case/spending.export-expenses"])),
            new(
                "screen/spending-app.expense-decision",
                "/expenses/{expenseId}/decision",
                "workbench",
                "WorkbenchPage",
                ["use-case/spending.approve-expense", "use-case/spending.read-expense", "use-case/spending.refuse-expense"],
                [],
                [],
                ["loading", "not-found", "refused"],
                Workbench: new ScreenContractsRenderer.ScreenWorkbench(
                    new ScreenContractsRenderer.ScreenDetail(
                        "use-case/spending.read-expense",
                        "expenseId",
                        [new ScreenContractsRenderer.ScreenFact("state", "status")]),
                    [
                        new ScreenContractsRenderer.ScreenCommand(
                            "use-case/spending.approve-expense",
                            [new ScreenContractsRenderer.ScreenFormField("expense", "id", true, Identifies: "aggregate/spending.expense")]),
                        new ScreenContractsRenderer.ScreenCommand("use-case/spending.refuse-expense", []),
                    ])),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var report = ScreenBlockOf(text, "screen/spending-app.report");
        var workbench = ScreenBlockOf(text, "screen/spending-app.expense-decision");

        Assert.Contains("      query: \"use-case/reporting.list-reimbursed-expenses\",\n", report);
        Assert.Contains("      parameters: [\n        { name: \"from\", kind: \"date\", required: false },\n      ] as const,\n", report);
        Assert.Contains("        { name: \"amount\", kind: \"quantity\" },\n", report);
        Assert.Contains("      exports: [\"use-case/spending.export-expenses\"] as const,\n", report);
        Assert.Contains("      read: \"use-case/spending.read-expense\",\n      identity: \"expenseId\",\n", workbench);
        Assert.Contains("        { name: \"state\", kind: \"status\" },\n", workbench);
        Assert.Contains("      decisions: [\n", workbench);
        Assert.DoesNotContain("use-case/spending.read-expense\"]", report);
    }

    /// <summary>A wizard renders its one command as a form; a screen of another archetype renders none of the settings, report, workbench or form blocks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WizardRendersAFormAndOtherArchetypesRenderNoNewBlock()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.place-hold",
                "/holds/new",
                "wizard",
                "WizardPage",
                ["use-case/lending.place-hold"],
                [],
                [],
                ["refused"],
                Form: new ScreenContractsRenderer.ScreenCommand(
                    "use-case/lending.place-hold",
                    [new ScreenContractsRenderer.ScreenFormField("copy", "id", true, Identifies: "aggregate/lending.copy")])),
            new(
                "screen/library-app.loans",
                "/loans",
                "list",
                "ListPage",
                ["use-case/lending.list-loans"],
                [],
                [],
                []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var wizard = ScreenBlockOf(text, "screen/library-app.place-hold");
        var list = ScreenBlockOf(text, "screen/library-app.loans");

        Assert.Contains("    form: {\n      command: \"use-case/lending.place-hold\",\n", wizard);
        Assert.DoesNotContain("settings: {", list);
        Assert.DoesNotContain("report: {", list);
        Assert.DoesNotContain("workbench: {", list);
        Assert.DoesNotContain("form: {", list);
    }

    /// <summary>A list screen exports its exact row and filter types from RowFor and FilterFor over its contract entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ListScreenExportsItsExactRowAndFilterTypes()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.expense-list",
                "/expenses",
                "list",
                "ListPage",
                [],
                [],
                [],
                ["first-use"],
                [new ScreenContractsRenderer.ScreenColumn("expenseId", "id"), new ScreenContractsRenderer.ScreenColumn("amount", "money")],
                new ScreenContractsRenderer.ScreenList(
                    [new ScreenContractsRenderer.ScreenFilter("state", ["Submitted"])],
                    "expenseId",
                    null,
                    25)),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("export type MoneyValue = { amount: string; currency: string };", text);
        Assert.Contains("export type TemplateValue = string | number | boolean | MoneyValue | null;", text);
        Assert.Contains(
            "export type ColumnValue<Kind extends string, Money = MoneyValue> =\n"
            + "  Kind extends \"money\" ? Money | null :\n"
            + "  Kind extends \"number\" ? number | null :\n"
            + "  Kind extends \"quantity\" ? string | number | null :\n"
            + "  Kind extends \"status\" ? string | boolean | null :\n"
            + "  Kind extends \"id\" | \"date\" | \"date-time\" | \"text\" ? string | null :\n"
            + "  TemplateValue;",
            text);
        Assert.Contains(
            "export type RowFor<\n"
            + "  C extends { columns: readonly { name: string; kind: string }[] },\n"
            + "  Money = MoneyValue\n"
            + "> = {\n"
            + "  [Col in C[\"columns\"][number] as Col[\"name\"]]: ColumnValue<Col[\"kind\"], Money>;\n"
            + "};",
            text);
        Assert.Contains(
            "export type FilterFor<C extends { list: { filters: readonly { name: string }[] } }> =\n"
            + "  C[\"list\"][\"filters\"][number][\"name\"];",
            text);
        Assert.Contains("export type ExpenseListRow = RowFor<(typeof screens)[\"screen/spending-app.expense-list\"]>;", text);
        Assert.Contains("export type ExpenseListFilter = FilterFor<(typeof screens)[\"screen/spending-app.expense-list\"]>;", text);
        Assert.True(
            text.IndexOf("export type ScreenContract", StringComparison.Ordinal)
                < text.IndexOf("export type ExpenseListRow", StringComparison.Ordinal),
            "The per-screen types follow the screens map they read.");
    }

    /// <summary>A screen with no list, detail or form facts exports no per-screen type, and an empty screen set still exports RowFor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScreensWithoutFactsExportNoPerScreenType()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/spending-app.home", "/", "home", "HomePage", [], [], [], ["empty"]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var empty = ScreenContractsRenderer.RenderTypeScript([]);

        Assert.Contains("export type RowFor<", text);
        Assert.DoesNotContain("HomeRow", text);
        Assert.DoesNotContain("HomeFilter", text);
        Assert.DoesNotContain("HomeDetail", text);
        Assert.DoesNotContain("HomeFormField", text);
        Assert.Contains("export type RowFor<", empty);
        Assert.DoesNotContain("RowFor<(typeof screens)", empty);
    }

    /// <summary>A list screen with no columns still exports its row type, which reads the empty record.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AListWithoutColumnsStillExportsItsRowType()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/library-app.loan-list", "/loans", "list", "ListPage", [], [], [], ["first-use"], []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("export type LoanListRow = RowFor<(typeof screens)[\"screen/library-app.loan-list\"]>;", text);
    }

    /// <summary>A detail screen exports its fact record type, a form screen its field key union, and a report screen its row type over its report columns.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailFormAndReportScreensExportTheirTypedKeys()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.expense-record",
                "/expenses/{expenseId}",
                "detail",
                "DetailPage",
                [],
                [],
                [],
                ["loading"],
                Detail: new ScreenContractsRenderer.ScreenDetail(
                    "use-case/spending.read-expense",
                    "expenseId",
                    [new ScreenContractsRenderer.ScreenFact("expenseId", "id")])),
            new(
                "screen/spending-app.new-expense",
                "/expenses/new",
                "form",
                "FormPage",
                [],
                [],
                [],
                [],
                Form: new ScreenContractsRenderer.ScreenCommand(
                    "use-case/spending.submit-expense",
                    [new ScreenContractsRenderer.ScreenFormField("amount", "decimal", true)])),
            new(
                "screen/spending-app.report",
                "/reports",
                "report",
                "ReportPage",
                [],
                [],
                [],
                [],
                Report: new ScreenContractsRenderer.ScreenReport(
                    "use-case/reporting.list-reimbursed-expenses",
                    [],
                    [new ScreenContractsRenderer.ScreenColumn("amount", "quantity")],
                    [])),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("export type ExpenseRecordDetail = Record<(typeof screens)[\"screen/spending-app.expense-record\"][\"detail\"][\"facts\"][number][\"name\"], TemplateValue>;", text);
        Assert.Contains("export type NewExpenseFormField = (typeof screens)[\"screen/spending-app.new-expense\"][\"form\"][\"fields\"][number][\"name\"];", text);
        Assert.Contains("export type ReportRow = RowFor<(typeof screens)[\"screen/spending-app.report\"][\"report\"]>;", text);
        Assert.DoesNotContain("ExpenseRecordRow", text);
        Assert.DoesNotContain("NewExpenseRow", text);
    }

    /// <summary>Two screens whose names sanitize to the same type base take distinct type names in screen order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScreensWithTheSameTypeBaseTakeDistinctTypeNames()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/spending-app.expense-list", "/expenses", "list", "ListPage", [], [], [], [], [new ScreenContractsRenderer.ScreenColumn("expenseId", "id")]),
            new("screen/library-app.expense-list", "/loans", "list", "ListPage", [], [], [], [], [new ScreenContractsRenderer.ScreenColumn("loanId", "id")]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("export type ExpenseListRow = RowFor<(typeof screens)[\"screen/spending-app.expense-list\"]>;", text);
        Assert.Contains("export type ExpenseListRow2 = RowFor<(typeof screens)[\"screen/library-app.expense-list\"]>;", text);
    }

    /// <summary>A list screen renders every typed caller input of its query beside its choice filters, filters first.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ListScreenRendersItsTypedInputsBesideItsFilters()
    {
        var list = new ScreenContractsRenderer.ScreenList(
            [new ScreenContractsRenderer.ScreenFilter("state", ["Submitted", "Approved"])],
            "expenseId",
            null,
            25,
            [
                new ScreenContractsRenderer.ScreenFormField("search", "text", false),
                new ScreenContractsRenderer.ScreenFormField("state", "choice", false, Choices: ["Submitted", "Approved"]),
                new ScreenContractsRenderer.ScreenFormField("from", "date", false),
            ]);
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/spending-app.expense-list", "/expenses", "list", "ListPage", [], [], [], ["first-use"], [], list),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var block = ScreenBlockOf(text, "screen/spending-app.expense-list");

        Assert.Contains(
            "      inputs: [\n"
            + "        { name: \"search\", kind: \"text\", required: false },\n"
            + "        { name: \"state\", kind: \"choice\", required: false, choices: [\"Submitted\", \"Approved\"] },\n"
            + "        { name: \"from\", kind: \"date\", required: false },\n"
            + "      ] as const,\n",
            block);
        Assert.True(
            block.IndexOf("      filters: [", StringComparison.Ordinal)
                < block.IndexOf("      inputs: [", StringComparison.Ordinal)
                && block.IndexOf("      inputs: [", StringComparison.Ordinal)
                    < block.IndexOf("      identity: \"expenseId\",", StringComparison.Ordinal),
            "The inputs render beside the filters, before the row identity.");
    }

    /// <summary>A form screen renders every offered command in record order beside its first command as the form.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FormScreenRendersEveryFormBesideTheFirstFormInRecordOrder()
    {
        var first = new ScreenContractsRenderer.ScreenCommand(
            "use-case/spending.submit-expense",
            [new ScreenContractsRenderer.ScreenFormField("amount", "decimal", true)]);
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.new-expense",
                "/expenses/new",
                "form",
                "FormPage",
                ["use-case/spending.attach-receipt", "use-case/spending.submit-expense"],
                [],
                [],
                ["submitting"],
                Form: first,
                Forms:
                [
                    first,
                    new ScreenContractsRenderer.ScreenCommand("use-case/spending.attach-receipt", []),
                ]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var block = ScreenBlockOf(text, "screen/spending-app.new-expense");
        var formsAt = block.IndexOf("    forms: [", StringComparison.Ordinal);

        Assert.Contains("    form: {\n      command: \"use-case/spending.submit-expense\",\n", block);
        Assert.True(formsAt >= 0, "The forms array renders.");
        Assert.Contains("        command: \"use-case/spending.attach-receipt\",\n        fields: [] as const,\n", block[formsAt..]);
        Assert.True(
            formsAt < block.IndexOf("use-case/spending.attach-receipt", formsAt, StringComparison.Ordinal),
            "The forms array follows the form block.");
        Assert.True(
            block.IndexOf("use-case/spending.submit-expense", formsAt, StringComparison.Ordinal)
                < block.IndexOf("use-case/spending.attach-receipt", formsAt, StringComparison.Ordinal),
            "The forms render in record order.");
    }

    /// <summary>A report screen renders every qualifying report in record order beside its first report.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReportScreenRendersEveryReportBesideTheFirstReportInRecordOrder()
    {
        var first = new ScreenContractsRenderer.ScreenReport(
            "use-case/reporting.list-reimbursed-expenses",
            [new ScreenContractsRenderer.ScreenFormField("from", "date", false)],
            [new ScreenContractsRenderer.ScreenColumn("expenseId", "id")],
            []);
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.report",
                "/reports",
                "report",
                "ReportPage",
                [],
                [],
                [],
                ["loading"],
                Report: first,
                Reports:
                [
                    first,
                    new ScreenContractsRenderer.ScreenReport(
                        "use-case/reporting.list-overdue-expenses",
                        [],
                        [new ScreenContractsRenderer.ScreenColumn("daysOverdue", "quantity")],
                        ["use-case/spending.export-expenses"]),
                ]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var block = ScreenBlockOf(text, "screen/spending-app.report");
        var reportsAt = block.IndexOf("    reports: [", StringComparison.Ordinal);

        Assert.Contains("    report: {\n      query: \"use-case/reporting.list-reimbursed-expenses\",\n", block);
        Assert.True(reportsAt >= 0, "The reports array renders.");
        Assert.Contains("          { name: \"daysOverdue\", kind: \"quantity\" },\n", block[reportsAt..]);
        Assert.True(
            block.IndexOf("use-case/reporting.list-reimbursed-expenses", reportsAt, StringComparison.Ordinal)
                < block.IndexOf("use-case/reporting.list-overdue-expenses", reportsAt, StringComparison.Ordinal),
            "The reports render in record order.");
    }

    /// <summary>A workbench with no read renders its decisions and declared modes, and exports no detail type for its facts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WorkbenchWithoutAReadRendersDecisionsAndModesAndNoDetailType()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.expense-decision",
                "/expenses/{expenseId}/decision",
                "workbench",
                "WorkbenchPage",
                ["use-case/spending.approve-expense", "use-case/spending.refuse-expense"],
                [],
                [],
                ["loading"],
                Workbench: new ScreenContractsRenderer.ScreenWorkbench(
                    null,
                    [
                        new ScreenContractsRenderer.ScreenCommand(
                            "use-case/spending.approve-expense",
                            [new ScreenContractsRenderer.ScreenFormField("expense", "id", true, Identifies: "aggregate/spending.expense")]),
                        new ScreenContractsRenderer.ScreenCommand("use-case/spending.refuse-expense", []),
                    ],
                    [
                        new ScreenContractsRenderer.ScreenMode("match", "Match", ["use-case/spending.approve-expense"]),
                        new ScreenContractsRenderer.ScreenMode("reject", "Reject", ["use-case/spending.refuse-expense"]),
                    ])),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var block = ScreenBlockOf(text, "screen/spending-app.expense-decision");

        Assert.Contains("    workbench: {\n      decisions: [\n", block);
        Assert.Contains("          command: \"use-case/spending.approve-expense\",\n", block);
        Assert.Contains(
            "      modes: [\n"
            + "        { name: \"match\", label: \"Match\", offers: [\"use-case/spending.approve-expense\"] as const },\n"
            + "        { name: \"reject\", label: \"Reject\", offers: [\"use-case/spending.refuse-expense\"] as const },\n"
            + "      ] as const,\n",
            block);
        Assert.DoesNotContain("read: \"use-case", block);
        Assert.DoesNotContain("facts:", block);
        Assert.DoesNotContain("ExpenseDecisionDetail", text);
    }

    /// <summary>RouteParameters and href builders parse SvelteKit [param], [[param]], [param=matcher], [...rest], and {param} syntax, while ignoring empty brackets.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteParametersAndHrefBuildersSupportSvelteKitAndBraceSyntax()
    {
        Assert.Equal(["loanId"], ScreenContractsRenderer.RouteParameters("/loans/[loanId]"));
        Assert.Equal(["loanId"], ScreenContractsRenderer.RouteParameters("/loans/[loanId=uuid]"));
        Assert.Equal(["rest"], ScreenContractsRenderer.RouteParameters("/files/[...rest]"));
        Assert.Equal(["page"], ScreenContractsRenderer.RouteParameters("/loans/[[page]]"));
        Assert.Equal(["rest"], ScreenContractsRenderer.RouteParameters("/docs/[[...rest=path]]"));
        Assert.Equal(["orgId", "loanId", "tab"], ScreenContractsRenderer.RouteParameters("/orgs/{orgId}/loans/[loanId]/[[tab=alpha]]"));
        Assert.Empty(ScreenContractsRenderer.RouteParameters("/broken/[]/[=uuid]/[...]/static"));

        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/library-app.loan-bracket", "/loans/[loanId]", "detail", "DetailPage", [], [], [], []),
            new("screen/library-app.loan-matcher", "/loans/[loanId=uuid]", "detail", "DetailPage", [], [], [], []),
            new("screen/library-app.files-rest", "/files/[...path]", "custom", "PageFrame", [], [], [], []),
            new("screen/library-app.loans-paged", "/loans/[[page]]", "list", "ListPage", [], [], [], []),
            new("screen/library-app.root-paged", "/[[page]]", "list", "ListPage", [], [], [], []),
            new("screen/library-app.mixed", "/orgs/{orgId}/loans/[loanId]", "detail", "DetailPage", [], [], [], []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains(
            "href: (params: { loanId: string | number }): string => `/loans/${params.loanId}`,",
            ScreenBlockOf(text, "screen/library-app.loan-bracket"));
        Assert.Contains(
            "href: (params: { loanId: string | number }): string => `/loans/${params.loanId}`,",
            ScreenBlockOf(text, "screen/library-app.loan-matcher"));
        Assert.Contains(
            "href: (params: { path: string | number }): string => `/files/${params.path}`,",
            ScreenBlockOf(text, "screen/library-app.files-rest"));
        Assert.Contains(
            "href: (params?: { page?: string | number }): string => `/loans${params?.page !== undefined && params.page !== \"\" ? `/${params.page}` : \"\"}`,",
            ScreenBlockOf(text, "screen/library-app.loans-paged"));
        Assert.Contains(
            "href: (params?: { page?: string | number }): string => `${params?.page !== undefined && params.page !== \"\" ? `/${params.page}` : \"/\"}`,",
            ScreenBlockOf(text, "screen/library-app.root-paged"));
        Assert.Contains(
            "href: (params: { orgId: string | number; loanId: string | number }): string => `/orgs/${params.orgId}/loans/${params.loanId}`,",
            ScreenBlockOf(text, "screen/library-app.mixed"));
    }

    /// <summary>Configuring moneyWireAmount switches MoneyValue between string (default) and number wire amounts.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MoneyWireAmountConfiguresMoneyValueAndTemplateValue()
    {
        var defaultText = ScreenContractsRenderer.RenderTypeScript([]);
        var numberText = ScreenContractsRenderer.RenderTypeScript([], moneyWireAmount: "number");

        Assert.Contains("export type MoneyValue = { amount: string; currency: string };", defaultText);
        Assert.Contains("export type MoneyValue = { amount: number; currency: string };", numberText);
        Assert.Contains("export type TemplateValue = string | number | boolean | MoneyValue | null;", numberText);
    }

    /// <summary>Explicit offered operations emit operationId, kind, refusal unions, and queryKey, while inferred offers emit operationId and queryKey when known.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OfferedOperationsEmitOperationIdsRefusalUnionsAndQueryKeys()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.expense-decision",
                "/expenses/{expenseId}/decision",
                "workbench",
                "WorkbenchPage",
                ["use-case/spending.approve-expense", "use-case/spending.read-expense"],
                [],
                [],
                ["loading"],
                Operations:
                [
                    new ScreenContractsRenderer.OfferedOperation(
                        "use-case/spending.read-expense",
                        "ReadExpense",
                        "query",
                        ["spending.expense-not-found"],
                        ["spending", "read-expense"]),
                    new ScreenContractsRenderer.OfferedOperation(
                        "use-case/spending.approve-expense",
                        "ApproveExpense",
                        "command",
                        ["spending.budget-exceeded", "spending.already-approved", "spending.budget-exceeded"]),
                ]),
            new(
                "screen/library-app.empty-ops",
                "/empty-ops",
                "custom",
                "PageFrame",
                ["use-case/lending.read-loan"],
                [],
                [],
                [],
                Operations: []),
            new(
                "screen/library-app.loan-record",
                "/loans/{loanId}",
                "detail",
                "DetailPage",
                ["use-case/lending.read-loan"],
                [],
                [],
                ["loading"],
                Detail: new ScreenContractsRenderer.ScreenDetail("use-case/lending.read-loan", "loanId", [])),
            new(
                "screen/library-app.about",
                "/about",
                "custom",
                "PageFrame",
                [],
                [],
                [],
                []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var decision = ScreenBlockOf(text, "screen/spending-app.expense-decision");
        var loan = ScreenBlockOf(text, "screen/library-app.loan-record");
        var emptyOps = ScreenBlockOf(text, "screen/library-app.empty-ops");
        var about = ScreenBlockOf(text, "screen/library-app.about");

        Assert.Contains("export type RefusalUnionFor<", text);
        Assert.Contains("export type ExpenseDecisionRefusals = RefusalUnionFor<(typeof screens)[\"screen/spending-app.expense-decision\"]>;", text);
        Assert.Contains("export type LoanRecordRefusals = RefusalUnionFor<(typeof screens)[\"screen/library-app.loan-record\"]>;", text);
        Assert.DoesNotContain("EmptyOpsRefusals", text);
        Assert.DoesNotContain("AboutRefusals", text);
        Assert.Contains("    operations: {} as const,", emptyOps);

        Assert.Contains(
            "      \"use-case/spending.approve-expense\": {\n"
            + "        operationId: \"ApproveExpense\",\n"
            + "        kind: \"command\",\n"
            + "        refusals: [\"spending.already-approved\", \"spending.budget-exceeded\"] as const,\n"
            + "      },\n",
            decision);
        Assert.Contains(
            "      \"use-case/spending.read-expense\": {\n"
            + "        operationId: \"ReadExpense\",\n"
            + "        kind: \"query\",\n"
            + "        refusals: [\"spending.expense-not-found\"] as const,\n"
            + "        queryKey: [\"spending\", \"read-expense\"] as const,\n"
            + "      },\n",
            decision);
        Assert.Contains(
            "      \"use-case/lending.read-loan\": {\n"
            + "        operationId: \"ReadLoan\",\n"
            + "        kind: \"query\",\n"
            + "        refusals: [] as const,\n"
            + "        queryKey: [\"lending\", \"read-loan\"] as const,\n"
            + "      },\n",
            loan);
        Assert.Contains("    operations: {} as const,", about);
    }

    /// <summary>When optional shell, transport, offlineCapable, and searchParameters fields are omitted, contracts render safe defaults deterministically.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalMetadataFieldsRenderSafeDefaultsDeterministically()
    {
        var list = new ScreenContractsRenderer.ScreenContract(
            "screen/library-app.loan-list",
            "/loans",
            "list",
            "ListPage",
            [],
            [],
            [],
            ["first-use"]);
        var detail = new ScreenContractsRenderer.ScreenContract(
            "screen/library-app.loan-record",
            "/loans/{loanId}",
            "detail",
            "DetailPage",
            [],
            [],
            [],
            ["loading"]);

        var first = ScreenContractsRenderer.RenderTypeScript([detail, list]);
        var second = ScreenContractsRenderer.RenderTypeScript([list, detail]);
        var listBlock = ScreenBlockOf(first, "screen/library-app.loan-list");

        Assert.Equal(first, second);
        Assert.Contains(
            "    template: \"ListPage\",\n"
            + "    shell: \"ListScreenShell\",\n"
            + "    transport: \"api-client\",\n"
            + "    offlineCapable: false,\n"
            + "    searchParameters: [] as const,\n"
            + "    href:",
            listBlock);
    }

    /// <summary>Generated shell names emit beside template for the list, detail, form, and settings archetypes whatever the shell setting, and for no other archetype.</summary>
    /// <param name="archetype">The screen archetype.</param>
    /// <param name="template">The default template name.</param>
    /// <param name="shellSetting">The raw shell setting on the screen contract.</param>
    /// <param name="expectedShell">The expected emitted shell component name, or null.</param>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Theory]
    [InlineData("list", "ListPage", "generated", "ListScreenShell")]
    [InlineData("detail", "DetailPage", "generated", "DetailScreenShell")]
    [InlineData("form", "FormPage", "generated", "FormScreenShell")]
    [InlineData("settings", "SettingsPage", "generated", "SettingsScreenShell")]
    [InlineData("settings", "SettingsPage", "custom", "SettingsScreenShell")]
    [InlineData("list", "ListPage", "custom", "ListScreenShell")]
    [InlineData("detail", "DetailPage", null, "DetailScreenShell")]
    [InlineData("form", "FormPage", "FormScreenShell", "FormScreenShell")]
    [InlineData("workbench", "WorkbenchPage", "generated", null)]
    [InlineData("report", "ReportPage", "generated", null)]
    [InlineData("wizard", "WizardPage", "generated", null)]
    [InlineData("home", "HomePage", "generated", null)]
    [InlineData("landing", "LandingPage", "generated", null)]
    [InlineData("auth", "AuthPage", "generated", null)]
    [InlineData("custom", "PageFrame", "generated", null)]
    [InlineData("", "PageFrame", "generated", null)]
    public void ShellEmitsForCrudArchetypesRegardlessOfShellSetting(
        string archetype,
        string template,
        string? shellSetting,
        string? expectedShell)
    {
        Assert.Equal(expectedShell, ScreenContractsRenderer.ShellComponentOf(archetype, shellSetting));

        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.target",
                "/target",
                archetype,
                template,
                [],
                [],
                [],
                [],
                Shell: shellSetting),
        };

        var block = ScreenBlockOf(ScreenContractsRenderer.RenderTypeScript(screens), "screen/spending-app.target");
        var expectedLine = expectedShell is null
            ? $"    template: \"{template}\",\n    shell: null,\n"
            : $"    template: \"{template}\",\n    shell: \"{expectedShell}\",\n";

        Assert.Contains(expectedLine, block);
    }

    /// <summary>Transport emits server-session when specified and defaults to api-client; offlineCapable emits true or false.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TransportAndOfflineCapableRenderExplicitAndFallbackValues()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.bff-offline",
                "/offline",
                "form",
                "FormPage",
                [],
                [],
                [],
                [],
                Transport: "server-session",
                OfflineCapable: true),
            new(
                "screen/spending-app.standard",
                "/standard",
                "list",
                "ListPage",
                [],
                [],
                [],
                [],
                Transport: "api-client",
                OfflineCapable: false),
            new(
                "screen/spending-app.unknown-transport",
                "/unknown",
                "detail",
                "DetailPage",
                [],
                [],
                [],
                [],
                Transport: "websocket"),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var bff = ScreenBlockOf(text, "screen/spending-app.bff-offline");
        var standard = ScreenBlockOf(text, "screen/spending-app.standard");
        var unknown = ScreenBlockOf(text, "screen/spending-app.unknown-transport");

        Assert.Contains("    transport: \"server-session\",\n    offlineCapable: true,\n", bff);
        Assert.Contains("    transport: \"api-client\",\n    offlineCapable: false,\n", standard);
        Assert.Contains("    transport: \"api-client\",\n    offlineCapable: false,\n", unknown);
    }

    /// <summary>Typed searchParameters render string, integer, boolean, and choice descriptors in record order, ignoring stray choices on non-choice parameters.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SearchParametersRenderAllSupportedTypesAndIgnoreStrayChoices()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/spending-app.expense-list",
                "/expenses",
                "list",
                "ListPage",
                [],
                [],
                [],
                ["first-use"],
                SearchParameters:
                [
                    new ScreenContractsRenderer.ScreenSearchParameter("q", "string", Choices: ["ignored"]),
                    new ScreenContractsRenderer.ScreenSearchParameter("page", "integer", Default: "1"),
                    new ScreenContractsRenderer.ScreenSearchParameter("includeArchived", "boolean", Default: "false"),
                    new ScreenContractsRenderer.ScreenSearchParameter(
                        "status",
                        "choice",
                        Choices: ["Submitted", "Approved"],
                        Default: "Submitted"),
                ]),
            new(
                "screen/spending-app.empty-params",
                "/empty-params",
                "list",
                "ListPage",
                [],
                [],
                [],
                [],
                SearchParameters: []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);
        var expenses = ScreenBlockOf(text, "screen/spending-app.expense-list");
        var emptyParams = ScreenBlockOf(text, "screen/spending-app.empty-params");

        Assert.Contains(
            "    searchParameters: [\n"
            + "      { name: \"q\", type: \"string\" },\n"
            + "      { name: \"page\", type: \"integer\", default: \"1\" },\n"
            + "      { name: \"includeArchived\", type: \"boolean\", default: \"false\" },\n"
            + "      { name: \"status\", type: \"choice\", choices: [\"Submitted\", \"Approved\"], default: \"Submitted\" },\n"
            + "    ] as const,\n",
            expenses);
        Assert.DoesNotContain("ignored", expenses);
        Assert.Contains("    searchParameters: [] as const,\n", emptyParams);
    }

    /// <summary>The split render emits the thin barrel, the shared module, and one module per screen holding its contract object and named aliases.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SplitRenderEmitsBarrelSharedAndPerScreenModules()
    {
        var formats = new ScreenContractsRenderer.EntryPointFormats(
            "code-and-the-currency-s-own-decimals",
            "one-form-per-table-with-the-zone-stated-once");
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.loan-list",
                "/loans",
                "list",
                "ListPage",
                ["use-case/lending.list-loans"],
                [],
                [],
                ["first-use"],
                [new ScreenContractsRenderer.ScreenColumn("loanId", "id"), new ScreenContractsRenderer.ScreenColumn("amount", "money")],
                new ScreenContractsRenderer.ScreenList(
                    [new ScreenContractsRenderer.ScreenFilter("state", ["Active", "Returned"])],
                    "loanId",
                    null,
                    25)),
            new(
                "screen/library-app.loan-record",
                "/loans/{loanId}",
                "detail",
                "DetailPage",
                ["use-case/lending.read-loan"],
                [],
                [],
                ["loading"],
                Detail: new ScreenContractsRenderer.ScreenDetail(
                    "use-case/lending.read-loan",
                    "loanId",
                    [new ScreenContractsRenderer.ScreenFact("loanId", "id"), new ScreenContractsRenderer.ScreenFact("dueDate", "date")])),
        };

        var files = ScreenContractsRenderer.RenderFiles(screens, formats);

        Assert.Equal(
            [
                "screen-contracts.generated.ts",
                "screen-contracts/shared.generated.ts",
                "screen-contracts/library-app-loan-list.generated.ts",
                "screen-contracts/library-app-loan-record.generated.ts",
            ],
            files.Select(file => file.RelativePath).ToList());
        var barrel = files[0].Content;
        Assert.Contains("import { libraryAppLoanListContract } from \"./screen-contracts/library-app-loan-list.generated\";", barrel);
        Assert.Contains("export { entryPointFormats } from \"./screen-contracts/shared.generated\";", barrel);
        Assert.Contains("export type { ColumnValue, FilterFor, MoneyValue, RefusalUnionFor, RowFor, ScreenContract, ScreenId, TemplateValue } from \"./screen-contracts/shared.generated\";", barrel);
        Assert.Contains("export const screens = {", barrel);
        Assert.Contains("  \"screen/library-app.loan-list\": libraryAppLoanListContract,", barrel);
        Assert.Contains("  \"screen/library-app.loan-record\": libraryAppLoanRecordContract,", barrel);
        Assert.Contains("export type { LoanListRow, LoanListFilter, LoanListRefusals } from \"./screen-contracts/library-app-loan-list.generated\";", barrel);
        Assert.Contains("export type { LoanRecordDetail, LoanRecordRefusals } from \"./screen-contracts/library-app-loan-record.generated\";", barrel);
        Assert.DoesNotContain("href:", barrel);
        Assert.DoesNotContain("= RowFor<", barrel);

        var shared = files[1].Content;
        Assert.Contains("import type { screens } from \"../screen-contracts.generated\";", shared);
        Assert.Contains(
            "export const entryPointFormats = {\n"
            + "  money: \"code-and-the-currency-s-own-decimals\",\n"
            + "  moment: \"one-form-per-table-with-the-zone-stated-once\",\n"
            + "} as const;",
            shared);
        Assert.Contains("export type ScreenId = keyof typeof screens;", shared);
        Assert.Contains("export type MoneyValue = { amount: string; currency: string };", shared);
        Assert.DoesNotContain("href:", shared);

        var listModule = files[2].Content;
        Assert.Contains("import type { FilterFor, RefusalUnionFor, RowFor } from \"./shared.generated\";", listModule);
        Assert.Contains("export const libraryAppLoanListContract = {", listModule);
        Assert.Contains("  id: \"screen/library-app.loan-list\",", listModule);
        Assert.Contains("  href: (): string => \"/loans\",", listModule);
        Assert.Contains("export type LoanListRow = RowFor<typeof libraryAppLoanListContract>;", listModule);
        Assert.Contains("export type LoanListFilter = FilterFor<typeof libraryAppLoanListContract>;", listModule);
        Assert.DoesNotContain("loan-record", listModule);

        var detailModule = files[3].Content;
        Assert.Contains("import type { RefusalUnionFor, TemplateValue } from \"./shared.generated\";", detailModule);
        Assert.Contains("export const libraryAppLoanRecordContract = {", detailModule);
        Assert.Contains("export type LoanRecordDetail = Record<typeof libraryAppLoanRecordContract[\"detail\"][\"facts\"][number][\"name\"], TemplateValue>;", detailModule);
        Assert.DoesNotContain("LoanListRow", detailModule);
    }

    /// <summary>The split render is deterministic, distinct modules take distinct files for a repeated screen name, and an empty screen set renders only the barrel and the shared module.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SplitRenderIsDeterministicAndHandlesEmptyAndRepeatedNames()
    {
        var first = new ScreenContractsRenderer.ScreenContract(
            "screen/library-app.expense-list",
            "/expenses",
            "list",
            "ListPage",
            [],
            [],
            [],
            [],
            [new ScreenContractsRenderer.ScreenColumn("expenseId", "id")]);
        var second = new ScreenContractsRenderer.ScreenContract(
            "screen/other-app.expense-list",
            "/other-expenses",
            "list",
            "ListPage",
            [],
            [],
            [],
            [],
            [new ScreenContractsRenderer.ScreenColumn("expenseId", "id")]);
        var screens = new List<ScreenContractsRenderer.ScreenContract> { second, first };

        var files = ScreenContractsRenderer.RenderFiles(screens);
        var again = ScreenContractsRenderer.RenderFiles([first, second]);

        Assert.Equal(files.Select(file => file.RelativePath).ToList(), again.Select(file => file.RelativePath).ToList());
        Assert.All(files, (file, index) => Assert.Equal(file.Content, again[index].Content));
        Assert.Equal(4, files.Count);
        Assert.Contains("export type { ExpenseListRow } from \"./screen-contracts/library-app-expense-list.generated\";", files[0].Content);
        Assert.Contains("export type { ExpenseListRow2 } from \"./screen-contracts/other-app-expense-list.generated\";", files[0].Content);
        Assert.DoesNotContain("entryPointFormats", files[0].Content);
        Assert.DoesNotContain("entryPointFormats", files[1].Content);

        var empty = ScreenContractsRenderer.RenderFiles([]);
        Assert.Equal(2, empty.Count);
        Assert.Equal("screen-contracts.generated.ts", empty[0].RelativePath);
        Assert.Equal("screen-contracts/shared.generated.ts", empty[1].RelativePath);
        Assert.Contains("export const screens = {", empty[0].Content);
        Assert.DoesNotContain("import {", empty[0].Content);
    }

    /// <summary>Every split screen contract file opens with the standardized trace marker of each screen it carries: the barrel and the shared module carry one marker per screen, each per-screen module carries only its own screen marker, and the combined render carries every screen marker.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EveryScreenContractFileCarriesItsImplementsTraceMarkers()
    {
        var formats = new ScreenContractsRenderer.EntryPointFormats(
            "code-and-the-currency-s-own-decimals",
            "one-form-per-table-with-the-zone-stated-once");
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.loan-record",
                "/loans/{loanId}",
                "detail",
                "DetailPage",
                ["use-case/lending.read-loan"],
                [],
                [],
                ["loading"],
                Detail: new ScreenContractsRenderer.ScreenDetail(
                    "use-case/lending.read-loan",
                    "loanId",
                    [new ScreenContractsRenderer.ScreenFact("loanId", "id")])),
            new(
                "screen/library-app.loan-list",
                "/loans",
                "list",
                "ListPage",
                ["use-case/lending.list-loans"],
                [],
                [],
                ["first-use"],
                [new ScreenContractsRenderer.ScreenColumn("loanId", "id")]),
        };

        var files = ScreenContractsRenderer.RenderFiles(screens, formats);

        Assert.All(files, file => Assert.Contains("/** @implements screen/library-app.", file.Content));
        var barrel = files[0].Content;
        Assert.Contains("/** @implements screen/library-app.loan-list */", barrel);
        Assert.Contains("/** @implements screen/library-app.loan-record */", barrel);
        Assert.True(
            barrel.StartsWith(
                "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n/** @implements screen/library-app.loan-list */\n",
                StringComparison.Ordinal),
            "The barrel opens with the header and the first screen trace marker in contract order.");
        var shared = files[1].Content;
        Assert.Contains("/** @implements screen/library-app.loan-list */", shared);
        Assert.Contains("/** @implements screen/library-app.loan-record */", shared);
        var listModule = files[2].Content;
        Assert.Contains("/** @implements screen/library-app.loan-list */", listModule);
        Assert.DoesNotContain("/** @implements screen/library-app.loan-record */", listModule);
        var detailModule = files[3].Content;
        Assert.Contains("/** @implements screen/library-app.loan-record */", detailModule);
        Assert.DoesNotContain("/** @implements screen/library-app.loan-list */", detailModule);

        var combined = ScreenContractsRenderer.RenderTypeScript(screens, formats);
        Assert.Contains("/** @implements screen/library-app.loan-list */", combined);
        Assert.Contains("/** @implements screen/library-app.loan-record */", combined);
    }

    /// <summary>A screen contract file that covers no screen carries the single fallback trace marker instead of a screen marker.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScreenContractFilesWithoutScreensCarryTheFallbackTraceMarker()
    {
        var files = ScreenContractsRenderer.RenderFiles([]);

        Assert.All(files, file => Assert.Contains("/** @implements litespec/core/model#sync-record-determined-code-from-the-records */", file.Content));

        var combined = ScreenContractsRenderer.RenderTypeScript([]);
        Assert.Contains("/** @implements litespec/core/model#sync-record-determined-code-from-the-records */", combined);
    }

    /// <summary>Every split browser harness module opens with the standardized trace marker of each scenario it carries, and the combined render carries every scenario marker.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void EveryBrowserHarnessFileCarriesItsProvesTraceMarkers()
    {
        var operations = new List<ScenarioBrowserHarnessRenderer.ScenarioOperation>
        {
            new(
                "scenario/borrow-copy.copy-unavailable",
                "use-case/lending.borrow-copy",
                "POST",
                "/api/lending/borrow-copy",
                "screen/library-app.borrow-copy",
                [new ScenarioBrowserHarnessRenderer.ScenarioRefusal("lending.copy-not-available", 409)],
                "lending.copy-not-available",
                409),
            new(
                "scenario/return-copy.return-recorded",
                "use-case/lending.return-copy",
                "POST",
                "/api/lending/return-copy",
                "screen/library-app.return-copy",
                [],
                "",
                null),
        };

        var files = ScenarioBrowserHarnessRenderer.RenderFiles(operations);

        Assert.Equal(5, files.Count);
        Assert.All(files, file => Assert.Contains("/** @proves scenario/borrow-copy.copy-unavailable */", file.Content));
        Assert.All(files, file => Assert.Contains("/** @proves scenario/return-copy.return-recorded */", file.Content));
        var barrel = files.Single(file => file.FileName == "scenarios.generated.ts").Content;
        Assert.True(
            barrel.StartsWith(
                "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n// Auto-generated by litespec sync. Do not edit.\n/** @proves scenario/borrow-copy.copy-unavailable */\n",
                StringComparison.Ordinal),
            "The barrel opens with the header lines and the first scenario trace marker in scenario identifier order.");
        var fixtures = files.Single(file => file.FileName == "fixtures.generated.ts").Content;
        Assert.Contains("export const borrowCopyUnavailableScenarioTest = createLiteSpecScenarioFixture(\"scenario/borrow-copy.copy-unavailable\");", fixtures);
        Assert.DoesNotContain("borrowCopyCopyUnavailable", fixtures);

        var combined = ScenarioBrowserHarnessRenderer.RenderTypeScript(operations);
        Assert.Contains("/** @proves scenario/borrow-copy.copy-unavailable */", combined);
        Assert.Contains("/** @proves scenario/return-copy.return-recorded */", combined);
    }

    /// <summary>A browser harness module that covers no scenario carries the single fallback trace marker instead of a scenario marker.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void BrowserHarnessFilesWithoutOperationsCarryTheFallbackTraceMarker()
    {
        var files = ScenarioBrowserHarnessRenderer.RenderFiles([]);

        Assert.All(files, file => Assert.Contains("/** @proves litespec/quality/testing#prove-each-scenario-through-the-public-boundary */", file.Content));

        var combined = ScenarioBrowserHarnessRenderer.RenderTypeScript([]);
        Assert.Contains("/** @proves litespec/quality/testing#prove-each-scenario-through-the-public-boundary */", combined);
    }

    /// <summary>The split screen contract modules and barrel compile clean under strict TypeScript with noUncheckedIndexedAccess.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SplitRenderCompilesCleanUnderStrictTypeScript()
    {
        var formats = new ScreenContractsRenderer.EntryPointFormats(
            "code-and-the-currency-s-own-decimals",
            "one-form-per-table-with-the-zone-stated-once");
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.loan-list",
                "/loans",
                "list",
                "ListPage",
                ["use-case/lending.list-loans"],
                [],
                [],
                ["first-use"],
                [new ScreenContractsRenderer.ScreenColumn("loanId", "id"), new ScreenContractsRenderer.ScreenColumn("amount", "money")],
                new ScreenContractsRenderer.ScreenList([], "loanId", null, 25)),
            new(
                "screen/library-app.loan-record",
                "/loans/{loanId}",
                "detail",
                "DetailPage",
                ["use-case/lending.read-loan"],
                [],
                [],
                ["loading"],
                Detail: new ScreenContractsRenderer.ScreenDetail(
                    "use-case/lending.read-loan",
                    "loanId",
                    [new ScreenContractsRenderer.ScreenFact("loanId", "id")])),
        };
        var files = ScreenContractsRenderer.RenderFiles(screens, formats);
        using var temp = TestCli.Temp("frontend-strict-ts");

        foreach (var file in files)
        {
            var target = Path.Combine(temp.Path, "app", file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, file.Content);
        }

        var consumer = Path.Combine(temp.Path, "consumer.ts");
        File.WriteAllText(
            consumer,
            "import { entryPointFormats, screens } from \"./app/screen-contracts.generated.ts\";\n"
            + "import type { LoanListRow, LoanRecordDetail, ScreenContract, ScreenId } from \"./app/screen-contracts.generated.ts\";\n"
            + "const id: ScreenId = \"screen/library-app.loan-list\";\n"
            + "const contract: ScreenContract = screens[id];\n"
            + "const route: string = screens[\"screen/library-app.loan-list\"].route;\n"
            + "const money: string = entryPointFormats.money;\n"
            + "const row: LoanListRow = { loanId: \"loan-1\", amount: { amount: \"12.50\", currency: \"EUR\" } };\n"
            + "const detail: LoanRecordDetail = { loanId: \"loan-1\" };\n"
            + "export { contract, detail, money, route, row };\n");
        var (exitCode, output) = RunStrictTypeScript(consumer);

        Assert.True(exitCode == 0, $"tsc failed (exit {exitCode}): {output}");
    }

    /// <summary>Runs the TypeScript compiler in strict mode with noUncheckedIndexedAccess over the entry file.</summary>
    /// <param name="entry">The entry file the compiler checks.</param>
    /// <returns>The exit code and the combined compiler output.</returns>
    private static (int ExitCode, string Output) RunStrictTypeScript(string entry)
    {
        var candidates = new[]
        {
            Path.Combine(TestCli.Repository, "apps", "registry", "node_modules", "typescript", "bin", "tsc"),
            Path.Combine(TestCli.Repository, "apps", "cli", "book", "node_modules", "typescript", "bin", "tsc"),
        };
        var tscPath = candidates.FirstOrDefault(File.Exists);

        Assert.True(
            tscPath is not null,
            $"TypeScript compiler not found; expected one of: {string.Join(", ", candidates)}. Restore the registry or book node_modules to run this test.");
        var psi = new ProcessStartInfo("node")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add(tscPath!);
        psi.ArgumentList.Add("--noEmit");
        psi.ArgumentList.Add("--strict");
        psi.ArgumentList.Add("--noUncheckedIndexedAccess");
        psi.ArgumentList.Add("--target");
        psi.ArgumentList.Add("es2022");
        psi.ArgumentList.Add("--lib");
        psi.ArgumentList.Add("es2022,dom");
        psi.ArgumentList.Add("--module");
        psi.ArgumentList.Add("esnext");
        psi.ArgumentList.Add("--moduleResolution");
        psi.ArgumentList.Add("bundler");
        psi.ArgumentList.Add("--allowImportingTsExtensions");
        psi.ArgumentList.Add(entry);
        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        return (process.ExitCode, stderr + stdout);
    }

    /// <summary>The text of one screen's object in rendered contracts, from its key to its closing line.</summary>
    /// <param name="text">The rendered contracts file.</param>
    /// <param name="screenId">The screen record id.</param>
    /// <returns>The screen's block.</returns>
    private static string ScreenBlockOf(string text, string screenId)
    {
        var start = text.IndexOf($"  \"{screenId}\": {{", StringComparison.Ordinal);
        Assert.True(start >= 0, $"The contracts hold no screen '{screenId}'.");
        var end = text.IndexOf("\n  },\n", start, StringComparison.Ordinal);
        return text[start..end];
    }

    private static int CountOf(string text, string value) =>
        (text.Length - text.Replace(value, "", StringComparison.Ordinal).Length) / value.Length;
}
