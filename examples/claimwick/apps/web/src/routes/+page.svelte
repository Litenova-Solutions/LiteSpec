<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.home" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import DataTable from "#lib/components/blocks/DataTable.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import type { DataTableColumn } from "#lib/components/blocks/table-helpers.js";
  import {
    listExpensesQueryOptions,
    toListExpensesRows,
  } from "#lib/modules/spending/index.ts";
  import type { ListExpensesRow } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["home"]);

  const waiting = createQuery(() => listExpensesQueryOptions({ state: "Submitted" }));
  const reimbursed = createQuery(() => listExpensesQueryOptions({ state: "Reimbursed" }));
  const waitingRows = $derived(toListExpensesRows(waiting.data?.expenses ?? []));
  const reimbursedRows = $derived(toListExpensesRows(reimbursed.data?.expenses ?? []));

  const columns = $derived<DataTableColumn<ListExpensesRow>[]>([
    { id: "submittedAt", header: screen.columns.submittedAt, accessor: (row) => row.submittedAt },
    { id: "description", header: screen.columns.description, accessor: (row) => row.description },
    {
      id: "amount",
      header: screen.columns.amount,
      accessor: (row) => `${row.amount.amount} ${row.amount.currency}`,
      align: "right",
    },
  ]);

  const frameState = $derived(
    waiting.isPending || reimbursed.isPending
      ? "loading"
      : waiting.isError || reimbursed.isError
        ? "error"
        : "ready",
  );

  function retry(): void {
    void waiting.refetch();
    void reimbursed.refetch();
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame
  title={screen.title}
  description={screen.description}
  state={frameState}
  errorMessage={screen.failed}
  onRetry={retry}
>
  {#snippet actions()}
    <Button href={resolve("/expenses/new")}>{screen.primary}</Button>
    <Button variant="outline" href={resolve("/reports")}>{screen.links.reports}</Button>
    <Button variant="outline" href={resolve("/settings")}>{screen.links.settings}</Button>
  {/snippet}
  {#snippet children()}
    <section class="grid gap-6">
      <div class="grid gap-3">
        <h2 class="text-base font-medium">{screen.waiting.title}</h2>
        <DataTable
          rows={waitingRows}
          {columns}
          caption={screen.waiting.title}
          getRowId={(row) => row.expenseId}
          rowHref={(row) => resolve("/expenses/[expenseId]", { expenseId: row.expenseId })}
          emptyTitle={screen.waiting.title}
          emptyDescription={screen.waiting.empty}
        />
      </div>
      <div class="grid gap-3">
        <h2 class="text-base font-medium">{screen.reimbursed.title}</h2>
        <DataTable
          rows={reimbursedRows}
          {columns}
          caption={screen.reimbursed.title}
          getRowId={(row) => row.expenseId}
          rowHref={(row) => resolve("/expenses/[expenseId]", { expenseId: row.expenseId })}
          emptyTitle={screen.reimbursed.title}
          emptyDescription={screen.reimbursed.empty}
        />
      </div>
    </section>
  {/snippet}
</PageFrame>
