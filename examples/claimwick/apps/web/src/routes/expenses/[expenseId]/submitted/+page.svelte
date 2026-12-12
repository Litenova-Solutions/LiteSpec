<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-submitted" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { createQuery } from "@tanstack/svelte-query";
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import StatusBadge from "#lib/components/blocks/StatusBadge.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import { listExpensesQueryOptions, toListExpensesRecord } from "#lib/modules/spending/index.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import type { PageProps } from "./$types";

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-submitted"]);

  let { params }: PageProps = $props();

  const expense = createQuery(() => listExpensesQueryOptions({ expenseId: params.expenseId }));
  const record = $derived(expense.data == null ? null : toListExpensesRecord(expense.data));

  const frameState = $derived(
    expense.isPending ? "loading" : expense.isError ? "error" : record == null ? "empty" : "ready",
  );
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame
  title={screen.heading}
  description={screen.body}
  state={frameState}
  emptyTitle={screen.heading}
  emptyDescription={screen.missing}
  errorMessage={screen.failed}
  onRetry={() => void expense.refetch()}
>
  {#snippet actions()}
    <Button variant="outline" href={resolve("/expenses/[expenseId]", { expenseId: params.expenseId })}>{screen.viewExpense}</Button>
    <Button href={resolve("/expenses")}>{screen.backToList}</Button>
  {/snippet}
  {#snippet emptyAction()}
    <Button variant="outline" href={resolve("/expenses")}>{screen.backToList}</Button>
  {/snippet}
  {#snippet children()}
    {#if record !== null}
      <dl class="grid gap-3">
        <div class="grid gap-1">
          <dt class="text-muted-foreground text-sm">{screen.sections.expense.description}</dt>
          <dd class="text-sm">{record.description}</dd>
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
