<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-list" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import { DataTable, ListPage } from "@claimwick/ui/page-types";
  import {
    expenseStates,
    filterExpensesByState,
    listExpensesQueryOptions,
    toExpenseListRows,
  } from "#lib/modules/spending/index.ts";

  let stateFilter = $state<string | null>(null);

  const expenses = createQuery(() => listExpensesQueryOptions());
  const rows = $derived(toExpenseListRows(expenses.data?.expenses ?? []));
  const states = $derived(expenseStates(expenses.data?.expenses ?? []));
  const visible = $derived(filterExpensesByState(rows, stateFilter));
  const columns = [
    { key: "submittedAt", label: "Submitted" },
    { key: "amount", label: "Amount", numeric: true },
    { key: "state", label: "State" },
  ];
</script>

<svelte:head>
  <title>Expenses</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<ListPage title="Expenses">
  {#snippet filters()}
    <label for="state-filter">State</label>
    <select id="state-filter" bind:value={stateFilter}>
      <option value={null}>All states</option>
      {#each states as state (state)}
        <option value={state}>{state}</option>
      {/each}
    </select>
  {/snippet}
  {#if expenses.isPending}
    <p role="status">Loading expenses.</p>
  {:else if expenses.isError}
    <p role="alert">The expenses could not be loaded. Try again in a moment.</p>
  {:else}
    <DataTable caption="Your expenses, newest first" {columns} rows={visible} />
  {/if}
</ListPage>
