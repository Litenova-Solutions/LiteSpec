// The query behind the Claimwick expense record: one key the record loader
// prefetches and the record page reads back. The detail query has no
// endpoint of its own, so the loader reads the list and keeps the row the
// record address names; an unknown identifier reads back as null, so the
// page shows its missing state.
import { listExpenses, type ExpenseRow } from "@claimwick/api";

export const readExpenseQueryKey = ["spending", "read-expense"] as const;

export type ReadExpenseQueryInput = {
  expenseId: string;
};

export function readExpenseQueryOptions(input: ReadExpenseQueryInput) {
  return {
    queryKey: [...readExpenseQueryKey, input.expenseId] as const,
    queryFn: () => loadExpense(input.expenseId),
  };
}

export async function loadExpense(expenseId: string): Promise<ExpenseRow | null> {
  const result = await listExpenses({ throwOnError: true });
  if (result.data === undefined) {
    throw result.error ?? new Error("The expense could not be read.");
  }
  return result.data.expenses.find((expense) => expense.expenseId === expenseId) ?? null;
}
