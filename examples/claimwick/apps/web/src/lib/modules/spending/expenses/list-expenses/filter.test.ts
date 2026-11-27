import { expect, test } from "vitest";
import { expenseStates, filterExpensesByState, toExpenseListRows } from "./filter.ts";

const rows = toExpenseListRows([
  { expenseId: "e1", amount: "25.00", currency: "EUR", state: "Submitted", submittedAt: "2026-11-20" },
  { expenseId: "e2", amount: "10.00", currency: "EUR", state: "Approved", submittedAt: "2026-11-21" },
  { expenseId: "e3", amount: "7.50", currency: "EUR", state: "Submitted", submittedAt: "2026-11-22" },
]);

test("maps each expense to one row with its code amount", () => {
  expect(rows.map((row) => row.amount)).toEqual(["EUR 25.00", "EUR 10.00", "EUR 7.50"]);
});

test("an empty filter keeps every row", () => {
  expect(filterExpensesByState(rows, null)).toHaveLength(3);
  expect(filterExpensesByState([], "Submitted")).toEqual([]);
});

test("an unknown state selects nothing", () => {
  expect(filterExpensesByState(rows, "Reimbursed")).toEqual([]);
  expect(expenseStates([])).toEqual([]);
  expect(filterExpensesByState(rows, "Submitted").map((row) => row.expenseId)).toEqual(["e1", "e3"]);
});
