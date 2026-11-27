// The reimburse call of the Claimwick expense record: posts the generated
// request for one approved expense.
import { reimburseExpense } from "@claimwick/api";

export async function reimburseExpenseCommand(expenseId: string): Promise<void> {
  await reimburseExpense({ throwOnError: true, path: { expenseId } });
}
