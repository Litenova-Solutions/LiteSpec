<script lang="ts">
  // The gallery list page: the ListPage page type with Claimwick expense
  // rows, named filter presets, a search and state filter, and a page window.
  import { ListPage } from "@litespec/ui-svelte";
  import type { Column } from "@litespec/ui-svelte";

  type Expense = {
    id: string;
    title: string;
    amount: string;
    spentOn: string;
    state: string;
  };

  const expenses: Expense[] = [
    { id: "e-1042", title: "Rail fare to client site", amount: "$84.20", spentOn: "2026-11-28", state: "Submitted" },
    { id: "e-1041", title: "Team lunch after the quarterly release review with the platform, finance and support teams", amount: "$132.00", spentOn: "2026-11-27", state: "Approved" },
    { id: "e-1040", title: "Printer paper for the office", amount: "$24.99", spentOn: "2026-11-26", state: "Submitted" },
    { id: "e-1039", title: "Taxi from the airport", amount: "$46.50", spentOn: "2026-11-25", state: "Reimbursed" },
    { id: "e-1038", title: "Conference ticket", amount: "$499.00", spentOn: "2026-11-24", state: "Approved" },
    { id: "e-1037", title: "Coffee with the auditor", amount: "$9.80", spentOn: "2026-11-23", state: "Refused" },
  ];

  const columns: Column<Expense>[] = [
    { key: "title", label: "Title", as: "link" },
    { key: "amount", label: "Amount", as: "money" },
    { key: "spentOn", label: "Spent on", as: "date" },
    { key: "state", label: "State", as: "stateBadge" },
  ];

  let search = $state<string | null>(null);
  let stateFilter = $state<string | null>(null);

  const rows = $derived(
    expenses.filter((expense) => {
      if (search !== null && !expense.title.toLowerCase().includes(search.toLowerCase())) return false;
      if (stateFilter !== null && expense.state !== stateFilter) return false;
      return true;
    }),
  );

  function onFilter(key: string, value: string | null): void {
    if (key === "search") search = value;
    if (key === "state") stateFilter = value;
  }
</script>

<ListPage
  title="Expenses"
  description="Expenses submitted for approval and reimbursement."
  primary={{ label: "New expense", href: "#new-expense" }}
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
  filterValues={{ search, state: stateFilter }}
  {onFilter}
  {columns}
  {rows}
  rowKey={(row) => row.id}
  rowHref={(row) => `#expense-${row.id}`}
  state="ready"
  empty="No expenses match these filters."
  errorText="The expense list failed to load."
  page={{ index: 0, size: 4, total: 9, href: (index) => `#page-${index + 1}` }}
/>
