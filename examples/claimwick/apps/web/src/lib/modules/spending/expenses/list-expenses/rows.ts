// The rows of the Claimwick expense list: one display row per stored
// expense, newest first. Each column field holds the package shape its table
// kind names, so the route passes rows and columns without formatting.
import type { ExpenseRow } from "@claimwick/api";
import type { MoneyValue, StateValue } from "@litespec/ui-svelte";

export type ListExpensesRow = {
  expenseId: string;
  submittedAt: string;
  amount: MoneyValue;
  state: StateValue;
  hasReceipt: boolean;
};

export function toListExpensesRows(expenses: ExpenseRow[]): ListExpensesRow[] {
  return expenses.map((expense) => ({
    expenseId: expense.expenseId,
    submittedAt: expense.submittedAt,
    amount: { amount: expense.amount, currency: expense.currency },
    state: toExpenseState(expense.state),
    hasReceipt: expense.hasReceipt,
  }));
}

export function toExpenseState(state: string): StateValue {
  if (state === "Submitted") {
    return { label: "Submitted", tone: "info" };
  }
  if (state === "Approved") {
    return { label: "Approved", tone: "positive" };
  }
  if (state === "Reimbursed") {
    return { label: "Reimbursed", tone: "positive" };
  }
  if (state === "Refused") {
    return { label: "Refused", tone: "destructive" };
  }
  if (state === "Erased") {
    return { label: "Erased", tone: "caution" };
  }
  return { label: state, tone: "info" };
}
