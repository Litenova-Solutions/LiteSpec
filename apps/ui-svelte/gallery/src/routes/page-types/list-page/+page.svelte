<script lang="ts">
  // The gallery list page: the ListPage page type with Claimwick expense
  // rows, named filter presets, a search and state filter, and a page window.
  import { ListPage } from "@litespec/ui-svelte";
  import type { Column, MoneyValue, StateValue } from "@litespec/ui-svelte";

  type Expense = {
    id: string;
    title: string;
    amount: MoneyValue;
    spentOn: string;
    state: StateValue;
  };

  const expenses: Expense[] = [
    { id: "e-1042", title: "Rail fare to client site", amount: { amount: "84.20", currency: "USD" }, spentOn: "2026-11-28", state: { label: "Submitted", tone: "info" } },
    { id: "e-1041", title: "Team lunch after the quarterly release review with the platform, finance and support teams", amount: { amount: "132.00", currency: "USD" }, spentOn: "2026-11-27", state: { label: "Approved", tone: "positive" } },
    { id: "e-1040", title: "Printer paper for the office", amount: { amount: "24.99", currency: "USD" }, spentOn: "2026-11-26", state: { label: "Submitted", tone: "info" } },
    { id: "e-1039", title: "Taxi from the airport", amount: { amount: "46.50", currency: "USD" }, spentOn: "2026-11-25", state: { label: "Reimbursed", tone: "positive" } },
    { id: "e-1038", title: "Conference ticket", amount: { amount: "499.00", currency: "USD" }, spentOn: "2026-11-24", state: { label: "Approved", tone: "positive" } },
    { id: "e-1037", title: "Coffee with the auditor", amount: { amount: "9.80", currency: "USD" }, spentOn: "2026-11-23", state: { label: "Refused", tone: "destructive" } },
    { id: "e-1036", title: "Hotel night before the supplier audit", amount: { amount: "1234.56", currency: "USD" }, spentOn: "2026-11-20", state: { label: "Approved", tone: "positive" } },
    { id: "e-1035", title: "Parking at the head office", amount: { amount: "18.00", currency: "USD" }, spentOn: "2026-11-19", state: { label: "Reimbursed", tone: "positive" } },
    { id: "e-1034", title: "Train ticket to the training day", amount: { amount: "62.40", currency: "USD" }, spentOn: "2026-11-18", state: { label: "Submitted", tone: "info" } },
  ];

  const columns: Column<Expense>[] = [
    { key: "title", label: "Title", as: "link" },
    { key: "amount", label: "Amount", as: "money" },
    { key: "spentOn", label: "Spent on", as: "date" },
    { key: "state", label: "State", as: "stateBadge" },
  ];

  let search = $state<string | null>(null);
  let stateFilter = $state<string | null>(null);
  let spentFrom = $state<string | null>(null);
  let spentTo = $state<string | null>(null);

  const rows = $derived(
    expenses.filter((expense) => {
      if (search !== null && !expense.title.toLowerCase().includes(search.toLowerCase())) return false;
      if (stateFilter !== null && expense.state.label !== stateFilter) return false;
      if (spentFrom !== null && expense.spentOn < spentFrom) return false;
      if (spentTo !== null && expense.spentOn > spentTo) return false;
      return true;
    }),
  );

  // One page of four rows; the window counts every row that matches.
  const pageSize = 4;
  const pageRows = $derived(rows.slice(0, pageSize));

  function onFilter(key: string, value: string | null): void {
    if (key === "search") search = value;
    if (key === "state") stateFilter = value;
    if (key === "spentFrom") spentFrom = value;
    if (key === "spentTo") spentTo = value;
  }
</script>

<ListPage
  title="Expenses"
  description="Expenses submitted for approval and reimbursement."
  primary={{ label: "New expense", href: "#new-expense" }}
  export={{ label: "Export CSV", href: "#export-expenses" }}
  views={[
    { key: "all", label: "All", href: "#all", active: true },
    { key: "waiting", label: "Waiting", href: "#waiting", active: false },
    { key: "approved", label: "Approved", href: "#approved", active: false },
  ]}
  filters={[
    { key: "search", label: "Search", kind: "search" },
    {
      key: "state",
      label: "State",
      kind: "select",
      options: [
        { value: "", label: "All states" },
        { value: "Submitted", label: "Submitted" },
        { value: "Approved", label: "Approved" },
        { value: "Reimbursed", label: "Reimbursed" },
        { value: "Refused", label: "Refused" },
      ],
    },
  ]}
  moreFilters={[{ key: "spentFrom", label: "Spent from", kind: "dateRange", toKey: "spentTo", toLabel: "Spent to" }]}
  filterValues={{ search, state: stateFilter, spentFrom, spentTo }}
  {onFilter}
  {columns}
  rows={pageRows}
  rowKey={(row) => row.id}
  rowHref={(row) => `#expense-${row.id}`}
  state="ready"
  empty="No expenses match these filters."
  errorText="The expense list failed to load."
  page={{ index: 0, size: pageSize, total: rows.length, href: (index) => `#page-${index + 1}` }}
/>
