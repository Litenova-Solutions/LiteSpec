<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.home" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import HomePage, { type HomePageLabels } from "#lib/components/blocks/HomePage.svelte";
  import DataTable from "#lib/components/blocks/DataTable.svelte";
  import Section from "#lib/components/blocks/Section.svelte";
  import type { DataTableColumn } from "#lib/components/blocks/table-helpers.js";
  import type { QueueListSection } from "#lib/components/blocks/QueueList.svelte";
  import type { TemplateCommand, TemplateState } from "#lib/components/blocks/template-helpers.js";
  import { cellTextOf } from "#lib/components/blocks/value-format.js";
  import {
    listExpensesQueryOptions,
    toListExpensesRows,
  } from "#lib/modules/spending/index.ts";
  import type { ListExpensesRow } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import { entryPointFormats, screens } from "#lib/app/screen-contracts.generated.ts";

  const contract = screens["screen/claimwick-app.home"];
  const words = readerWords();
  const screen = $derived(words.current.screens["home"]);

  const waiting = createQuery(() => listExpensesQueryOptions({ state: "Submitted" }));
  const reimbursed = createQuery(() => listExpensesQueryOptions({ state: "Reimbursed" }));
  const waitingRows = $derived(toListExpensesRows(waiting.data?.expenses ?? []));
  const reimbursedRows = $derived(toListExpensesRows(reimbursed.data?.expenses ?? []));

  const shown = $derived<TemplateState>(
    waiting.isPending || reimbursed.isPending
      ? "loading"
      : waiting.isError || reimbursed.isError
        ? "error"
        : waitingRows.length === 0 && reimbursedRows.length === 0
          ? "empty"
          : "ready",
  );

  const queues = $derived<QueueListSection[]>([
    {
      id: "waiting",
      label: screen.waiting.title,
      emptyText: screen.waiting.empty,
      items: waitingRows.map((row) => ({
        id: row.expenseId,
        title: row.description,
        meta: cellTextOf("date-time", row.submittedAt, entryPointFormats),
        amountText: cellTextOf("money", row.amount, entryPointFormats),
        href: resolve("/expenses/[expenseId]", { expenseId: row.expenseId }),
      })),
    },
  ]);

  const columns = $derived<DataTableColumn<ListExpensesRow>[]>([
    {
      id: "submittedAt",
      header: screen.columns.submittedAt,
      kind: "date-time",
      accessor: (row) => cellTextOf("date-time", row.submittedAt, entryPointFormats),
    },
    { id: "description", header: screen.columns.description, kind: "text", accessor: (row) => row.description },
    {
      id: "amount",
      header: screen.columns.amount,
      kind: "money",
      accessor: (row) => cellTextOf("money", row.amount, entryPointFormats),
    },
  ]);

  const labels = $derived<HomePageLabels>({
    title: screen.title,
    description: screen.description,
    attention: screen.attention,
    queues: screen.queue,
    retry: screen.retry,
    states: screen.states,
  });

  const commands: TemplateCommand[] = [
    { id: "new-expense", label: screen.primary, href: resolve("/expenses/new"), primary: true },
    { id: "reports", label: screen.links.reports, href: resolve("/reports") },
    { id: "settings", label: screen.links.settings, href: resolve("/settings") },
  ];

  function retry(): void {
    void waiting.refetch();
    void reimbursed.refetch();
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

{#snippet reimbursedTable()}
  <Section title={screen.reimbursed.title}>
    <DataTable
      rows={reimbursedRows}
      {columns}
      caption={screen.reimbursed.title}
      getRowId={(row) => row.expenseId}
      rowHref={(row) => resolve("/expenses/[expenseId]", { expenseId: row.expenseId })}
      emptyTitle={screen.reimbursed.title}
      emptyDescription={screen.reimbursed.empty}
    />
  </Section>
{/snippet}

<HomePage
  {contract}
  entryFormats={entryPointFormats}
  {labels}
  state={shown}
  {commands}
  {queues}
  content={reimbursedTable}
  onRetry={retry}
/>
