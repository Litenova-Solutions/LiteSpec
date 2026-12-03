<script lang="ts">
  // The gallery home page: the HomePage page type with the Claimwick waiting
  // approvals queues, the November period summary in four tiles and one
  // chart, and the first-run onboarding with no operational records.
  import { HomePage, workList } from "@litespec/ui-svelte";
  import type { Column, MoneyValue, StateValue } from "@litespec/ui-svelte";

  type Expense = {
    id: string;
    title: string;
    amount: MoneyValue;
    spentOn: string;
    state: StateValue;
  };

  const waiting: Expense[] = [
    { id: "e-1042", title: "Rail fare to client site", amount: { amount: "84.20", currency: "USD" }, spentOn: "2026-11-28", state: { label: "Submitted", tone: "info" } },
    { id: "e-1041", title: "Team lunch after the quarterly release review with the platform, finance and support teams", amount: { amount: "132.00", currency: "USD" }, spentOn: "2026-11-27", state: { label: "Submitted", tone: "info" } },
    { id: "e-1040", title: "Printer paper for the office", amount: { amount: "24.99", currency: "USD" }, spentOn: "2026-11-26", state: { label: "Submitted", tone: "info" } },
  ];

  const paid: Expense[] = [
    { id: "e-1039", title: "Taxi from the airport", amount: { amount: "46.50", currency: "USD" }, spentOn: "2026-11-25", state: { label: "Reimbursed", tone: "positive" } },
    { id: "e-1035", title: "Parking at the head office", amount: { amount: "18.00", currency: "USD" }, spentOn: "2026-11-19", state: { label: "Reimbursed", tone: "positive" } },
  ];

  const columns: Column<Expense>[] = [
    { key: "title", label: "Title", as: "link" },
    { key: "amount", label: "Amount", as: "money" },
    { key: "spentOn", label: "Spent on", as: "date" },
    { key: "state", label: "State", as: "stateBadge" },
  ];

  const categories = ["Sep 2026", "Oct 2026", "Nov 2026", "Dec 2026"];

  const series = [
    { key: "travel", label: "Travel", values: [130.7, 210.4, 96.2, 184.9] },
    { key: "meals", label: "Meals", values: [141.8, 132.0, 168.5, 122.3] },
    { key: "lodging", label: "Lodging", values: [0, 320.0, 275.5, 0] },
    { key: "office", label: "Office supplies", values: [24.99, 61.4, 18.2, 42.75] },
    { key: "client", label: "Client entertaining", values: [88.0, 0, 112.6, 64.2] },
  ];

  function formatValue(value: number): string {
    return `$${value.toFixed(2)}`;
  }
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Home page</h1>
  <p class="text-sm text-muted-foreground">
    The Claimwick home with its waiting work queues and period summary, and the same home on first run with its onboarding and no operational records.
  </p>
  <HomePage
    title="Home"
    description="Expenses waiting for approval and the November period summary."
    metrics={[
      { key: "submitted", label: "Submitted", value: "$256.49" },
      { key: "approved", label: "Approved", value: "$631.00" },
      { key: "reimbursed", label: "Reimbursed", value: "$46.50" },
      { key: "refused", label: "Refused", value: "$9.80" },
    ]}
    workLists={[
      workList({
        key: "waiting",
        title: "Waiting for approval",
        description: "Submitted expenses with no decision yet.",
        columns,
        rows: waiting,
        rowKey: (row) => row.id,
        rowHref: (row) => `#expense-${row.id}`,
        state: "ready",
        empty: "No expenses are waiting for approval.",
        errorText: "The waiting approvals failed to load.",
      }),
      workList({
        key: "paid",
        title: "Paid this month",
        description: "Reimbursed expenses in November 2026.",
        columns,
        rows: paid,
        rowKey: (row) => row.id,
        rowHref: (row) => `#expense-${row.id}`,
        state: "ready",
        empty: "No expenses were paid this month.",
        errorText: "The paid expenses failed to load.",
      }),
    ]}
    summaryChart={{
      title: "Spending by category",
      description: "Monthly spending across expense categories, each in its own color.",
      categories,
      series,
      formatValue,
      state: "ready",
      empty: "No spending figures match these filters.",
      errorText: "The spending figures failed to load.",
    }}
  />
  <HomePage
    title="Home"
    description="Expenses waiting for approval and the November period summary."
    onboarding={{
      heading: "Get started",
      message: "Submit your first expense to see waiting work and the period summary here.",
      stepsLabel: "First steps",
      steps: [
        { key: "submit", label: "Submit an expense", href: "#expenses-new" },
        { key: "list", label: "Open the expense list", href: "#expenses" },
      ],
    }}
    metrics={[
      { key: "submitted", label: "Submitted", value: "$0.00" },
      { key: "approved", label: "Approved", value: "$0.00" },
    ]}
    workLists={[
      workList({
        key: "waiting",
        title: "Waiting for approval",
        columns,
        rows: [],
        rowKey: (row) => row.id,
        rowHref: (row) => `#expense-${row.id}`,
        state: "ready",
        empty: "No expenses are waiting for approval.",
        errorText: "The waiting approvals failed to load.",
      }),
    ]}
  />
</div>
