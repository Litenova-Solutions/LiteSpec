<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.new-expense" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import { ListPage } from "@claimwick/ui/floorplans";
  import { useQueryClient } from "@tanstack/svelte-query";
  import { words } from "#lib/app/i18n/en.ts";
  import { createSharedForm } from "#lib/app/ui/forms.svelte.ts";
  import {
    listExpensesQueryKey,
    submitExpenseCommand,
    submitExpenseSchema,
  } from "#lib/modules/spending/index.ts";
  import { sentenceFor } from "./refusals.ts";

  const queryClient = useQueryClient();
  const form = createSharedForm(submitExpenseSchema, { amount: "", currency: "EUR", receiptId: null });

  let files = $state<FileList | undefined>(undefined);
  let submitting = $state(false);
  let refusal = $state<string | null>(null);

  async function submit(): Promise<void> {
    form.set("receiptId", (files?.length ?? 0) > 0 ? crypto.randomUUID() : null);
    if (!form.validate()) {
      return;
    }
    submitting = true;
    refusal = null;
    try {
      const expenseId = await submitExpenseCommand(form.values);
      await queryClient.invalidateQueries({ queryKey: listExpensesQueryKey });
      await goto(`/expenses/${expenseId}`);
    } catch (error) {
      refusal = sentenceFor("submit", error, words.expenses.submitFailed);
    } finally {
      submitting = false;
    }
  }
</script>

<svelte:head>
  <title>New expense</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<ListPage title="New expense">
  <nav aria-label="Breadcrumb">
    <a href="/expenses">Expenses</a>
    <span aria-current="page">New expense</span>
  </nav>
  <p>{words.expenses.receiptRule}</p>

  <form
    aria-label="New expense"
    onsubmit={(event) => {
      event.preventDefault();
      void submit();
    }}
  >
    <label for="amount">Amount</label>
    <input id="amount" name="amount" type="text" required bind:value={form.values.amount} />
    {#if form.errors.amount}<p role="alert">{form.errors.amount}</p>{/if}

    <label for="currency">Currency</label>
    <select id="currency" name="currency" bind:value={form.values.currency}>
      <option value="EUR">EUR</option>
      <option value="USD">USD</option>
      <option value="GBP">GBP</option>
    </select>
    {#if form.errors.currency}<p role="alert">{form.errors.currency}</p>{/if}

    <label for="receipt">Receipt</label>
    <input id="receipt" name="receipt" type="file" accept="application/pdf,image/jpeg,image/png" bind:files />

    {#if refusal}
      <p role="alert">{refusal}</p>
    {/if}

    <a href="/expenses">Cancel</a>
    <button type="submit" disabled={submitting}>
      {submitting ? "Submitting expense." : "Submit Expense"}
    </button>
  </form>
</ListPage>
