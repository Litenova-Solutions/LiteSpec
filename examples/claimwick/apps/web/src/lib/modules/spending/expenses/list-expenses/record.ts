// The record behind the Claimwick expense record page: the listed expense
// the record route asks for, shaped for the record page. The list loader
// scopes its answer to the record address the route passes, so the first row
// is the record, and an empty answer reads back as null for the missing
// state. The route adds the field labels from the dictionary; this file
// carries only the values.
import type { ListExpensesResponse } from "@claimwick/api";
import type { MoneyValue, StateValue } from "@litespec/ui-svelte";
import { toExpenseState } from "./rows.ts";

export type ListExpensesRecord = {
  expenseId: string;
  submittedAt: string;
  amount: MoneyValue;
  state: StateValue;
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
