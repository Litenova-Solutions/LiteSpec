// The pure row logic of the Claimwick expense list: the page renders through
// these functions, so unit tests reach the mapping without rendering.
import type { ExpenseRow } from "@claimwick/api";
import { formatMoney } from "#lib/app/ui/money.ts";

export type ExpenseListRow = {
  expenseId: string;
  submittedAt: string;
  amount: string;
  state: string;
};

export function toExpenseListRows(expenses: ExpenseRow[]): ExpenseListRow[] {
  return expenses.map((expense) => ({
    expenseId: expense.expenseId,
    submittedAt: expense.submittedAt,
    amount: formatMoney(expense),
    state: expense.state,
  }));
}

export function expenseStates(expenses: ExpenseRow[]): string[] {
  return [...new Set(expenses.map((expense) => expense.state))].sort();
}

export function filterExpensesByState(rows: ExpenseListRow[], state: string | null): ExpenseListRow[] {
  if (state === null || state === "") {
    return rows;
  }
  return rows.filter((row) => row.state === state);
}
