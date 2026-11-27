// The query behind the Claimwick expense list: one key the route loader
// prefetches and the page reads back. Keys and options come from the
// generated product package; this slice re-exports them for routes.
import { listExpenses } from "@claimwick/api";

export const listExpensesQueryKey = ["spending", "list-expenses"] as const;

export function listExpensesQueryOptions() {
  return {
    queryKey: listExpensesQueryKey,
    queryFn: () => listExpenses({ throwOnError: true }),
  };
}
