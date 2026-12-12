// The change call of the Claimwick settings page: sends the receipt
// threshold with its currency as query values, as the endpoint takes them.
// The company policy holds one threshold, so the call takes no identifier.
import { changeReceiptThreshold } from "@claimwick/api";

export type ChangeReceiptThresholdInput = {
  amount: string;
  currency: string;
};

export async function changeReceiptThresholdCommand(input: ChangeReceiptThresholdInput): Promise<void> {
  await changeReceiptThreshold({
    throwOnError: true,
    query: { threshold: input.amount, currency: input.currency },
  });
}
