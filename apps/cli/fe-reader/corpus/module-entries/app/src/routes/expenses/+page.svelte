<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/web.expense-composer" } as const satisfies LiteSpecMark;
</script>

<script lang="ts">
  import { loadExpenses, expensesQueryKey, submitExpenseCommand, receiptQueryKey } from "#lib/modules/spending/index.ts";
  import { type ExpenseFilter, formatFilter } from "#lib/modules/spending/index.ts";
  import { readerWords } from "#lib/app/words-reader.svelte.ts";
  import type { ExpenseDraft } from "#lib/modules/spending/index.ts";

  const words = readerWords();
  const key = expensesQueryKey;
  const receiptKey = receiptQueryKey;
  const rowsPromise = loadExpenses();
  const submitPromise = submitExpenseCommand();
  const label = formatFilter({ text: "all" } satisfies ExpenseFilter);
  const draft: ExpenseDraft = { note: label };
</script>

<h1>Expenses</h1>
