<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.new-expense" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import { useQueryClient } from "@tanstack/svelte-query";
  import PageFrame from "#lib/components/blocks/PageFrame.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
  import { Input } from "#lib/components/ui/input/index.js";
  import { Label } from "#lib/components/ui/label/index.js";
  import { sentenceFor, submitExpenseCommand, submitExpenseSchema } from "#lib/modules/spending/index.ts";
  import { createSharedForm } from "#lib/app/ui/forms.svelte.ts";
  import { resolve } from "$app/paths";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";

  const words = readerWords();
  const screen = $derived(words.current.screens["new-expense"]);

  const queryClient = useQueryClient();
  const form = createSharedForm(submitExpenseSchema, { description: "", amount: "", currency: "", receiptId: null });
  let receipt = $state("");

  let failed = $state<string | null>(null);
  let submitting = $state(false);

  async function submit(): Promise<void> {
    form.set("receiptId", receipt === "" ? null : receipt);
    if (!form.validate()) return;
    submitting = true;
    failed = null;
    try {
      const expenseId = await submitExpenseCommand(
        { description: form.values.description, amount: form.values.amount, currency: form.values.currency, receiptId: form.values.receiptId },
        queryClient,
      );
      await goto(resolve("/expenses/[expenseId]/submitted", { expenseId }));
    } catch (error) {
      failed = sentenceFor("submit", error, screen.failed);
    } finally {
      submitting = false;
    }
  }
</script>

<svelte:head>
  <title>{screen.title}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<PageFrame title={screen.title} state="ready" backHref={resolve("/expenses")} backLabel={screen.cancelTo}>
  {#snippet children()}
    <form
      class="grid max-w-md gap-4"
      onsubmit={(event) => {
        event.preventDefault();
        void submit();
      }}
    >
      <div class="grid gap-2">
        <Label for="new-description">{screen.sections.expense.description}</Label>
        <Input
          id="new-description"
          value={form.values.description}
          oninput={(event) => form.set("description", event.currentTarget.value)}
          aria-invalid={form.errors.description == null ? undefined : true}
        />
        {#if form.errors.description != null}<p class="text-destructive text-sm">{form.errors.description}</p>{/if}
      </div>
      <div class="grid gap-2">
        <Label for="new-amount">{screen.sections.expense.amount}</Label>
        <Input
          id="new-amount"
          value={form.values.amount}
          oninput={(event) => form.set("amount", event.currentTarget.value)}
          aria-invalid={form.errors.amount == null ? undefined : true}
        />
        {#if form.errors.amount != null}<p class="text-destructive text-sm">{form.errors.amount}</p>{/if}
      </div>
      <div class="grid gap-2">
        <Label for="new-currency">{screen.sections.expense.currency}</Label>
        <Input
          id="new-currency"
          value={form.values.currency}
          maxlength={3}
          oninput={(event) => form.set("currency", event.currentTarget.value.toUpperCase())}
          aria-invalid={form.errors.currency == null ? undefined : true}
        />
        {#if form.errors.currency != null}<p class="text-destructive text-sm">{form.errors.currency}</p>{/if}
      </div>
      <div class="grid gap-2">
        <Label for="new-receipt">{screen.sections.expense.receipt}</Label>
        <Input
          id="new-receipt"
          value={receipt}
          oninput={(event) => (receipt = event.currentTarget.value)}
        />
      </div>
      {#if failed !== null}
        <p role="alert" class="text-destructive text-sm">{failed}</p>
      {/if}
      <div class="flex gap-2">
        <Button type="submit" disabled={submitting}>{screen.command}</Button>
        <Button variant="outline" href={resolve("/expenses")}>{screen.cancelTo}</Button>
      </div>
    </form>
  {/snippet}
</PageFrame>
