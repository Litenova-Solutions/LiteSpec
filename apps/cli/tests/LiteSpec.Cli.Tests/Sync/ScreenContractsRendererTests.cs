using LiteSpec.Cli.Sync;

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
                ["use-case/lending.list-loans"],
                ["permission/read-loans"],
                [new ScreenContractsRenderer.LeadsToTarget("screen/library-app.loan-review", "/loans/{loanId}/review")],
                ["loading", "error"]),
            new(
                "screen/library-app.loan-list",
                "/loans",
                "list",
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
            new("screen/library-app.loan-list", "/loans", "list", [], [], [], ["first-use", "no-results", "error"]),
            new("screen/library-app.start", "/", "landing", [], [], [], []),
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
            "screen/claimwick-app.expense-record",
            25);
        var withoutTarget = new ScreenContractsRenderer.ScreenList([], "expenseId", null, 10);
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/claimwick-app.expense-list", "/expenses", "list", [], [], [], ["first-use"], [], list),
            new("screen/library-app.loan-list", "/loans", "list", [], [], [], ["first-use"], [], withoutTarget),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains(
            "    list: {\n"
            + "      filters: [\n"
            + "        { name: \"state\", choices: [\"Submitted\", \"Approved\"] as const },\n"
            + "      ] as const,\n"
            + "      identity: \"expenseId\",\n"
            + "      rowOpens: \"screen/claimwick-app.expense-record\",\n"
            + "      defaultLimit: 25,\n"
            + "    } as const,",
            text);
        Assert.Contains(
            "      filters: [] as const,\n"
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
            new("screen/library-app.check-in-list", "/check-ins", "list", [], [], [], ["first-use"], [], unpaged),
            new("screen/claimwick-app.expense-list", "/expenses", "list", [], [], [], ["first-use"], [], paged),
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
            new("screen/claimwick-app.home", "/", "home", [], [], [], ["empty"]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.DoesNotContain("list: {", text);
        Assert.DoesNotContain("columns:", text);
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
            new("screen/claimwick-app.expense-list", "/expenses", "list", [], [], [], ["first-use"], columns),
            new("screen/claimwick-app.home", "/", "home", [], [], [], ["loading"]),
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
        Assert.Equal(1, text.Split("columns:").Length - 1);
    }

    /// <summary>A list query that returns no fields renders an empty columns array, distinct from no list query.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AListWithNoColumnsRendersAnEmptyArray()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new("screen/library-app.loan-list", "/loans", "list", [], [], [], ["first-use"], []),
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
}
