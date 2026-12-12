<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-list" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import DataTable from "#lib/components/blocks/DataTable.svelte";
  import StatusBadge from "#lib/components/blocks/StatusBadge.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import type { DataTableColumn } from "#lib/components/blocks/table-helpers.js";
  import {
    ReceiptMark,
    listExpensesQueryOptions,
    toListExpensesRows,
  } from "#lib/modules/spending/index.ts";
  import type { ListExpensesRow } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-list"]);
  const caption = $derived(words.current.expenses.listCaption);

  const states = ["Submitted", "Approved", "Refused", "Reimbursed", "Erased"] as const;
  let stateFilter = $state<string | null>(null);

  const expenses = createQuery(() => listExpensesQueryOptions({ state: stateFilter ?? undefined }));
  const rows = $derived(toListExpensesRows(expenses.data?.expenses ?? []));
  const columns = $derived<DataTableColumn<ListExpensesRow>[]>([
    { id: "submittedAt", header: screen.columns.submittedAt, accessor: (row) => row.submittedAt },
    { id: "description", header: screen.columns.description, accessor: (row) => row.description },
    {
      id: "amount",
      header: screen.columns.amount,
      accessor: (row) => `${row.amount.amount} ${row.amount.currency}`,
      align: "right",
    },
    { id: "state", header: screen.columns.state, cell: StateCell },
    { id: "hasReceipt", header: screen.columns.hasReceipt, cell: ReceiptCell },
  ]);
  const frameState = $derived(
    expenses.isPending ? "loading" : expenses.isError ? "error" : rows.length === 0 && stateFilter == null ? "empty" : "ready",
  );
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

{#snippet StateCell(row: ListExpensesRow)}
  <StatusBadge label={row.state.label} tone={row.state.tone} />
{/snippet}

{#snippet ReceiptCell(row: ListExpensesRow)}
  <ReceiptMark row={row} present={screen.cells.receipt.present} missing={screen.cells.receipt.missing} />
{/snippet}

{#snippet newExpenseAction()}
  <Button href="/expenses/new">{screen.primary}</Button>
{/snippet}

<PageFrame
  title={screen.title}
  description={caption}
  state={frameState}
  emptyTitle={screen.title}
  emptyDescription={screen.empty}
  errorMessage={screen.failed}
  onRetry={() => void expenses.refetch()}
>
  {#snippet actions()}
    {@render newExpenseAction()}
  {/snippet}
  {#snippet emptyAction()}
    {@render newExpenseAction()}
  {/snippet}
  {#snippet children()}
    <div class="mb-3 flex flex-wrap gap-1.5" role="group" aria-label={screen.filters.state.label}>
      <Button variant={stateFilter == null ? "secondary" : "ghost"} size="sm" onclick={() => (stateFilter = null)}>
        {screen.filters.state.all}
      </Button>
      {#each states as state (state)}
        <Button
          variant={stateFilter === state ? "secondary" : "ghost"}
          size="sm"
          onclick={() => (stateFilter = state)}
        >
          {screen.filters.state.options[state]}
        </Button>
      {/each}
    </div>
    <DataTable
      rows={rows}
      {columns}
      {caption}
      getRowId={(row) => row.expenseId}
      rowHref={(row) => resolve("/expenses/[expenseId]", { expenseId: row.expenseId })}
      emptyTitle={screen.title}
      emptyDescription={screen.empty}
    />
  {/snippet}
</PageFrame>
