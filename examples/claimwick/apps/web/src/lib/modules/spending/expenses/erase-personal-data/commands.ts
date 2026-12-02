// The erasure call of the Claimwick expense record: posts the generated
// request for one decided expense.
import { erasePersonalData } from "@claimwick/api";
import type { QueryClient } from "@tanstack/svelte-query";
import { listExpensesQueryKey } from "../list-expenses/query.ts";
import { readExpenseQueryKey } from "../read-expense/query.ts";

export async function erasePersonalDataCommand(input: { expense: string }, queryClient?: QueryClient): Promise<void> {
  await erasePersonalData({ throwOnError: true, path: { expenseId: input.expense } });
  if (queryClient) {
    await queryClient.invalidateQueries({ queryKey: listExpensesQueryKey });
    await queryClient.invalidateQueries({ queryKey: readExpenseQueryKey });
  }
}
