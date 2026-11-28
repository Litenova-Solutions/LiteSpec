<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/claimwick-app.expense-decision" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { goto } from "$app/navigation";
  import { page } from "$app/state";
  import { ListPage } from "@claimwick/ui/floorplans";
  import { useQueryClient } from "@tanstack/svelte-query";
  import { words } from "#lib/app/i18n/en.ts";
  import { approveExpenseCommand, refuseExpenseCommand } from "#lib/modules/spending/index.ts";
  import { runExpenseCommand } from "../expense-commands.ts";
  import type { ExpenseCommand } from "../refusals.ts";

  const expenseId = page.params.expenseId ?? "";
  const queryClient = useQueryClient();

  let mode = $state<"approve" | "refuse">("approve");
  let reason = $state("");
  let busy = $state<ExpenseCommand | null>(null);
  let notice = $state<string | null>(null);

  async function run(action: ExpenseCommand, call: () => Promise<unknown>, fallback: string): Promise<void> {
    busy = action;
    notice = await runExpenseCommand(queryClient, action, call, fallback);
    busy = null;
    if (notice === null) await goto(`/expenses/${expenseId}`);
  }
</script>

<svelte:head>
  <title>Expense decision</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<ListPage title="Expense decision">
  <nav aria-label="Breadcrumb">
    <a href="/expenses">Expenses</a>
    <a href={`/expenses/${expenseId}`}>{expenseId}</a>
    <span aria-current="page">Decision</span>
  </nav>

  <section aria-label="Decision">
    <h2>Decision</h2>
    <div role="group" aria-label="Decision branch">
      <button aria-pressed={mode === "approve"} onclick={() => (mode = "approve")}>Approve</button>
      <button aria-pressed={mode === "refuse"} onclick={() => (mode = "refuse")}>Refuse</button>
    </div>
    {#if mode === "approve"}
      <button onclick={() => void run("approve", () => approveExpenseCommand(expenseId), words.expenses.approveFailed)} disabled={busy !== null}>
        {busy === "approve" ? "Approving expense." : "Approve Expense"}
      </button>
    {:else}
      <form onsubmit={(event) => { event.preventDefault(); void run("refuse", () => refuseExpenseCommand(expenseId, reason), words.expenses.refuseFailed); }}>
        <label for="decision-reason">Reason</label>
        <input id="decision-reason" name="reason" type="text" required bind:value={reason} />
        <button type="submit" disabled={busy !== null}>
          {busy === "refuse" ? "Refusing expense." : "Refuse Expense"}
        </button>
      </form>
    {/if}
    {#if notice}
      <p role="alert">{notice}</p>
    {/if}
  </section>
</ListPage>
