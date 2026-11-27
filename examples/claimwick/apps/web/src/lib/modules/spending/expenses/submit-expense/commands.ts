// The submit call of the Claimwick expense form: validates the shared form
// and posts the generated request, returning the new expense identifier.
import { submitExpense } from "@claimwick/api";
import type { SubmitExpenseInput } from "./schema.ts";

export async function submitExpenseCommand(input: SubmitExpenseInput): Promise<string> {
  const result = await submitExpense({
    throwOnError: true,
    body: { amount: input.amount, currency: input.currency, receiptId: input.receiptId },
  });
  return result.expenseId;
}
