// The refuse call of the Claimwick expense record: posts the generated
// request with the manager's reason.
import { refuseExpense } from "@claimwick/api";
import type { QueryClient } from "@tanstack/svelte-query";
import { listExpensesQueryKey } from "../list-expenses/query.ts";
import { readExpenseQueryKey } from "../read-expense/query.ts";

export async function refuseExpenseCommand(input: { expense: string; reason: string }, queryClient?: QueryClient): Promise<void> {
  await refuseExpense({ throwOnError: true, path: { expenseId: input.expense }, query: { reason: input.reason } });
  if (queryClient) {
    await queryClient.invalidateQueries({ queryKey: listExpensesQueryKey });
    await queryClient.invalidateQueries({ queryKey: readExpenseQueryKey });
  }
}
