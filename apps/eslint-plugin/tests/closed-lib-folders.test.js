import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import closedLibFolders from "../src/closed-lib-folders.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};
const ts = { parser: tseslint.parser };

describe("closed-lib-folders", () => {
  it("refuses flat lib files and folders outside the closed set", () => {
    ruleTester.run("closed-lib-folders", closedLibFolders, {
      valid: [
        {
          code: `export const frame = {};`,
          filename: "src/lib/app/session.ts",
          languageOptions: ts,
        },
        {
          code: `<p>Amount</p>`,
          filename: "src/lib/components/ui/button/button.svelte",
          languageOptions: svelte,
        },
        {
          code: `export const spending = {};`,
          filename: "src/lib/modules/spending/index.ts",
          languageOptions: ts,
        },
        {
          code: `export const view = {};`,
          filename: "src/lib/screens/expense-list/view.ts",
          languageOptions: ts,
        },
        {
          code: `export const now = {};`,
          filename: "src/lib/hooks/use-now.ts",
          languageOptions: ts,
        },
        {
          code: `export const frame = {};`,
          filename: "apps/web/src/lib/app/session.ts",
          languageOptions: ts,
        },
        {
          code: `<p>Expenses</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `export const helpers = {};`,
          filename: "src/lib/utils.ts",
          languageOptions: ts,
          errors: [{ messageId: "flatLibFile", data: { file: "utils.ts" } }],
        },
        {
          code: `export const expense = {};`,
          filename: "src/lib/domain/expense.ts",
          languageOptions: ts,
          errors: [{ messageId: "disallowedTopLevelFolder", data: { folder: "domain" } }],
        },
        {
          code: `export const text = {};`,
          filename: "src/lib/shared/format.ts",
          languageOptions: ts,
          errors: [{ messageId: "disallowedTopLevelFolder", data: { folder: "shared" } }],
        },
        {
          code: `<p>Feature</p>`,
          filename: "apps/web/src/lib/features/panel.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "disallowedTopLevelFolder", data: { folder: "features" } }],
        },
      ],
    });
  });
});
