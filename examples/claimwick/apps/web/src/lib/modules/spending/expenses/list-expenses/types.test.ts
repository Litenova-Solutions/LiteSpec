import { expect, test } from "vitest";
import { toExpenseState, toListExpensesRows, toListExpensesRecord } from "./types.ts";

const rows = toListExpensesRows([
  { expenseId: "e1", description: "Taxi to client visit", amount: { amount: "25.00", currency: "EUR" }, state: "Submitted", submittedAt: "2026-11-20", hasReceipt: true },
  { expenseId: "e2", description: "Hotel night in Utrecht", amount: { amount: "10.00", currency: "EUR" }, state: "Approved", submittedAt: "2026-11-21", hasReceipt: false },
  { expenseId: "e3", description: "Lunch with the supplier", amount: { amount: "7.50", currency: "EUR" }, state: "Submitted", submittedAt: "2026-11-22", hasReceipt: true },
]);

test("maps each expense to one row with package value shapes", () => {
  expect(rows.map((row) => row.expenseId)).toEqual(["e1", "e2", "e3"]);
  expect(rows.map((row) => row.description)).toEqual(["Taxi to client visit", "Hotel night in Utrecht", "Lunch with the supplier"]);
  expect(rows.map((row) => row.amount)).toEqual([
    { amount: "25.00", currency: "EUR" },
    { amount: "10.00", currency: "EUR" },
    { amount: "7.50", currency: "EUR" },
  ]);
  expect(rows.map((row) => row.state)).toEqual([
    { label: "Submitted", tone: "info" },
    { label: "Approved", tone: "positive" },
    { label: "Submitted", tone: "info" },
  ]);
  expect(rows.map((row) => row.submittedAt)).toEqual(["2026-11-20", "2026-11-21", "2026-11-22"]);
  expect(rows.map((row) => row.hasReceipt)).toEqual([true, false, true]);
});

test("an unknown state keeps its word on the fallback tone", () => {
  expect(toExpenseState("Migrated")).toEqual({ label: "Migrated", tone: "info" });
});

test("an empty scoped answer reads back as a missing record", () => {
  expect(toListExpensesRecord({ expenses: [] })).toBeNull();
});

test("a scoped answer shapes its first row as the record", () => {
  expect(toListExpensesRecord({ expenses: [
    { expenseId: "e2", description: "Hotel night in Utrecht", amount: { amount: "10.00", currency: "EUR" }, state: "Approved", submittedAt: "2026-11-21", hasReceipt: false },
  ] })).toEqual({
    expenseId: "e2",
    description: "Hotel night in Utrecht",
    submittedAt: "2026-11-21",
    amount: { amount: "10.00", currency: "EUR" },
    state: { label: "Approved", tone: "positive" },
  });
});
