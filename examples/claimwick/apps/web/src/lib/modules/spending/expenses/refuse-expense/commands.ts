// The refuse call of the Claimwick expense record: posts the generated
// request with the manager's reason.
import { refuseExpense } from "@claimwick/api";

export async function refuseExpenseCommand(expenseId: string, reason: string): Promise<void> {
  await refuseExpense({ throwOnError: true, path: { expenseId }, query: { reason } });
}
