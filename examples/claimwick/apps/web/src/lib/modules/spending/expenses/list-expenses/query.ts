// The query behind the Claimwick expense list: one key the route loader
// prefetches and the page reads back. The signed-in employee comes from
// verified claims, so the input carries only the values the route sets: the
// list filter and the record address the record route passes.
import { listExpenses } from "@claimwick/api";

export const listExpensesQueryKey = ["spending", "list-expenses"] as const;

export type ListExpensesQueryInput = {
  state?: string;
  expenseId?: string;
};

export function listExpensesQueryOptions(input?: ListExpensesQueryInput) {
  return {
    queryKey: [...listExpensesQueryKey, input?.state ?? null, input?.expenseId ?? null] as const,
    queryFn: () => loadExpenses(input),
  };
}

export async function loadExpenses(input?: ListExpensesQueryInput) {
  const result = await listExpenses({ throwOnError: true });
  if (result.data === undefined) {
    throw result.error ?? new Error("The expenses could not be read.");
  }
  const expenses = result.data.expenses;
  if (input?.expenseId !== undefined && input.expenseId !== "") {
    return { expenses: expenses.filter((expense) => expense.expenseId === input.expenseId) };
  }
  if (input?.state !== undefined && input.state !== "") {
    return { expenses: expenses.filter((expense) => expense.state === input.state) };
  }
  return { expenses };
}
