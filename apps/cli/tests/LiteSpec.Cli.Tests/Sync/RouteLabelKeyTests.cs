using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Scaffold.Screens;
using LiteSpec.Cli.Sync.Screens;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves generated routes read every label through the dictionary with no key that is both a leaf and a parent.</summary>
public sealed partial class RouteLabelKeyTests
{
    /// <summary>Every generated renderer reads its labels through the dictionary with leaf keys and no literal title.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EveryRendererKeysObeyTheLeafRule()
    {
        var form = FormPageRouteRenderer.Render(FormScreen(), FormPageType(), Frontend());
        var settings = SettingsPageRouteRenderer.Render(SettingsScreen(withRowHref: true), SettingsType(), Frontend());
        var home = HomePageRouteRenderer.Render(HomeScreen(), HomePageType(), Frontend());
        var list = ListPageRouteRenderer.Render(ListScreen(), ListPageType(), Frontend());
        var record = RecordPageRouteRenderer.Render(RecordScreen(), RecordPageType(), Frontend());

        var rendered = new[] { form.Svelte, settings.Svelte, home.Svelte, list.Svelte, record.Svelte };

        var keys = rendered.SelectMany(CollectKeys).Distinct(StringComparer.Ordinal).ToList();

        Assert.NotEmpty(keys);

        foreach (var svelte in rendered)
        {
            AssertNoLiteralLabel(svelte);
        }

        AssertNoPrefixCollision(keys);
        Assert.Contains("screen.sections.trip.title", keys, StringComparer.Ordinal);
        Assert.Contains("screen.groups.workspace.identity.title", keys, StringComparer.Ordinal);
        Assert.Contains("screen.views.all", keys, StringComparer.Ordinal);
        Assert.Contains("screen.modes[\"Submitted\"].label", keys, StringComparer.Ordinal);
    }

    /// <summary>Every starting route reads its labels through the dictionary with leaf keys and no literal title.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EveryStartingRouteKeysObeyTheLeafRule()
    {
        var work = WorkPageStartingRoute.RenderPage(WorkScreen());
        var wizard = WizardPageStartingRoute.RenderPage(WizardScreen());
        var report = ReportPageStartingRoute.RenderPage(ReportScreen());
        var auth = AuthPageStartingRoute.RenderPage(AuthScreen());
        var outcome = OutcomePageStartingRoute.RenderPage(OutcomeScreen());
        var landing = LandingPageStartingRoute.RenderPage(LandingScreen());

        var rendered = new[] { work, wizard, report, auth, outcome, landing };
        var keys = rendered.SelectMany(CollectKeys).Distinct(StringComparer.Ordinal).ToList();

        Assert.NotEmpty(keys);

        foreach (var svelte in rendered)
        {
            AssertNoLiteralLabel(svelte);
        }

        AssertNoPrefixCollision(keys);
        Assert.Contains("screen.context.borrower.title", keys, StringComparer.Ordinal);
        Assert.Contains("screen.steps.borrower.borrower.title", keys, StringComparer.Ordinal);
    }

