// The input shape of the Claimwick expense form, validated by the shared
// form creator. It extends the generated request model with the app rule
// that the amount carries at most two decimals.
import { z } from "zod";

export const submitExpenseSchema = z.object({
  description: z.string().trim().min(1, "Describe what the expense was for."),
  amount: z.string().regex(/^\d+(\.\d{1,2})?$/, "Enter the amount as digits with at most two decimals."),
  currency: z.string().length(3, "Pick the three-letter currency code."),
  receiptId: z.string().nullable(),
});

export type SubmitExpenseInput = z.infer<typeof submitExpenseSchema>;
