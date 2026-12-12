// The input shape of the Claimwick receipt threshold form, validated by the
// shared form creator. The amount carries at most two decimals, as the
// expense amount does; a negative threshold is refused by the server.
import { z } from "zod";

export const changeReceiptThresholdSchema = z.object({
  amount: z.string().regex(/^\d+(\.\d{1,2})?$/, "Enter the amount as digits with at most two decimals."),
  currency: z.string().length(3, "Pick the three-letter currency code."),
});

export type ChangeReceiptThresholdForm = z.infer<typeof changeReceiptThresholdSchema>;
