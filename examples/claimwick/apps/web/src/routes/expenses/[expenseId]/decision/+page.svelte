<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-decision" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import { page } from "$app/state";
  import { createQuery, useQueryClient } from "@tanstack/svelte-query";
  import { Textarea, TextLink, WorkPage } from "@litespec/ui-svelte";
  import {
    approveExpenseCommand,
    readExpenseQueryOptions,
    refuseExpenseCommand,
  } from "#lib/modules/spending/index.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import { runExpenseCommand } from "../expense-commands.ts";
  import type { PageProps } from "./$types";

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-decision"]);

  let { data }: PageProps = $props();

  const queryClient = useQueryClient();
  const expense = createQuery(() => readExpenseQueryOptions({ expenseId: data.expenseId }));
  const missing = $derived(expense.isSuccess && expense.data === null);
  const mode = $derived(page.url.searchParams.get("mode") === "refuse" ? "refuse" : "approve");

  let reason = $state("");
  let busy = $state(false);
  let refused = $state(false);
  let notice = $state<string | null>(null);

  async function approve(): Promise<void> {
    busy = true;
    notice = await runExpenseCommand("approve", () => approveExpenseCommand({ expense: data.expenseId }, queryClient), screen.decision.approve.failed);
    busy = false;
    if (notice === null) await goto(`/expenses/${data.expenseId}`);
  }

  async function refuse(): Promise<void> {
    busy = true;
    refused = false;
    notice = await runExpenseCommand("refuse", () => refuseExpenseCommand({ expense: data.expenseId, reason }, queryClient), screen.decision.refuse.failed);
    busy = false;
    refused = notice === null;
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<WorkPage
  title={missing ? screen.missing : screen.title}
  activeMode={mode}
  modes={[
    {
      key: "approve",
      label: screen.decision.approve.label,
      href: `/expenses/${data.expenseId}/decision`,
      commands: [
        {
          label: screen.decision.approve.approveExpense,
          onSelect: () => void approve(),
          tone: "primary",
          disabled: busy || missing,
        },
      ],
    },
    {
      key: "refuse",
      label: screen.decision.refuse.label,
      href: `/expenses/${data.expenseId}/decision?mode=refuse`,
      commands: [
        {
          label: screen.decision.refuse.refuseExpense,
          onSelect: () => void refuse(),
          tone: "danger",
          disabled: busy || missing || reason === "",
        },
      ],
    },
  ]}
  state={expense.isPending ? "loading" : expense.isError ? "error" : "ready"}
  errorText={screen.failed}
  onRetry={() => void expense.refetch()}
>
  {#snippet modeBody(key: string)}
    {#if missing}
      <p><TextLink label={screen.backToRecord} href={`/expenses/${data.expenseId}`} /></p>
    {:else if key === "refuse"}
      {#if refused}
        <p>{screen.decision.refuse.refused} {reason}</p>
      {:else}
        <Textarea
          id="decision-reason"
          label={screen.decision.refuse.reason}
          value={reason}
          onInput={(value) => (reason = value)}
          required
          disabled={busy}
        />
      {/if}
    {/if}
    {#if notice !== null}
      <p role="alert">{notice}</p>
    {/if}
  {/snippet}
</WorkPage>
