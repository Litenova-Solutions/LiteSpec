<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-record" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { page } from "$app/state";
  import { ListPage } from "@claimwick/ui/floorplans";
  import { createQuery, useQueryClient } from "@tanstack/svelte-query";
  import { words } from "#lib/app/i18n/en.ts";
  import { formatMoney } from "#lib/app/ui/money.ts";
  import {
    approveExpenseCommand,
    attachReceiptCommand,
    listExpensesQueryOptions,
    refuseExpenseCommand,
    reimburseExpenseCommand,
  } from "#lib/modules/spending/index.ts";
  import { runExpenseCommand } from "./expense-commands.ts";
  import { canDecideExpense, canReimburseExpense, findExpenseById } from "./expense-view.ts";
  import type { ExpenseCommand } from "./refusals.ts";

  const expenseId = page.params.expenseId ?? "";
  const queryClient = useQueryClient();
  const expenses = createQuery(() => listExpensesQueryOptions());
  const expense = $derived(findExpenseById(expenses.data?.expenses, expenseId));
  const erasureHref = `/expenses/${expenseId}/erasure`;

  let reason = $state("");
  let attachFiles = $state<FileList | undefined>(undefined);
  let busy = $state<ExpenseCommand | null>(null);
  let notice = $state<string | null>(null);

  async function run(action: ExpenseCommand, call: () => Promise<unknown>, fallback: string): Promise<void> {
    busy = action;
    notice = null;
    notice = await runExpenseCommand(queryClient, action, call, fallback);
    busy = null;
  }
</script>

<svelte:head>
  <title>{expenseId}</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<ListPage title={expenseId}>
  <nav aria-label="Breadcrumb">
    <a href="/expenses">Expenses</a>
    <span aria-current="page">{expenseId}</span>
  </nav>
  {#if expenses.isPending}
    <p role="status">{words.expenses.recordLoading}</p>
  {:else if expenses.isError}
    <p role="alert">{words.expenses.recordFailed}</p>
  {:else if expense === null}
    <p role="alert">{words.expenses.recordMissing}</p>
    <p><a href="/expenses">Back to expenses.</a></p>
  {:else}
    <p>Status: {expense.state}</p>
    <p>Filed {expense.submittedAt}.</p>
    <section aria-label="The expense">
      <h2>The expense</h2>
      <p>Amount: {formatMoney(expense)}</p>
    </section>
    {#if canDecideExpense(expense)}
      <section aria-label="Decision">
        <h2>Decision</h2>
        <button onclick={() => void run("approve", () => approveExpenseCommand(expenseId), words.expenses.approveFailed)} disabled={busy !== null}>
          {busy === "approve" ? "Approving expense." : "Approve Expense"}
        </button>
        <form onsubmit={(event) => { event.preventDefault(); void run("refuse", () => refuseExpenseCommand(expenseId, reason), words.expenses.refuseFailed); }}>
          <label for="refuse-reason">Reason</label>
          <input id="refuse-reason" name="reason" type="text" required bind:value={reason} />
          <button type="submit" disabled={busy !== null}>
            {busy === "refuse" ? "Refusing expense." : "Refuse Expense"}
          </button>
        </form>
        <form onsubmit={(event) => { event.preventDefault(); if ((attachFiles?.length ?? 0) > 0) { void run("attach", () => attachReceiptCommand(expenseId, crypto.randomUUID()), words.expenses.attachFailed); } }}>
          <label for="receipt">Receipt</label>
          <input id="receipt" name="receipt" type="file" required accept="application/pdf,image/jpeg,image/png" bind:files={attachFiles} />
          <button type="submit" disabled={busy !== null}>
            {busy === "attach" ? "Attaching receipt." : "Attach Receipt"}
          </button>
        </form>
        {#if notice}<p role="alert">{notice}</p>{/if}
      </section>
    {/if}
    {#if canReimburseExpense(expense)}
      <section aria-label="Reimbursement">
        <h2>Reimbursement</h2>
        <button onclick={() => void run("reimburse", () => reimburseExpenseCommand(expenseId), words.expenses.reimburseFailed)} disabled={busy !== null}>
          {busy === "reimburse" ? "Reimbursing expense." : "Reimburse Expense"}
        </button>
        {#if notice}<p role="alert">{notice}</p>{/if}
      </section>
    {/if}
    <section aria-label="Personal data">
      <h2>Personal data</h2>
      <p><a href={erasureHref}>Erase personal data</a></p>
    </section>
  {/if}
</ListPage>
