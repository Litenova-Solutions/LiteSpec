// The approve call of the Claimwick expense record: posts the generated
// request for one expense identifier.
import { approveExpense } from "@claimwick/api";

export async function approveExpenseCommand(expenseId: string): Promise<void> {
  await approveExpense({ throwOnError: true, path: { expenseId } });
}
