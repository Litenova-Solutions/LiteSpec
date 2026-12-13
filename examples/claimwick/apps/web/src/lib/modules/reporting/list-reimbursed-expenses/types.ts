// The rows of the Claimwick reimbursements report: one display row per
// reimbursed expense, newest first. The endpoint sends the amount as a decimal
// number; the row carries it as a decimal string beside its currency, so the
// report's quantity column sums it exactly.
import type { ListReimbursedExpensesResponse, ReimbursedExpenseRow } from "@claimwick/api";

export type ReimbursedExpenseDisplayRow = {
  expenseId: string;
  employeeId: string | null;
  amount: string;
  currency: string;
  reimbursedAt: string;
};

export function toReimbursedExpenseRows(response: ListReimbursedExpensesResponse): ReimbursedExpenseDisplayRow[] {
  return response.expenses.map((row: ReimbursedExpenseRow) => ({
    expenseId: row.expenseId,
    employeeId: row.employeeId,
    amount: String(row.amount),
    currency: row.currency,
    reimbursedAt: row.reimbursedAt,
  }));
}
