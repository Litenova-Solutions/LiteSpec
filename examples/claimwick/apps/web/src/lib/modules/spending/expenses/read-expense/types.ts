// The record behind the Claimwick expense record page: the read expense
// shaped for the record page. The route adds the field labels from the
// dictionary; this file carries only the values.
import type { ExpenseRow, Money } from "@claimwick/api";
import { toExpenseState, type ExpenseState } from "../list-expenses/types.ts";

export type ReadExpenseRecord = {
  expenseId: string;
  description: string;
  submittedAt: string;
  amount: Money;
  state: ExpenseState;
  hasReceipt: boolean;
};

export function toReadExpenseRecord(expense: ExpenseRow | null): ReadExpenseRecord | null {
  if (expense === null) {
    return null;
  }
  return {
    expenseId: expense.expenseId,
    description: expense.description,
    submittedAt: expense.submittedAt,
    amount: expense.amount,
    state: toExpenseState(expense.state),
    hasReceipt: expense.hasReceipt,
  };
}
