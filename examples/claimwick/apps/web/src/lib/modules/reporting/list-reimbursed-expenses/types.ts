// The rows of the Claimwick reimbursements report: one display row per
// reimbursed expense, newest first. The endpoint sends the amount as a decimal
// number; the row carries it as the record's money value, so the table aligns
// it the same way as the expense list.
import type { ListReimbursedExpensesResponse, Money, ReimbursedExpenseRow } from "@claimwick/api";

export type ReimbursedExpenseDisplayRow = {
  expenseId: string;
  employeeId: string | null;
  reimbursedAt: string;
  amount: Money;
};

export function toReimbursedExpenseRows(response: ListReimbursedExpensesResponse): ReimbursedExpenseDisplayRow[] {
  return response.expenses.map((row: ReimbursedExpenseRow) => ({
    expenseId: row.expenseId,
    employeeId: row.employeeId,
    reimbursedAt: row.reimbursedAt,
    amount: { amount: String(row.amount), currency: row.currency },
  }));
}
