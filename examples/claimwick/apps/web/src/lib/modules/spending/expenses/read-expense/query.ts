// The query behind the Claimwick expense record and decision pages: one key
// the record loader prefetches and both pages read back. An unknown
// identifier answers 404, which reads back as null so the page shows its
// missing state; any other failure is thrown.
import { readExpense, type ReadExpenseResponse } from "@claimwick/api";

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

async function loadExpense(expenseId: string): Promise<ReadExpenseResponse | null> {
  const result = await readExpense({ path: { expenseId } });
  if (result.response.status === 404) {
    return null;
  }
  if (result.data === undefined) {
    throw result.error;
  }
  return result.data;
}
