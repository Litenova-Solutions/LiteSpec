<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-erasure" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import { page } from "$app/state";
  import { useQueryClient } from "@tanstack/svelte-query";
  import ConfirmDialog from "#lib/components/blocks/ConfirmDialog.svelte";
  import FormPage from "#lib/components/blocks/FormPage.svelte";
  import type { FormValues } from "#lib/components/blocks/template-helpers.js";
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

  // The expense is the route's own record: the route supplies it, so the form has no field for it.
  let values = $state<FormValues>({});

  const queryClient = useQueryClient();
  let confirmOpen = $state(false);
  let pending = $state(false);
  let failed = $state<string | null>(null);

  function openConfirm(): void {
    failed = null;
    confirmOpen = true;
  }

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

<FormPage
  contract={contract}
  entryFormats={{ money: "code-and-the-currency-s-own-decimals" }}
  labels={screen}
  bind:values
  backHref={recordHref}
  onSubmit={openConfirm}
/>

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
