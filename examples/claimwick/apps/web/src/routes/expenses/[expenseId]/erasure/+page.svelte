<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-erasure" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import { page } from "$app/state";
  import { useQueryClient } from "@tanstack/svelte-query";
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import ConfirmDialog from "#lib/components/blocks/ConfirmDialog.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import { erasePersonalDataCommand, runExpenseCommand } from "#lib/modules/spending/index.ts";
  import { screens } from "#lib/app/screen-contracts.generated.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["expense-erasure"]);
  const contract = screens["screen/claimwick-app.expense-erasure"];

  const expenseId = $derived(page.params.expenseId ?? "");
  const recordHref = $derived(
    contract.leadsTo["screen/claimwick-app.expense-record"]?.({ expenseId }) ?? `/expenses/${expenseId}`,
  );

  const queryClient = useQueryClient();
  let confirmOpen = $state(false);
  let pending = $state(false);
  let failed = $state<string | null>(null);

  async function erase(): Promise<void> {
    pending = true;
    failed = null;
    const sentence = await runExpenseCommand(
      "erase",
      () => erasePersonalDataCommand({ expense: expenseId }, queryClient),
      screen.failed,
    );
    pending = false;
    if (sentence === null) {
      confirmOpen = false;
      await goto(recordHref);
    } else {
      failed = sentence;
    }
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame title={screen.title} state="ready" backHref={recordHref} backLabel={screen.cancelTo}>
  {#snippet children()}
    <p class="max-w-prose text-sm">{screen.details}</p>
    <dl class="mt-4 grid max-w-prose gap-3">
      <div class="grid gap-1">
        <dt class="text-muted-foreground text-sm">{screen.sections.expense.expense}</dt>
        <dd class="text-sm">{expenseId}</dd>
      </div>
    </dl>
    <div class="mt-4">
      <Button variant="destructive" onclick={() => (confirmOpen = true)}>{screen.command}</Button>
    </div>
    <ConfirmDialog
      bind:open={confirmOpen}
      title={screen.dialog.title}
      description={screen.dialog.description}
      confirmLabel={screen.dialog.confirm}
      cancelLabel={screen.dialog.cancel}
      variant="destructive"
      {pending}
      error={failed}
      onConfirm={() => void erase()}
    />
  {/snippet}
</PageFrame>
