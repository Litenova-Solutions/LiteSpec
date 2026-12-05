<script lang="ts">
  // The gallery report page: the ReportPage page type with the Claimwick
  // spending report for a chosen month, its metric row, category chart and
  // expense table with a drill to each expense, and the same report for a
  // month with no expenses.
  import { ReportPage } from "@litespec/ui-svelte";
  import type { Column, MoneyValue, StateValue } from "@litespec/ui-svelte";

  type Expense = {
    id: string;
    title: string;
    category: string;
    amount: MoneyValue;
    spentOn: string;
    state: StateValue;
  };

  const expenses: Expense[] = [
    { id: "e-2041", title: "Rail fare to client site", category: "Travel", amount: { amount: "84.20", currency: "USD" }, spentOn: "2026-11-28", state: { label: "Submitted", tone: "info" } },
    { id: "e-2040", title: "Team lunch with the supplier", category: "Meals", amount: { amount: "132.00", currency: "USD" }, spentOn: "2026-11-27", state: { label: "Approved", tone: "positive" } },
    { id: "e-2039", title: "Printer paper for the office", category: "Office", amount: { amount: "24.99", currency: "USD" }, spentOn: "2026-11-26", state: { label: "Submitted", tone: "info" } },
    { id: "e-2038", title: "Taxi from the airport", category: "Travel", amount: { amount: "46.50", currency: "USD" }, spentOn: "2026-11-25", state: { label: "Reimbursed", tone: "positive" } },
    { id: "e-2037", title: "Hotel night before the supplier audit", category: "Lodging", amount: { amount: "189.00", currency: "USD" }, spentOn: "2026-11-20", state: { label: "Approved", tone: "positive" } },
    { id: "e-2036", title: "Coffee with the auditor", category: "Meals", amount: { amount: "9.80", currency: "USD" }, spentOn: "2026-11-23", state: { label: "Refused", tone: "destructive" } },
    { id: "e-2035", title: "Parking at the head office", category: "Travel", amount: { amount: "18.00", currency: "USD" }, spentOn: "2026-12-02", state: { label: "Submitted", tone: "info" } },
    { id: "e-2034", title: "Year-end team lunch", category: "Meals", amount: { amount: "210.40", currency: "USD" }, spentOn: "2026-12-05", state: { label: "Approved", tone: "positive" } },
  ];

  const columns: Column<Expense>[] = [
    { key: "title", label: "Title", as: "link" },
    { key: "category", label: "Category" },
    { key: "amount", label: "Amount", as: "money" },
    { key: "spentOn", label: "Spent on", as: "date" },
    { key: "state", label: "State", as: "stateBadge" },
  ];

  const categories = ["Travel", "Meals", "Lodging", "Office"];

  const monthLabels: Record<string, string> = {
    "2026-11": "November 2026",
    "2026-12": "December 2026",
    "2027-01": "January 2027",
  };

  const stateLabels = ["Submitted", "Approved", "Reimbursed", "Refused"];

  let month = $state<string | null>("2026-11");

  function monthLabel(value: string | null): string {
    if (value === null) return "All months";
    return monthLabels[value] ?? value;
  }

  function rowsFor(active: string | null): Expense[] {
    if (active === null) return expenses;
    return expenses.filter((expense) => expense.spentOn.startsWith(active));
  }

  const rows = $derived(rowsFor(month));

  function totalFor(label: string): number {
    return rows
      .filter((expense) => expense.state.label === label)
      .reduce((total, expense) => total + Number(expense.amount.amount), 0);
  }

  function categoryTotal(category: string): number {
    return rows
      .filter((expense) => expense.category === category)
      .reduce((total, expense) => total + Number(expense.amount.amount), 0);
  }

  function formatValue(value: number): string {
    return `$${value.toFixed(2)}`;
  }

  const metrics = $derived(
    stateLabels.map((label) => ({
      key: label.toLowerCase(),
      label,
      value: formatValue(totalFor(label)),
    })),
  );

  const chartCategories = $derived(categories.filter((category) => categoryTotal(category) > 0));

  function onFilter(key: string, value: string | null): void {
    if (key === "month") month = value;
  }
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Report page</h1>
  <p class="text-sm text-muted-foreground">
    The Claimwick spending report for a chosen month with its metric row, category chart and expense table, and the same report for a month with no expenses.
  </p>
  <ReportPage
    title="{monthLabel(month)} spending"
    description="Submitted, approved, reimbursed and refused expenses for the chosen month."
    period={[
      {
        key: "month",
        label: "Month",
        kind: "select",
        options: [
          { value: "", label: "All months" },
          { value: "2026-11", label: "November 2026" },
          { value: "2026-12", label: "December 2026" },
          { value: "2027-01", label: "January 2027" },
        ],
      },
    ]}
    filterValues={{ month }}
    {onFilter}
    {metrics}
    bodyTitle="Expenses"
    {columns}
    {rows}
    rowKey={(row: Expense) => row.id}
    rowHref={(row: Expense) => `#expense-${row.id}`}
    chart={{
      title: "Spending by category",
      description: "Expense totals across categories for the chosen month.",
      categories: chartCategories,
      series: [{ key: month ?? "all", label: monthLabel(month), values: chartCategories.map(categoryTotal) }],
      formatValue,
      state: "ready",
      empty: "No spending figures match this month.",
      errorText: "The spending figures failed to load.",
    }}
    export={{ label: "Export CSV", href: "#export-spending" }}
    state="ready"
    empty="No expenses were submitted in this month."
    errorText="The spending report failed to load."
  />
  <ReportPage
    title="January 2027 spending"
    description="Submitted, approved, reimbursed and refused expenses for January 2027."
    metrics={stateLabels.map((label) => ({ key: label.toLowerCase(), label, value: "$0.00" }))}
    bodyTitle="Expenses"
    {columns}
    rows={[]}
    rowKey={(row: Expense) => row.id}
    chart={{
      title: "Spending by category",
      description: "Expense totals across categories for January 2027.",
      categories: [],
      series: [],
      formatValue,
      state: "ready",
      empty: "No spending figures match this month.",
      errorText: "The spending figures failed to load.",
    }}
    export={{ label: "Export CSV", href: "#export-spending" }}
    filterValues={{}}
    onFilter={() => {}}
    state="ready"
    empty="No expenses were submitted in this month."
    errorText="The spending report failed to load."
  />
</div>
