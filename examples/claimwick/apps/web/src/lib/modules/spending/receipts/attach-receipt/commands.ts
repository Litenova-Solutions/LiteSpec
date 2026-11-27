// The attach call of the Claimwick expense record: posts the generated
// request with the receipt and expense identifiers.
import { attachReceipt } from "@claimwick/api";

export async function attachReceiptCommand(expenseId: string, receiptId: string): Promise<void> {
  await attachReceipt({ throwOnError: true, query: { receiptId, expenseId } });
}
