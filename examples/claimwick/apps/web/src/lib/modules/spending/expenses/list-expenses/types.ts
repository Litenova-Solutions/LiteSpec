// The rows of the Claimwick expense list: one display row per stored
// expense, newest first. Each state carries the badge tone the record page
// renders beside the label, so the list and the record name each state once.
import type { ExpenseRow, ListExpensesResponse } from "@claimwick/api";

export type ExpenseStateTone = "info" | "positive" | "destructive" | "caution";

export type ExpenseState = {
  label: string;
  tone: ExpenseStateTone;
};

export type ListExpensesRow = {
  expenseId: string;
  submittedAt: string;
  amount: { amount: string; currency: string };
  state: ExpenseState;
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

export function toExpenseState(state: string): ExpenseState {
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

// The record behind the Claimwick expense record page: the listed expense
// the record route asks for, shaped for the record page. The list loader
// scopes its answer to the record address the route passes, so the first row
// is the record, and an empty answer reads back as null for the missing
// state. The route adds the field labels from the dictionary; this file
// carries only the values.
export type ListExpensesRecord = {
  expenseId: string;
  submittedAt: string;
  amount: { amount: string; currency: string };
  state: ExpenseState;
};

export function toListExpensesRecord(response: ListExpensesResponse): ListExpensesRecord | null {
  const found = response.expenses[0];
  if (found === undefined) {
    return null;
  }
  return {
    expenseId: found.expenseId,
    submittedAt: found.submittedAt,
    amount: { amount: found.amount, currency: found.currency },
    state: toExpenseState(found.state),
  };
}
