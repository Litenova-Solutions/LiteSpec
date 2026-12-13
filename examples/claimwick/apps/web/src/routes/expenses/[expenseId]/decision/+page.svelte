<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-decision" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { beforeNavigate, goto } from "$app/navigation";
  import { page } from "$app/state";
  import { createQuery, useQueryClient } from "@tanstack/svelte-query";
  import { untrack } from "svelte";
  import type { StatusTone } from "#lib/components/blocks/status-tone.js";
  import type { FormValues, TemplateState } from "#lib/components/blocks/template-helpers.js";
  import WorkbenchPage, {
    type WorkbenchPageLabels,
    type WorkbenchRecord,
    type WorkbenchRefusal,
  } from "#lib/components/blocks/WorkbenchPage.svelte";
  import { screens, entryPointFormats } from "#lib/app/screen-contracts.generated.ts";
  import {
    approveExpenseCommand,
    readExpenseQueryOptions,
    toReadExpenseRecord,
    refuseExpenseCommand,
    runExpenseCommand,
  } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import type { PageProps } from "./$types";

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-decision"]);
  const contract = screens["screen/claimwick-app.expense-decision"];

  const approveCommand = "use-case/spending.approve-expense";
  const refuseCommand = "use-case/spending.refuse-expense";

  let { data }: PageProps = $props();

  const recordHref = $derived(resolve("/expenses/[expenseId]", { expenseId: data.expenseId }));

  const queryClient = useQueryClient();
  const expense = createQuery(() => readExpenseQueryOptions({ expenseId: data.expenseId }));
  // The record is the expense shaped for the page; its state reads as the label the choices name.
  const record = $derived.by<WorkbenchRecord | null>(() => {
    const shaped = expense.data == null ? null : toReadExpenseRecord(expense.data);
    return shaped === null ? null : { ...shaped, state: shaped.state.label };
  });
  const missing = $derived(expense.isSuccess && expense.data === null);
  const pageState = $derived<TemplateState>(
    expense.isPending ? "loading" : expense.isError ? "error" : missing ? "not-found" : "ready",
  );

  // The deep link ?mode=refuse opens the refuse decision; the decisions are the modes of this page.
  let decision = $state<string>(
    page.url.searchParams.get("mode") === "refuse" ? refuseCommand : approveCommand,
  );

  // The expense is the one the address names, so neither decision draws a field for it.
  let values = $state<Record<string, FormValues>>({
    [approveCommand]: {},
    [refuseCommand]: {},
  });

  let refusal = $state<WorkbenchRefusal | undefined>(undefined);
  let refusedReason = $state<string | null>(null);

  const tones: Record<string, Record<string, StatusTone>> = {
    state: {
      Submitted: "info",
      Approved: "positive",
      Refused: "destructive",
      Reimbursed: "positive",
      Erased: "caution",
    },
  };

  const labels = $derived<WorkbenchPageLabels>({ ...screen, tones });

  async function decide(command: string, draft: FormValues): Promise<void> {
    refusal = undefined;
    if (command === approveCommand) {
      const notice = await runExpenseCommand(
        "approve",
        () => approveExpenseCommand({ expense: data.expenseId }, queryClient),
        screen.approveFailed,
      );
      if (notice !== null) {
        refusal = { command, text: notice };
        return;
      }
      await goto(recordHref);
      return;
    }
    const reason = typeof draft.reason === "string" ? draft.reason : "";
    const notice = await runExpenseCommand(
      "refuse",
      () => refuseExpenseCommand({ expense: data.expenseId, reason }, queryClient),
      screen.refuseFailed,
    );
    if (notice !== null) {
      refusal = { command, text: notice };
      return;
    }
    refusedReason = reason;
  }

  let leaving = false;
  let draftPage: { guard: (proceed: () => void) => void } | undefined = $state();

  beforeNavigate((navigation) => {
    if (leaving || navigation.willUnload || navigation.to === null || !draftPage) return;
    const target = navigation.to.url;
    navigation.cancel();
    draftPage.guard(() => {
      leaving = true;
      void goto(target).finally(() => {
        leaving = false;
      });
    });
  });
</script>

{#snippet confirmation()}
  <p role="status">{screen.refused} {refusedReason}</p>
{/snippet}

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<WorkbenchPage
  bind:this={draftPage}
  {contract}
  entryFormats={entryPointFormats}
  {labels}
  {record}
  state={pageState}
  onRetry={() => void expense.refetch()}
  backHref={recordHref}
  bind:decision
  bind:values
  {refusal}
  documentBody={refusedReason === null ? undefined : confirmation}
  onDecide={decide}
/>
