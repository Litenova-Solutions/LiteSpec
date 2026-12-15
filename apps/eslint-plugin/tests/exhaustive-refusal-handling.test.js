import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import exhaustiveRefusalHandling from "../src/exhaustive-refusal-handling.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const ts = { parser: tseslint.parser };

describe("exhaustive-refusal-handling", () => {
  it("refuses refusal dispatches with no fallback", () => {
    ruleTester.run("exhaustive-refusal-handling", exhaustiveRefusalHandling, {
      valid: [
        {
          code: `export function label(problem) { switch (problem.code) { case "expense.limit": return "Limit"; default: return problem.detail; } }`,
          filename: "src/lib/screens/expense-list/state.svelte.ts",
          languageOptions: ts,
        },
        {
          code: `export function label(problem) { if (problem.code === "expense.limit") return "Limit"; else return problem.detail; }`,
          filename: "src/lib/modules/spending/label.ts",
          languageOptions: ts,
        },
        {
          code: `export function label(problem) { if (problem.code === "expense.limit") return "Limit"; else if (problem.code === "expense.state") return "State"; else return problem.detail; }`,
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
          code: `<script>const state = $derived(query.isError ? "error" : "ready");</script><p>{state}</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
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
          code: `export function label(problem) { if (problem.code === "expense.limit") return "Limit"; else if (problem.code === "expense.state") return "State"; }`,
          filename: "src/routes/expenses/+page.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonExhaustiveRefusal", data: { name: "code" } }],
        },
      ],
    });
  });
});
