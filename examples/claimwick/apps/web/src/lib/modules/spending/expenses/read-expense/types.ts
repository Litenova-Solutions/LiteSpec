// The record behind the Claimwick expense record page: the read expense
// shaped for the record page. The route adds the field labels from the
// dictionary; this file carries only the values.
import type { ExpenseRow } from "@claimwick/api";
import type { StateValue } from "@litespec/ui-svelte";
import { toExpenseState } from "../list-expenses/types.ts";

export type ReadExpenseRecord = {
  expenseId: string;
  state: StateValue;
};

export function toReadExpenseRecord(expense: ExpenseRow | null): ReadExpenseRecord | null {
  if (expense === null) {
    return null;
  }
  return {
    expenseId: expense.expenseId,
    state: toExpenseState(expense.state),
  };
}
