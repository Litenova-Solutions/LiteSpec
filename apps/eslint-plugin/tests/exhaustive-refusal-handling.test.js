import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import exhaustiveRefusalHandling from "../src/exhaustive-refusal-handling.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};
const ts = { parser: tseslint.parser };

describe("exhaustive-refusal-handling", () => {
  it("refuses bare default or else branches, unexhaustive switches or if chains, and untyped refusal maps", () => {
    ruleTester.run("exhaustive-refusal-handling", exhaustiveRefusalHandling, {
      valid: [
        {
          code: `export function label(code: ExpenseRefusalCode) { switch (code) { case "expense.limit": return "Limit"; default: { const _exhaustive: never = code; return _exhaustive; } } }`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
        },
        {
          code: `export function label(problem: { code: ExpenseRefusalCode }) { switch (problem.code) { case "expense.limit": return "Limit"; default: return assertNever(problem.code); } }`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
        },
        {
          code: `export function label(code: ExpenseRefusalCode) { switch (code) { case "expense.limit": return "Limit"; default: return code satisfies never; } }`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
        },
        {
          code: `export function label(code: ExpenseRefusalCode) { switch (code) { case "expense.limit": return "Limit"; } const _exhaustive: never = code; return _exhaustive; }`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
        },
        {
          code: `export const refusalHandlers: ExhaustiveRefusalHandlers<ExpenseRefusalCode, string> = { "expense.limit": () => "Limit", "expense.state": () => "State" };`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
        },
        {
          code: `export const refusalHandlers = { "expense.limit": () => "Limit", "expense.state": () => "State" } satisfies ExhaustiveRefusalHandlers<ExpenseRefusalCode>;`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
        },
        {
          code: `export function label(problem: { code: ExpenseRefusalCode }) { if (problem.code === "expense.limit") return "Limit"; else { const _exhaustive: never = problem.code; return _exhaustive; } }`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
        },
        {
          code: `export function label(problem: { code: ExpenseRefusalCode }) { if (problem.code === "expense.limit") return "Limit"; else if (problem.code === "expense.state") return "State"; else return assertNever(problem.code); }`,
          filename: "src/lib/screens/expense-list/view.ts",
          languageOptions: ts,
        },
        {
          code: `export function label(problem: { code: ExpenseRefusalCode }) { if (problem.code === "expense.limit") return "Limit"; if (problem.code === "expense.state") return "State"; const _exhaustive: never = problem.code; return _exhaustive; }`,
          filename: "src/lib/screens/expense-list/view.ts",
          languageOptions: ts,
        },
        {
          code: `export function tabName(tab) { switch (tab) { case "list": return "List"; } return "List"; }`,
          filename: "src/lib/screens/expense-list/view.ts",
          languageOptions: ts,
        },
        {
          code: `export function guard(result) { if (result.response.status === 401) throw new Error("signed out"); return result.data; }`,
          filename: "src/lib/modules/health/list-check-ins/query.ts",
          languageOptions: ts,
        },
        {
          code: `<script lang="ts">const state = $derived(query.isError ? "error" : "ready");\nfunction label(code: ExpenseRefusalCode) { switch (code) { case "expense.limit": return "Limit"; default: return assertNever(code); } }</script><p>{state}</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `export const messages = { "expense.limit": "Limit" };`,
          filename: "src/lib/screens/expense-list/queries.generated.ts",
          languageOptions: ts,
        },
        {
          code: `export const messages = { "expense.limit": "Limit" };`,
          filename: "src/lib/screens/expense-list/forms.generated.svelte.ts",
          languageOptions: ts,
        },
        {
          code: `<script lang="ts">export const messages = { "expense.limit": "Limit" };</script><p>Shell</p>`,
          filename: "src/lib/screens/expense-list/ExpenseListScreenShell.generated.svelte",
          languageOptions: svelte,
        },
        {
          code: `// Written by litespec sync from the records. Edit the records, then run litespec sync.\nexport function label(problem: { code: string; detail: string }) { switch (problem.code) { case "expense.limit": return "Limit"; default: return problem.detail; } }`,
          filename: "src/routes/expenses/+page.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `export function label(problem) { switch (problem.code) { case "expense.limit": return "Limit"; default: return problem.detail; } }`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "bareDefaultRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(problem) { switch (problem?.code) { case "expense.limit": return "Limit"; default: return problem?.detail; } }`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "bareDefaultRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(problem) { switch (problem?.code) { case "expense.limit": return "Limit"; } }`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonExhaustiveRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(refusal) { switch (refusal.code) { case "expense.limit": return "Limit"; default: throw new Error("Unknown refusal"); } }`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "bareDefaultRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(problem) { switch (problem.code) { case "expense.limit": return "Limit"; case "expense.state": return "State"; } }`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonExhaustiveRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(refusal) { switch (refusal.status) { case 404: return "Missing"; } }`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonExhaustiveRefusal", data: { name: "status" } }],
        },
        {
          code: `export function label(problem) { if (problem.code === "expense.limit") return "Limit"; else return problem.detail; }`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "bareElseRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(problem) { if (problem.code === "expense.limit") return "Limit"; else if (problem.code === "expense.state") return "State"; else return problem.detail; }`,
          filename: "src/lib/screens/expense-list/view.ts",
          languageOptions: ts,
          errors: [{ messageId: "bareElseRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(problem) { if (problem.code === "expense.limit") return "Limit"; else if (problem.code === "expense.state") return "State"; }`,
          filename: "src/routes/expenses/+page.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonExhaustiveRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(problem) { if (problem.code === "expense.limit") return "Limit"; return "Other"; }`,
          filename: "src/routes/expenses/+page.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonExhaustiveRefusal", data: { name: "code" } }],
        },
        {
          code: `export function label(problem) { if (problem?.code === "expense.limit") return "Limit"; if (problem?.code === "expense.state") return "State"; }`,
          filename: "src/routes/expenses/+page.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonExhaustiveRefusal", data: { name: "code" } }],
        },
        {
          code: `export const handlers: Partial<ExhaustiveRefusalHandlers<ExpenseRefusalCode>> = { "expense.limit": () => "Limit" };`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "ExhaustiveRefusalHandlers" } }],
        },
        {
          code: `export const handlers: ExhaustiveRefusalHandlers<string> = { "expense.limit": () => "Limit" };`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "ExhaustiveRefusalHandlers" } }],
        },
        {
          code: `export const handlers: ExhaustiveRefusalHandlers<any> = { "expense.limit": () => "Limit" };`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "ExhaustiveRefusalHandlers" } }],
        },
        {
          code: `export const handlers: ExhaustiveRefusalHandlers<unknown> = { "expense.limit": () => "Limit" };`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "ExhaustiveRefusalHandlers" } }],
        },
        {
          code: `export const handlers: ExhaustiveRefusalHandlers = { "expense.limit": () => "Limit" };`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "ExhaustiveRefusalHandlers" } }],
        },
        {
          code: `export const handlers: Partial<Record<ExpenseRefusalCode, () => string>> = { "expense.limit": () => "Limit" };`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "handlers" } }],
        },
        {
          code: `export const handlers: { [k: string]: () => string } = { "expense.limit": () => "Limit" };`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "handlers" } }],
        },
        {
          code: `export const refusalHandlers: Record<string, () => string> = { "expense.limit": () => "Limit" };`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "refusalHandlers" } }],
        },
        {
          code: `export const messages = { "expense.limit": "Limit" };`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "incompleteRefusalMap", data: { name: "messages" } }],
        },
        {
          code: `<script lang="ts">function describe(problem: { code: string; detail: string }) { switch (problem.code) { case "expense.limit": return "Limit"; default: return problem.detail; } }</script><p>{describe(problem)}</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "bareDefaultRefusal", data: { name: "code" } }],
        },
      ],
    });
  });
});