    /// <summary>A section whose fields the route parameters supply leaves no section entry in the route.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FullySuppliedSectionIsOmitted()
    {
        var rendered = FormPageRouteRenderer.Render(FormScreen(), FormPageType(), Frontend());

        Assert.Contains("screen.sections.trip.title", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("screen.sections.expense.title", rendered.Svelte, StringComparison.Ordinal);
        Assert.DoesNotContain("screen.sections.expense.expense", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A settings columns group without a row target renders plain rows with no row address.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SettingsColumnsWithoutRowOpensOmitsRowHref()
    {
        var rendered = SettingsPageRouteRenderer.Render(SettingsScreen(withRowHref: false), SettingsType(), Frontend());

        Assert.DoesNotContain("rowHref", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>A settings columns group with a row target renders the row address from its row target.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SettingsColumnsWithRowOpensRendersRowAddress()
    {
        var rendered = SettingsPageRouteRenderer.Render(SettingsScreen(withRowHref: true), SettingsType(), Frontend());

        Assert.Contains("rowHref: (row) => `/policies/${row.policyId}`,", rendered.Svelte, StringComparison.Ordinal);
    }

    /// <summary>Every dictionary key the rendered text reads through the screen value.</summary>
    /// <param name="text">The rendered route text.</param>
    /// <returns>The screen keys in read order without repeats.</returns>
    static List<string> CollectKeys(string text)
    {
        var keys = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match match in ScreenKey().Matches(text))
        {
            if (seen.Add(match.Value))
            {
                keys.Add(match.Value);
            }
        }

        return keys;
    }

    /// <summary>Asserts that no label, title or toLabel reaches the route as a string literal.</summary>
    /// <param name="svelte">The rendered page file.</param>
    static void AssertNoLiteralLabel(string svelte)
    {
        foreach (var line in svelte.Split('\n'))
        {
            var trimmed = line.Trim();

            if (trimmed.StartsWith("key:", StringComparison.Ordinal)
                || trimmed.StartsWith("value:", StringComparison.Ordinal)
                || trimmed.StartsWith("id:", StringComparison.Ordinal)
                || trimmed.StartsWith("href:", StringComparison.Ordinal)
                || trimmed.StartsWith("rowKey:", StringComparison.Ordinal)
                || trimmed.StartsWith("rowHref:", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.DoesNotContain("label: \"", line, StringComparison.Ordinal);
            Assert.DoesNotContain("title: \"", line, StringComparison.Ordinal);
            Assert.DoesNotContain("toLabel: \"", line, StringComparison.Ordinal);
        }
    }

    /// <summary>Asserts that no collected key is both a leaf and the parent of another key.</summary>
    /// <param name="keys">The collected screen keys.</param>
    static void AssertNoPrefixCollision(IReadOnlyList<string> keys)
    {
        foreach (var first in keys)
        {
            foreach (var second in keys)
            {
                if (first == second)
                {
                    continue;
                }

                if (second.StartsWith(first, StringComparison.Ordinal)
                    && second.Length > first.Length
                    && (second[first.Length] == '.' || second[first.Length] == '['))
                {
                    Assert.Fail($"Key '{first}' is both a leaf and the parent of '{second}'.");
                }
            }
        }
    }

    /// <summary>One form screen with an erasure section the route supplies and a trip section the reader types.</summary>
    /// <returns>The resolved slot values.</returns>
    static FormSlots FormScreen() =>
        new(
            "screen/claimwick-app.expense-erasure",
            "expense-erasure",
            "/expenses/{expenseId}/erasure",
            "",
            "",
            "spending",
            "erasePersonalDataCommand",
            [
                new ScreenSlotLookup.SlotSection("Expense", ["expense"]),
                new ScreenSlotLookup.SlotSection("Trip", ["amount"]),
            ],
            null,
            [],
            [
                new ScreenSlotLookup.SlotCommandInput("expense", false, "expenseId"),
                new ScreenSlotLookup.SlotCommandInput("amount", false),
            ],
            "/expenses/{expenseId}",
            new Dictionary<string, string>(StringComparer.Ordinal),
            []);

    /// <summary>One settings screen with a fields group holding two field groups and one columns group.</summary>
    /// <param name="withRowHref">Whether the columns group names a row target.</param>
    /// <returns>The resolved slot values.</returns>
    static SettingsSlots SettingsScreen(bool withRowHref) =>
        new(
            "screen/claimwick-app.organization-settings",
            "organization-settings",
            "/settings/organization",
            "organization",
            [
                new SettingsSlots.SlotFacet("organization", "/settings/organization", true),
            ],
            [
                new SettingsSlots.SlotGroup(
                    "workspace",
                    "spending",
                    "readOrganizationQueryOptions",
                    "workspace",
                    "ReadOrganizationRow",
                    "toReadOrganizationRows",
                    "Policies",
                    false,
                    null,
                    "",
                    "",
                    [],
                    [
                        new ScreenSlotLookup.SlotFieldGroup("Identity", [new ScreenSlotLookup.SlotField("orgName", null)]),
                        new ScreenSlotLookup.SlotFieldGroup("Billing", [new ScreenSlotLookup.SlotField("plan", null)]),
                    ],
                    [],
                    "policyId",
                    null),
                new SettingsSlots.SlotGroup(
                    "approvalThresholds",
                    "spending",
                    "listPoliciesQueryOptions",
                    "approvalThresholds",
                    "ListPoliciesRow",
                    "toListPoliciesRows",
                    "Policies",
                    false,
                    null,
                    "",
                    "",
                    [],
                    [],
                    [new ScreenSlotLookup.SlotColumn("policyId", "text", null)],
                    "policyId",
                    withRowHref ? "`/policies/${row.policyId}`" : null),
            ]);

    /// <summary>One home screen with a metric, a work list and an onboarding step.</summary>
    /// <returns>The resolved slot values.</returns>
    static HomeSlots HomeScreen() =>
        new(
            "screen/library-app.home",
            "home",
            "/",
            [new ScreenSlotLookup.SlotMetric("reporting", "expenseTotalsQueryOptions", "submitted", null, false)],
            [
                new ScreenSlotLookup.SlotWorkList(
                    "waiting-approval",
                    "spending",
                    "listExpensesQueryOptions",
                    "ListExpensesRow",
                    "toListExpensesRows",
                    "Expenses",
                    [new ScreenSlotLookup.SlotColumn("state", "stateBadge", null)],
                    "`/expenses/${row.expenseId}`",
                    "expenseId"),
            ],
            null,
            [new ScreenSlotLookup.SlotOnboardingStep("new-expense", "/expenses/new")]);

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

    /// <summary>The SettingsPage definition the renderer reads, with the regions the route fills.</summary>
    /// <returns>The page type definition.</returns>
    static PageTypeDefinition SettingsType() =>
        new(
            "SettingsPage", true, true, "narrow", 4, "How does this area of the product or workspace behave?",
            [
                new("facet", "facet", true, null, null, null, null, null, []),
                new("groups", "settingGroups", true, null, 4, null, null, null, []),
            ],
            null);

    /// <summary>One list screen filling every region with a label.</summary>
    /// <returns>The resolved slot values.</returns>
    static ListSlots ListScreen() =>
        new(
            "screen/library-app.loan-list",
            "loan-list",
            "/loans",
            "spending",
            "listLoansQueryOptions",
            "ListLoansRow",
            "toListLoansRows",
            "Loan",
            "Loans",
            [
                new ScreenSlotLookup.SlotQueryInput("state", "choice", ["Available", "Loaned"]),
                new ScreenSlotLookup.SlotQueryInput("loanedFrom", "date", null),
                new ScreenSlotLookup.SlotQueryInput("loanedTo", "date", null),
            ],
            true,
            "/loans/borrow",
            [new ScreenSlotLookup.SlotFilter("state", null)],
            [new ScreenSlotLookup.SlotFilter("loanedFrom", "loanedTo")],
            [new ScreenSlotLookup.SlotColumn("reader", "text", null)],
            [new ScreenSlotLookup.SlotView("all"), new ScreenSlotLookup.SlotView("mine")],
            "`/loans/${row.loanId}`",
            "loanId",
            null);

    /// <summary>One record screen filling every region with a label.</summary>
    /// <returns>The resolved slot values.</returns>
    static RecordSlots RecordScreen() =>
        new(
            "screen/library-app.loan-record",
            "loan-record",
            "/loans/{loanId}",
            "spending",
            "readLoanQueryOptions",
            "toReadLoanRecord",
            "Loan",
            "loanId",
            "state",
            [],
            [
                new ScreenSlotLookup.SlotRecordCommand(
                    "use-case/spending.approve-loan",
                    "approveLoan",
                    "spending",
                    "approveLoanCommand",
                    "/loans/{loanId}/decision",
                    []),
            ],
            [],
            [
                new ScreenSlotLookup.SlotRecordMode(
                    "Submitted",
                    null,
                    [
                        new ScreenSlotLookup.SlotRecordCommand(
                            "use-case/spending.approve-loan",
                            "approveLoan",
                            "spending",
                            "approveLoanCommand",
                            "/loans/{loanId}/decision",
                            []),
                    ]),
            ],
            "invoice",
            [
                new ScreenSlotLookup.SlotRecordTab(
                    "overview",
                    null,
                    [new ScreenSlotLookup.SlotFieldGroup("Order", [new ScreenSlotLookup.SlotField("placedOn", null)])]),
            ],
            [],
            [
                new RecordSlots.SlotRecordLine(
                    "receiptLines",
                    [new ScreenSlotLookup.SlotColumn("description", "text", null)],
                    null),
            ],
            [new ScreenSlotLookup.SlotFieldGroup("Audit", [new ScreenSlotLookup.SlotField("note", null)])],
            new Dictionary<string, string>(StringComparer.Ordinal) { ["placedOn"] = "date-time" });

    /// <summary>One decision screen with a titled context group and two modes.</summary>
    /// <returns>The resolved slot values.</returns>
    static WorkPageStartingRoute.WorkStartingSlots WorkScreen() =>
        new(
            "screen/library-app.loan-decision",
            "loan-decision",
            "/loans/{loanId}/decision",
            "spending",
            "readLoanQueryOptions",
            "loan",
            [new WorkPageStartingRoute.WorkStartingSlots.SlotContextGroup("Borrower", ["reader"])],
            [
                new WorkPageStartingRoute.WorkStartingSlots.SlotDecisionMode(
                    "approve",
                    [new WorkPageStartingRoute.WorkStartingSlots.SlotModeCommand("approveLoan", "/loans/{loanId}")]),
                new WorkPageStartingRoute.WorkStartingSlots.SlotDecisionMode(
                    "refuse",
                    [new WorkPageStartingRoute.WorkStartingSlots.SlotModeCommand("refuseLoan", null)]),
            ]);

    /// <summary>One wizard screen with a titled section.</summary>
    /// <returns>The resolved slot values.</returns>
    static WizardPageStartingRoute.WizardStartingSlots WizardScreen() =>
        new(
            "screen/library-app.loan-wizard",
            "loan-wizard",
            "/loans/borrow",
            "spending",
            "borrowCopyCommand",
            [new WizardPageStartingRoute.WizardStartingSlots.SlotWizardStep("borrower", [new ScreenSlotLookup.SlotSection("Borrower", ["reader"])])],
            ["reader"]);

    /// <summary>One report screen filling every region with a label.</summary>
    /// <returns>The resolved slot values.</returns>
    static ReportPageStartingRoute.ReportStartingSlots ReportScreen() =>
        new(
            "screen/library-app.loan-report",
            "loan-report",
            "/reports/loans",
            "spending",
            "listLoansQueryOptions",
            "listLoans",
            "Loans",
            "loanId",
            [new ScreenSlotLookup.SlotFilter("state", null)],
            [new ScreenSlotLookup.SlotMetric("reporting", "loanTotalsQueryOptions", "submitted", null, false)],
            [new ScreenSlotLookup.SlotColumn("reader", "text", null)],
            new ScreenSlotLookup.SlotChart(
                "reporting",
                "loanTotalsQueryOptions",
                "Totals",
                "month",
                [new ScreenSlotLookup.SlotChartSeries("submitted", null, false)]),
            "`/loans/${row.loanId}`",
            "use-case/spending.export-loans",
            "/loans/export",
            [
                new ReportPageStartingRoute.ReportStartingSlots.SlotQuery("spending", "listLoansQueryOptions", "listLoans"),
                new ReportPageStartingRoute.ReportStartingSlots.SlotQuery("reporting", "loanTotalsQueryOptions", "loanTotals"),
            ]);

    /// <summary>One authorization screen with a detail and a command.</summary>
    /// <returns>The resolved slot values.</returns>
    static AuthPageStartingRoute.AuthStartingSlots AuthScreen() =>
        new(
            "screen/library-app.grant-access",
            "grant-access",
            "/access/{loanId}/grant",
            "spending",
            "readLoanQueryOptions",
            "loan",
            [new ScreenSlotLookup.SlotColumn("scope", "text", null)],
            [new AuthPageStartingRoute.AuthStartingSlots.SlotAuthCommand("borrowCopy", "/loans/{loanId}")]);

    /// <summary>One outcome screen with a sentence and a next screen.</summary>
    /// <returns>The resolved slot values.</returns>
    static OutcomePageStartingRoute.OutcomeStartingSlots OutcomeScreen() =>
        new(
            "screen/library-app.loan-returned",
            "loan-returned",
            "/loans/{loanId}/returned",
            true,
            "/loans/{loanId}");

    /// <summary>One landing screen with an entry point.</summary>
    /// <returns>The resolved slot values.</returns>
    static LandingPageStartingRoute.LandingStartingSlots LandingScreen() =>
        new(
            "screen/library-app.welcome",
            "welcome",
            "/",
            [new LandingPageStartingRoute.LandingStartingSlots.SlotEntryPoint("library-app", "/loans")]);

    /// <summary>The HomePage definition the renderer reads, with the regions the route fills.</summary>
    /// <returns>The page type definition.</returns>
    static PageTypeDefinition HomePageType() =>
        new(
            "HomePage", true, true, "wide", 5, "What needs my attention, and how are things going?",
            [
                new("metrics", "metrics", false, null, 4, null, null, null, []),
                new("workLists", "workLists", true, null, 4, null, null, null, []),
                new("summaryChart", "chart", false, null, null, null, null, null, []),
                new("onboarding", "onboarding", false, null, null, null, null, null, []),
            ],
            null);

    /// <summary>The ListPage definition the renderer reads, with the regions the route fills.</summary>
    /// <returns>The page type definition.</returns>
    static PageTypeDefinition ListPageType() =>
        new(
            "ListPage", true, true, "wide", 3, "Which items are there, and which one do I open?",
            [
                new("query", "listQuery", true, null, null, null, null, null, []),
                new("primary", "command", false, null, 1, null, null, null, []),
                new("views", "views", false, null, 5, null, null, null, []),
                new("filters", "inputFields", false, null, 4, null, "query", null, []),
                new("moreFilters", "inputFields", false, null, 8, null, "query", null, []),
                new("columns", "outputFields", true, null, 8, null, "query", null, []),
                new("rowOpens", "screen", false, null, null, null, null, "RecordPage", []),
                new("empty", "sentence", true, null, null, null, null, null, []),
            ],
            null);

    /// <summary>The RecordPage definition the renderer reads, with the regions the route fills.</summary>
    /// <returns>The page type definition.</returns>
    static PageTypeDefinition RecordPageType() =>
        new(
            "RecordPage", true, true, "medium", 3, "What is this item, and what can I do with it now?",
            [
                new("query", "detailQuery", true, null, null, null, null, null, []),
                new("title", "field", true, null, null, null, "query", null, []),
                new("state", "field", false, null, null, null, "query", null, []),
                new("commands", "commands", false, null, 4, null, null, null, []),
                new("modes", "modes", false, null, null, null, null, null, []),
                new("document", "field", false, null, null, null, "query", null, []),
                new("tabs", "tabs", false, null, null, null, "query", null, ["sections"]),
                new("sections", "fieldGroups", false, null, 2, null, "query", null, ["tabs"]),
                new("lines", "lines", false, null, 2, null, "query", null, []),
                new("aside", "fieldGroups", false, null, 1, null, "query", null, []),
            ],
            null);

    /// <summary>One frontend the renderer reads, rooted at the working directory.</summary>
    /// <returns>The frontend paths.</returns>
    static FrontendInfo Frontend() =>
        new("web", ".", "src/routes", "src/lib/modules", "src/lib/app");

    /// <summary>Matches one screen dictionary read with its dotted and bracket segments.</summary>
    /// <returns>The screen key pattern.</returns>
    [GeneratedRegex(@"screen(?:\.[A-Za-z_][A-Za-z0-9_]*|\[""[^""]+""\]|\['[^']+'\])+")]
    private static partial Regex ScreenKey();
}
