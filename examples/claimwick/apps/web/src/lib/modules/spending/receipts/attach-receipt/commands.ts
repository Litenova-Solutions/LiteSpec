// The attach call of the Claimwick expense record: posts the generated
// request with the receipt and expense identifiers.
import { attachReceipt } from "@claimwick/api";
import type { QueryClient } from "@tanstack/svelte-query";
import { listExpensesQueryKey } from "../../expenses/list-expenses/query.ts";
import { readExpenseQueryKey } from "../../expenses/read-expense/query.ts";

export async function attachReceiptCommand(input: { expense: string; receipt: string }, queryClient?: QueryClient): Promise<void> {
  await attachReceipt({ throwOnError: true, query: { receiptId: input.receipt, expenseId: input.expense } });
  if (queryClient) {
    await queryClient.invalidateQueries({ queryKey: listExpensesQueryKey });
    await queryClient.invalidateQueries({ queryKey: readExpenseQueryKey });
  }
}
