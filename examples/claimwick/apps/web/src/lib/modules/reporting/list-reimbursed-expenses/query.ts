// The query behind the Claimwick reimbursements report: one key the route
// reads back. The use case takes no input, so the key is fixed.
import { listReimbursedExpenses } from "@claimwick/api";

export const listReimbursedExpensesQueryKey = ["reporting", "list-reimbursed-expenses"] as const;

export function listReimbursedExpensesQueryOptions() {
  return {
    queryKey: listReimbursedExpensesQueryKey,
    queryFn: () => listReimbursedExpenses({ throwOnError: true }),
  };
}
