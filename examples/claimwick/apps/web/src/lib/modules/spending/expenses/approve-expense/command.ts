// The approve call of the Claimwick expense record: posts the generated
// request for one expense identifier.
import { approveExpense } from "@claimwick/api";
import type { QueryClient } from "@tanstack/svelte-query";
import { listExpensesQueryKey } from "../list-expenses/query.ts";
import { readExpenseQueryKey } from "../read-expense/query.ts";

export async function approveExpenseCommand(input: { expense: string }, queryClient?: QueryClient): Promise<void> {
  await approveExpense({ throwOnError: true, path: { expenseId: input.expense } });
  if (queryClient) {
    await queryClient.invalidateQueries({ queryKey: listExpensesQueryKey });
    await queryClient.invalidateQueries({ queryKey: readExpenseQueryKey });
  }
}
