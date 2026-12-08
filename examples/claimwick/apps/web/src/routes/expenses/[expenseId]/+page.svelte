<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-record" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery, useQueryClient } from "@tanstack/svelte-query";
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import StatusBadge from "#lib/components/blocks/StatusBadge.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import * as Alert from "#lib/components/ui/alert/index.js";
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
  import type { PageProps } from "./$types";

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-record"]);

  let { data }: PageProps = $props();

  const queryClient = useQueryClient();
  const listHref = resolve("/expenses");

  const expense = createQuery(() => readExpenseQueryOptions({ expenseId: data.expenseId }));
  const record = $derived(expense.data == null ? null : toReadExpenseRecord(expense.data));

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

  const frameState = $derived(
    expense.isPending ? "loading" : expense.isError ? "error" : record == null ? "empty" : "ready",
  );
</script>

<svelte:head>
  <title>{record === null ? screen.missing : `${screen.title} ${record.expenseId}`}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame
  title={record === null ? screen.missing : `${screen.title} ${record.expenseId}`}
  state={frameState}
  backHref={listHref}
  backLabel={screen.backToList}
  emptyTitle={screen.missing}
  emptyDescription={screen.missing}
  errorMessage={screen.failed}
  onRetry={() => void expense.refetch()}
>
  {#snippet actions()}
    <Button variant="outline" href={resolve("/expenses/[expenseId]/decision", { expenseId: data.expenseId })}>{screen.commands.approveExpense}</Button>
    <Button variant="outline" href={resolve("/expenses/[expenseId]/decision", { expenseId: data.expenseId }) + "?mode=refuse"}>{screen.commands.refuseExpense}</Button>
    <Button variant="outline" disabled={busy} onclick={() => void attach()}>{screen.commands.attachReceipt}</Button>
    <Button disabled={busy} onclick={() => void reimburse()}>{screen.commands.reimburseExpense}</Button>
  {/snippet}
  {#snippet emptyAction()}
    <Button variant="outline" href={listHref}>{screen.backToList}</Button>
  {/snippet}
  {#snippet children()}
    {#if notice !== null}
      <Alert.Root variant="destructive" class="mb-3">
        <Alert.Description>{notice}</Alert.Description>
      </Alert.Root>
    {/if}
    {#if record !== null}
      <dl class="grid gap-3">
        <div class="grid gap-1">
          <dt class="text-muted-foreground text-sm">{screen.sections.expense.expenseId}</dt>
          <dd class="text-sm">{record.expenseId}</dd>
        </div>
        <div class="grid gap-1">
          <dt class="text-muted-foreground text-sm">{screen.sections.expense.submittedAt}</dt>
          <dd class="text-sm">{record.submittedAt}</dd>
        </div>
        <div class="grid gap-1">
          <dt class="text-muted-foreground text-sm">{screen.sections.expense.amount}</dt>
          <dd class="text-sm tabular-nums">{record.amount.amount} {record.amount.currency}</dd>
        </div>
        <div class="grid gap-1">
          <dt class="text-muted-foreground text-sm">{screen.sections.expense.state}</dt>
          <dd><StatusBadge label={record.state.label} tone={record.state.tone} /></dd>
        </div>
      </dl>
    {/if}
  {/snippet}
</PageFrame>
