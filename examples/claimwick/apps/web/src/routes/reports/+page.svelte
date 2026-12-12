<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.report" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import DataTable from "#lib/components/blocks/DataTable.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import * as Alert from "#lib/components/ui/alert/index.js";
  import type { DataTableColumn } from "#lib/components/blocks/table-helpers.js";
  import { exportExpensesDownload, runExpenseCommand } from "#lib/modules/spending/index.ts";
  import { listReimbursedExpensesQueryOptions, toReimbursedExpenseRows } from "#lib/modules/reporting/index.ts";
  import type { ReimbursedExpenseDisplayRow } from "#lib/modules/reporting/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["report"]);

  const reimbursed = createQuery(() => listReimbursedExpensesQueryOptions());
  const rows = $derived(reimbursed.data == null ? [] : toReimbursedExpenseRows(reimbursed.data));

  let exporting = $state(false);
  let notice = $state<string | null>(null);

  async function exportApproved(): Promise<void> {
    exporting = true;
    notice = await runExpenseCommand("export", exportExpensesDownload, screen.exportFailed);
    exporting = false;
  }

  const columns = $derived<DataTableColumn<ReimbursedExpenseDisplayRow>[]>([
    { id: "reimbursedAt", header: screen.columns.reimbursedAt, accessor: (row) => row.reimbursedAt },
    { id: "employee", header: screen.columns.employee, accessor: (row) => row.employeeId ?? "" },
    {
      id: "amount",
      header: screen.columns.amount,
      accessor: (row) => `${row.amount.amount} ${row.amount.currency}`,
      align: "right",
    },
  ]);

  const frameState = $derived(
    reimbursed.isPending ? "loading" : reimbursed.isError ? "error" : "ready",
  );
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame
  title={screen.title}
  description={screen.description}
  state={frameState}
  emptyTitle={screen.title}
  emptyDescription={screen.empty}
  errorMessage={screen.failed}
  onRetry={() => void reimbursed.refetch()}
>
  {#snippet actions()}
    <Button variant="outline" disabled={exporting} onclick={() => void exportApproved()}>
      {exporting ? screen.exporting : screen.export}
    </Button>
  {/snippet}
  {#snippet children()}
    {#if notice !== null}
      <Alert.Root variant="destructive" class="mb-3">
        <Alert.Description>{notice}</Alert.Description>
      </Alert.Root>
    {/if}
    <DataTable
      rows={rows}
      {columns}
      caption={screen.title}
      getRowId={(row) => row.expenseId}
      rowHref={(row) => resolve("/expenses/[expenseId]", { expenseId: row.expenseId })}
      emptyTitle={screen.title}
      emptyDescription={screen.empty}
    />
  {/snippet}
</PageFrame>
