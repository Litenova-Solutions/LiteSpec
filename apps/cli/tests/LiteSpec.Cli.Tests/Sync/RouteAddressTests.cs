using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Sync.Screens;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> fills route parameters from the current page and supplies identifier inputs from them.</summary>
public sealed class RouteAddressTests
{
    /// <summary>A parameterised cancel target on a parameterised route renders a template string reading the page parameters.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ParametrisedCancelTargetReadsPageParams()
    {
        var screen = Slots(
            route: "/expenses/{expenseId}/erasure",
            cancelHref: "/expenses/{expenseId}",
            inputs:
            [
                new ScreenSlotLookup.SlotCommandInput("expense", false, "expenseId"),
            ],
            sections: [new ScreenSlotLookup.SlotSection("Expense", ["expense"])]);

        var rendered = FormPageRouteRenderer.Render(screen, FormPageType(), Frontend());

        Assert.Contains("`/expenses/${page.params.expenseId}`", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("page.params.expenseId", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("import { page } from \"$app/state\";", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("{expenseId}", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("cancelTo={{ label: screen.cancelTo, href: `/expenses/${page.params.expenseId}` }}", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("await goto(resolve(\"/expenses/[expenseId]\", { expenseId: page.params.expenseId ?? \"\" }));", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A row address parameter reads the row field that names it with its identifier suffix, and a parameter named exactly keeps its own field.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RowAddressParameterReadsItsIdentifierField()
    {
        Assert.Equal("statementId", ScreenSlotLookup.RowFieldOf("statement", ["bankLine"], ["statementId", "bankLine"]));
        Assert.Equal("bankLine", ScreenSlotLookup.RowFieldOf("bankLine", ["bankLine"], ["statementId", "bankLine"]));
        Assert.Equal("expense", ScreenSlotLookup.RowFieldOf("expenseId", [], ["expense"]));
        Assert.Equal("bankLine", ScreenSlotLookup.RowFieldOf("period", ["bankLine"], ["bankLine"]));
    }

    /// <summary>A cancel target needing a parameter the current route lacks fails loudly naming the screen, the target and the parameter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CancelTargetNeedingMissingParameterFailsLoud()
    {
        var screen = Slots(
            route: "/expenses/new",
            cancelHref: "/expenses/{expenseId}");

        var failure = Assert.Throws<InvalidOperationException>(
            () => FormPageRouteRenderer.Render(screen, FormPageType(), Frontend()));

        Assert.Contains("screen/claimwick-app.expense-erasure", failure.Message, StringComparison.Ordinal);
        Assert.Contains("/expenses/{expenseId}", failure.Message, StringComparison.Ordinal);
        Assert.Contains("expenseId", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>An identifier input matching the route parameter with or without its suffix reads the page, while other inputs stay typed.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteParameterSuppliesMatchingIdentifierInputs()
    {
        Assert.Equal("expenseId", ScreenSlotLookup.SuppliedParamOf("expenseId", ["expenseId"]));
        Assert.Equal("expenseId", ScreenSlotLookup.SuppliedParamOf("expense", ["expenseId"]));
        Assert.Equal("EXPENSEID", ScreenSlotLookup.SuppliedParamOf("Expense", ["EXPENSEID"]));
        Assert.Null(ScreenSlotLookup.SuppliedParamOf("amount", ["expenseId"]));

        var screen = Slots(
            route: "/expenses/{expenseId}/erasure",
            cancelHref: "/expenses/{expenseId}",
            inputs:
            [
                new ScreenSlotLookup.SlotCommandInput("expenseId", false, "expenseId"),
                new ScreenSlotLookup.SlotCommandInput("expense", false, "expenseId"),
                new ScreenSlotLookup.SlotCommandInput("amount", false),
            ],
            sections: [new ScreenSlotLookup.SlotSection("Expense", ["expense", "expenseId", "amount"])]);

        var rendered = FormPageRouteRenderer.Render(screen, FormPageType(), Frontend());

        Assert.Contains("expenseId: page.params.expenseId", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("expense: page.params.expenseId", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("id: \"expense\"", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("id: \"expenseId\"", rendered.Svelte, StringComparison.Ordinal);
        Assert.Contains("id: \"amount\"", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>The FormPage definition the renderer reads, with the regions the route fills.</summary>
    /// <returns>The page type definition.</returns>
    static PageTypeDefinition FormPageType() =>
        new(
            "FormPage", true, true, "form", 6, "How do I create or change this one item?",
            [
                new("command", "command", true, null, null, null, null, null, []),
                new("load", "detailQuery", false, null, null, null, null, null, []),
                new("sections", "fieldGroups", true, null, null, 6, "command", null, []),
                new("lines", "lines", false, null, null, null, "command", null, []),
                new("variants", "variants", false, null, 3, null, null, null, []),
                new("cancelTo", "screen", true, null, null, null, null, null, []),
            ],
            null);

    /// <summary>One frontend the renderer reads, rooted at the working directory.</summary>
    /// <returns>The frontend paths.</returns>
    static FrontendInfo Frontend() =>
        new("web", ".", "src/routes", "src/lib/modules", "src/lib/app");

    /// <summary>One form screen the renderer reads, with a parameterised route and cancel target.</summary>
    /// <param name="route">The screen route.</param>
    /// <param name="cancelHref">The cancel target route.</param>
    /// <param name="inputs">The command inputs the submit sends.</param>
    /// <param name="sections">The slot sections.</param>
    /// <returns>The resolved slot values.</returns>
    static FormSlots Slots(
        string route,
        string cancelHref,
        IReadOnlyList<ScreenSlotLookup.SlotCommandInput>? inputs = null,
        IReadOnlyList<ScreenSlotLookup.SlotSection>? sections = null) =>
        new(
            "screen/claimwick-app.expense-erasure",
            "expense-erasure",
            route,
            "",
            "",
            "spending",
            "erasePersonalDataCommand",
            sections ?? [new ScreenSlotLookup.SlotSection("Expense", ["amount"])],
            null,
            [],
            inputs ?? [new ScreenSlotLookup.SlotCommandInput("amount", false)],
            cancelHref,
            new Dictionary<string, string>(StringComparer.Ordinal),
            []);
}
