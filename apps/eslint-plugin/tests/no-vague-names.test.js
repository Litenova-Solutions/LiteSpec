import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import noVagueNames from "../src/no-vague-names.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};
const ts = { parser: tseslint.parser };

describe("no-vague-names", () => {
  it("refuses vague file names and exported names outside sanctioned primitives", () => {
    ruleTester.run("no-vague-names", noVagueNames, {
      valid: [
        {
          code: `export function formatMoney(cents: number) { return cents; }`,
          filename: "src/lib/modules/spending/format-money.ts",
          languageOptions: ts,
        },
        {
          code: `const utils = { total: (values: number[]) => values.length }; export const count = utils.total;`,
          filename: "src/lib/modules/spending/count.ts",
          languageOptions: ts,
        },
        {
          code: `export function createSharedExpenseForm() { return {}; }`,
          filename: "src/lib/screens/submit-expense/forms.ts",
          languageOptions: ts,
        },
        {
          code: `export const utils = {};`,
          filename: "src/lib/components/ui/utils.ts",
          languageOptions: ts,
        },
        {
          code: `export function sortRows() { return []; }`,
          filename: "registry/blocks/table-helpers.ts",
          languageOptions: ts,
        },
        {
          code: `export const helpers = {};`,
          filename: "src/lib/components/blocks/table-helpers.ts",
          languageOptions: ts,
        },
        {
          code: `export function sortRows() { return []; }`,
          filename: "src/lib/components/blocks/table-helpers.ts",
          languageOptions: ts,
        },
        {
          code: `export const helpers = {};`,
          filename: "src/lib/components/blocks/table/table-helpers.ts",
          languageOptions: ts,
        },
        {
          code: `export const helpers = {};`,
          filename: "src/lib/modules/spending/helpers.generated.ts",
          languageOptions: ts,
        },
        {
          code: `<script lang="ts">let amount = $props();</script><p>{amount}</p>`,
          filename: "src/lib/components/product/money.svelte",
          languageOptions: svelte,
        },
        {
          code: `export const service = {};`,
          filename: "src/service-worker.ts",
          languageOptions: ts,
        },
        {
          code: `export const service = {};`,
          filename: "src/service-worker.js",
          languageOptions: ts,
        },
        {
          code: `export const utils = {};`,
          filename: "src/lib/api/utils.gen.ts",
          languageOptions: ts,
        },
        {
          code: `export const helpers = {};`,
          filename: "src/lib/api/client.generated.ts",
          languageOptions: ts,
        },
        {
          code: `<script lang="ts">let amount = $props();</script><p>{amount}</p>`,
          filename: "src/lib/api/forms.generated.svelte",
          languageOptions: svelte,
        },
        {
          code: `export class ServiceKindRow {}`,
          filename: "src/lib/modules/spending/rows.ts",
          languageOptions: ts,
        },
        {
          code: `export class ServiceLineForm {}`,
          filename: "src/lib/modules/spending/lines.ts",
          languageOptions: ts,
        },
        {
          code: `export function SharedWorkspaceHeader() { return {}; }`,
          filename: "src/lib/modules/spending/workspaces.ts",
          languageOptions: ts,
        },
        {
          code: `export function CommonAreaCard() { return {}; }`,
          filename: "src/lib/modules/spending/areas.ts",
          languageOptions: ts,
        },
        {
          code: `export function loadServiceKinds() { return []; }`,
          filename: "src/lib/modules/spending/service-kind-row.ts",
          languageOptions: ts,
        },
        {
          code: `export function renderWorkspaceHeader() { return {}; }`,
          filename: "src/lib/modules/spending/shared-workspace-header.ts",
          languageOptions: ts,
        },
        {
          code: `export function renderCommonAreaCard() { return {}; }`,
          filename: "src/lib/modules/spending/common-area-card.ts",
          languageOptions: ts,
        },
        {
          code: `<script lang="ts">export const sharedState = {};</script><p>State</p>`,
          filename: "src/lib/screens/expense-list/state.svelte",
          languageOptions: svelte,
        },
        {
          code: `export function cn(...classes: string[]) { return classes.join(" "); }`,
          filename: "src/lib/app/ui/class-names.ts",
          languageOptions: ts,
        },
        {
          code: `export const utils = {};`,
          filename: "src/lib/app/ui/class-names.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `export function formatMoney(cents: number) { return cents; }`,
          filename: "src/lib/modules/spending/utils.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueFileName", data: { file: "utils.ts", word: "utils" } }],
        },
        {
          code: `export function formatDate(value: string) { return value; }`,
          filename: "src/lib/modules/spending/date-helpers.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueFileName", data: { file: "date-helpers.ts", word: "helpers" } }],
        },
        {
          code: `export function sortRows() { return []; }`,
          filename: "src/lib/components/block/table-helpers.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueFileName", data: { file: "table-helpers.ts", word: "helpers" } }],
        },
        {
          code: `export const dateUtils = {};`,
          filename: "src/lib/modules/spending/dates.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "dateUtils", word: "utils" } }],
        },
        {
          code: `export class ExpenseManager {}`,
          filename: "src/lib/modules/spending/expenses.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "ExpenseManager", word: "manager" } }],
        },
        {
          code: `export function expenseService() { return {}; }`,
          filename: "src/lib/modules/spending/expenses-api.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "expenseService", word: "service" } }],
        },
        {
          code: `export const workspaceShared = {};`,
          filename: "src/lib/modules/spending/workspaces.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "workspaceShared", word: "shared" } }],
        },
        {
          code: `export function helpers() { return []; }`,
          filename: "src/lib/modules/spending/totals.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "helpers", word: "helpers" } }],
        },
        {
          code: `export const expenseCommon = {};`,
          filename: "src/lib/modules/spending/expenses.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "expenseCommon", word: "common" } }],
        },
        {
          code: `export const expenseMisc = {};`,
          filename: "src/lib/modules/spending/expenses.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "expenseMisc", word: "misc" } }],
        },
        {
          code: `export function dateHelper() { return {}; }`,
          filename: "src/lib/modules/spending/dates.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "dateHelper", word: "helper" } }],
        },
        {
          code: `export function loadTotals() { return []; }`,
          filename: "src/lib/modules/spending/service.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueFileName", data: { file: "service.ts", word: "service" } }],
        },
        {
          code: `export const utils = {};`,
          filename: "src/lib/app/ui/other-names.ts",
          languageOptions: ts,
          errors: [{ messageId: "vagueExportName", data: { name: "utils", word: "utils" } }],
        },
      ],
    });
  });
});
