<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.report" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import * as Alert from "#lib/components/ui/alert/index.js";
  import type { TemplateCommand, TemplateState } from "#lib/components/blocks/template-helpers.js";
  import ReportPage, { type ReportPageLabels } from "#lib/components/blocks/ReportPage.svelte";
  import { screens, entryPointFormats } from "#lib/app/screen-contracts.generated.ts";
  import { exportExpensesDownload, runExpenseCommand } from "#lib/modules/spending/index.ts";
  import { listReimbursedExpensesQueryOptions, toReimbursedExpenseRows } from "#lib/modules/reporting/index.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["report"]);
  const contract = screens["screen/claimwick-app.report"];

  const exportId = "use-case/spending.export-expenses";

  const reimbursed = createQuery(() => listReimbursedExpensesQueryOptions());
  const rows = $derived(reimbursed.data == null ? [] : toReimbursedExpenseRows(reimbursed.data));
  const pageState = $derived<TemplateState>(
    reimbursed.isPending ? "loading" : reimbursed.isError ? "error" : rows.length === 0 ? "empty" : "ready",
  );

  let exporting = $state(false);
  let notice = $state<string | null>(null);

  async function exportApproved(): Promise<void> {
    exporting = true;
    notice = await runExpenseCommand("export", exportExpensesDownload, screen.exportFailed);
    exporting = false;
  }

  const labels = $derived<ReportPageLabels>({
    ...screen,
    fields: {},
    exports: {},
    applied: () => screen.applied,
    zone: (zone: string) => screen.zone.replace("{zone}", zone),
  });

  // The export saves a file and the record names it as no command, so the route adds it as a download link.
  const exportLinks = $derived<TemplateCommand[]>([
    { id: exportId, label: exporting ? screen.exporting : screen.export, onclick: () => void exportApproved() },
  ]);

</script>

{#snippet notices()}
  {#if notice !== null}
    <Alert.Root variant="destructive">
      <Alert.Description>{notice}</Alert.Description>
    </Alert.Root>
  {/if}
{/snippet}

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<ReportPage
  {contract}
  entryFormats={entryPointFormats}
  {labels}
  {rows}
  state={pageState}
  {exportLinks}
  onRetry={() => void reimbursed.refetch()}
  onApply={() => void reimbursed.refetch()}
  sections={notices}
/>
