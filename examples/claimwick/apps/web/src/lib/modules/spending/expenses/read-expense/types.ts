// The record behind the Claimwick expense record and decision pages: the read
// expense shaped for those pages. The route adds the field labels from the
// dictionary; this file carries only the values.
import type { Money, ReadExpenseResponse } from "@claimwick/api";
import { toExpenseState, type ExpenseState } from "../list-expenses/types.ts";

export type ReadExpenseRecord = {
  expenseId: string;
  description: string;
  submittedAt: string;
  amount: Money;
  state: ExpenseState;
};

export function toReadExpenseRecord(expense: ReadExpenseResponse | null): ReadExpenseRecord | null {
  if (expense === null) {
    return null;
  }
  return {
    expenseId: expense.expenseId,
    description: expense.description,
    submittedAt: expense.submittedAt,
    amount: expense.amount,
    state: toExpenseState(expense.state),
  };
}
