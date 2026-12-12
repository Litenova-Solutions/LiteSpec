// The submit call of the Claimwick expense form: validates the shared form
// and posts the generated request, returning the new expense identifier.
import { submitExpense } from "@claimwick/api";
import type { QueryClient } from "@tanstack/svelte-query";
import type { SubmitExpenseInput } from "./types.ts";
import { listExpensesQueryKey } from "../list-expenses/query.ts";
import { readExpenseQueryKey } from "../read-expense/query.ts";

export async function submitExpenseCommand(input: SubmitExpenseInput, queryClient?: QueryClient): Promise<string> {
  const result = await submitExpense({
    throwOnError: true,
    body: { description: input.description, amount: input.amount, currency: input.currency, receiptId: input.receiptId },
  });
  if (queryClient) {
    await queryClient.invalidateQueries({ queryKey: listExpensesQueryKey });
    await queryClient.invalidateQueries({ queryKey: readExpenseQueryKey });
  }
  return result.expenseId;
}
