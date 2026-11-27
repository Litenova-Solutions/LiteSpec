// The erasure call of the Claimwick expense record: posts the generated
// request for one decided expense.
import { erasePersonalData } from "@claimwick/api";

export async function erasePersonalDataCommand(expenseId: string): Promise<void> {
  await erasePersonalData({ throwOnError: true, path: { expenseId } });
}
