<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-record" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery, useQueryClient } from "@tanstack/svelte-query";
  import DetailPage, { type DetailPageLabels, type DetailRecord } from "#lib/components/blocks/DetailPage.svelte";
  import type { TemplateCommand, TemplateState } from "#lib/components/blocks/template-helpers.js";
  import {
    attachReceiptCommand,
    readExpenseQueryOptions,
    reimburseExpenseCommand,
    runExpenseCommand,
    toReadExpenseRecord,
  } from "#lib/modules/spending/index.ts";
  import type { ExpenseCommand } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import { entryPointFormats, screens } from "#lib/app/screen-contracts.generated.ts";
  import type { PageProps } from "./$types";

  const contract = screens["screen/claimwick-app.expense-record"];
  const words = readerWords();
  const screen = $derived(words.current.screens["expense-record"]);
  const stateWords = $derived(words.current.screens["expense-list"].filters.state.options);

  let { data }: PageProps = $props();

  const queryClient = useQueryClient();
  const listHref = resolve("/expenses");

  const expense = createQuery(() => readExpenseQueryOptions({ expenseId: data.expenseId }));
  const record = $derived(expense.data == null ? null : toReadExpenseRecord(expense.data));
  const detail = $derived<DetailRecord | null>(
    record === null
      ? null
      : {
          expenseId: record.expenseId,
          description: record.description,
          state: record.state.label,
          amount: record.amount,
          submittedAt: record.submittedAt,
        },
  );

  let busy = $state(false);
  let notice = $state<string | null>(null);

  async function post(action: ExpenseCommand, call: () => Promise<unknown>, fallback: string): Promise<void> {
    busy = true;
    notice = await runExpenseCommand(action, call, fallback);
    busy = false;
    if (notice === null) await expense.refetch();
  }
  const attach = (): Promise<void> =>
    post("attach", () => attachReceiptCommand({ expense: data.expenseId, receipt: crypto.randomUUID() }, queryClient), words.current.expenses.attachFailed);
  const reimburse = (): Promise<void> =>
    post("reimburse", () => reimburseExpenseCommand({ expense: data.expenseId }, queryClient), words.current.expenses.reimburseFailed);

  const shown = $derived<TemplateState>(
    expense.isPending ? "loading" : expense.isError ? "error" : record === null ? "not-found" : notice !== null ? "refused" : "ready",
  );

  const labels = $derived<DetailPageLabels>({
    title: screen.title,
    back: screen.backToList,
    retry: screen.retry,
    factsLabel: screen.factsLabel,
    activityLabel: screen.activityLabel,
    listLabel: screen.listLabel,
    openFullPage: screen.openFullPage,
    backToList: screen.backToList,
    emptyDetail: screen.emptyDetail,
    titleFact: "description",
    statusFact: "state",
    facts: screen.facts,
    choices: { state: stateWords },
    tones: { state: record === null ? {} : { [record.state.label]: record.state.tone } },
    states: {
      "not-found": { title: screen.missing },
      error: { title: screen.errorTitle, description: screen.failed },
      refused: notice === null ? { title: screen.notDone } : { title: screen.notDone, description: notice },
    },
  });

  const commands = $derived<TemplateCommand[]>([
    {
      id: "use-case/spending.approve-expense",
      label: screen.commands.approveExpense,
      href: resolve("/expenses/[expenseId]/decision", { expenseId: data.expenseId }),
    },
    {
      id: "use-case/spending.refuse-expense",
      label: screen.commands.refuseExpense,
      href: resolve("/expenses/[expenseId]/decision", { expenseId: data.expenseId }) + "?mode=refuse",
    },
    {
      id: "use-case/spending.attach-receipt",
      label: screen.commands.attachReceipt,
      onclick: () => {
        if (!busy) void attach();
      },
    },
    {
      id: "use-case/spending.reimburse-expense",
      label: screen.commands.reimburseExpense,
      primary: true,
      onclick: () => {
        if (!busy) void reimburse();
      },
    },
  ]);
</script>

<svelte:head>
  <title>{record === null ? screen.missing : record.description}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<DetailPage
  {contract}
  entryFormats={entryPointFormats}
  {labels}
  record={detail}
  state={shown}
  {commands}
  backHref={listHref}
  onRetry={() => void expense.refetch()}
/>
