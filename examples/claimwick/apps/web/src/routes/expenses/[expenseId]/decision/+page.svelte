<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-decision" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import { page } from "$app/state";
  import { createQuery, useQueryClient } from "@tanstack/svelte-query";
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import { Label } from "#lib/components/ui/label/index.js";
  import { Textarea } from "#lib/components/ui/textarea/index.js";
  import {
    approveExpenseCommand,
    readExpenseQueryOptions,
    refuseExpenseCommand,
    runExpenseCommand,
  } from "#lib/modules/spending/index.ts";
  import type { ExpenseCommand } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import type { PageProps } from "./$types";

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-decision"]);

  let { data }: PageProps = $props();

  const recordHref = $derived(resolve("/expenses/[expenseId]", { expenseId: data.expenseId }));

  const queryClient = useQueryClient();
  const expense = createQuery(() => readExpenseQueryOptions({ expenseId: data.expenseId }));
  const missing = $derived(expense.isSuccess && expense.data === null);
  const mode = $derived(page.url.searchParams.get("mode") === "refuse" ? "refuse" : "approve");

  let reason = $state("");
  let busy = $state(false);
  let refused = $state(false);
  let notice = $state<string | null>(null);

  async function decide(kind: ExpenseCommand, failed: string): Promise<void> {
    busy = true;
    if (kind === "refuse") refused = false;
    const call =
      kind === "approve"
        ? () => approveExpenseCommand({ expense: data.expenseId }, queryClient)
        : () => refuseExpenseCommand({ expense: data.expenseId, reason }, queryClient);
    notice = await runExpenseCommand(kind, call, failed);
    busy = false;
    if (notice !== null) return;
    if (kind === "approve") await goto(resolve("/expenses/[expenseId]", { expenseId: data.expenseId }));
    else refused = true;
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame
  title={missing ? screen.missing : screen.title}
  state={expense.isPending ? "loading" : expense.isError ? "error" : missing ? "empty" : "ready"}
  backHref={recordHref}
  backLabel={screen.backToRecord}
  emptyTitle={screen.missing}
  emptyDescription={screen.missing}
  errorMessage={screen.failed}
  onRetry={() => void expense.refetch()}
>
  {#snippet emptyAction()}
    <Button variant="outline" href={recordHref}>{screen.backToRecord}</Button>
  {/snippet}
  {#snippet children()}
    <div class="mb-4 flex gap-1.5" role="group" aria-label={screen.title}>
      <Button variant={mode === "approve" ? "secondary" : "ghost"} size="sm" href={resolve("/expenses/[expenseId]/decision", { expenseId: data.expenseId })}>{screen.decision.approve.label}</Button>
      <Button variant={mode === "refuse" ? "secondary" : "ghost"} size="sm" href={resolve("/expenses/[expenseId]/decision", { expenseId: data.expenseId }) + "?mode=refuse"}>{screen.decision.refuse.label}</Button>
    </div>
    {#if mode === "refuse"}
      {#if refused}
        <p>{screen.decision.refuse.refused} {reason}</p>
      {:else}
        <div class="grid max-w-md gap-2">
          <Label for="decision-reason">{screen.decision.refuse.reason}</Label>
          <Textarea id="decision-reason" value={reason} oninput={(event) => (reason = event.currentTarget.value)} required disabled={busy} />
        </div>
        <div class="mt-3">
          <Button variant="destructive" disabled={busy || reason === ""} onclick={() => void decide("refuse", screen.decision.refuse.failed)}>{screen.decision.refuse.refuseExpense}</Button>
        </div>
      {/if}
    {:else}
      <div class="mt-1">
        <Button disabled={busy || missing} onclick={() => void decide("approve", screen.decision.approve.failed)}>{screen.decision.approve.approveExpense}</Button>
      </div>
    {/if}
    {#if notice !== null}<p role="alert" class="text-destructive mt-3 text-sm">{notice}</p>{/if}
  {/snippet}
</PageFrame>
