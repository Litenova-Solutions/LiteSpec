// The pure view logic of the Claimwick expense record: the page renders
// through these functions, so unit tests reach the mapping without rendering.
import type { ExpenseRow } from "@claimwick/api";

export function findExpenseById(expenses: ExpenseRow[] | undefined, expenseId: string): ExpenseRow | null {
  return expenses?.find((row) => row.expenseId === expenseId) ?? null;
}

export function canDecideExpense(expense: ExpenseRow | null): boolean {
  return expense?.state === "Submitted";
}

export function canReimburseExpense(expense: ExpenseRow | null): boolean {
  return expense?.state === "Approved";
}
