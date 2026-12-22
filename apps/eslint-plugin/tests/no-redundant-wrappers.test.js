import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import tseslint from "typescript-eslint";
import noRedundantWrappers from "../src/no-redundant-wrappers.js";

const ruleTester = new RuleTester();
const ts = { parser: tseslint.parser };

describe("no-redundant-wrappers", () => {
  it("refuses redundant module API wrapper files", () => {
    ruleTester.run("no-redundant-wrappers", noRedundantWrappers, {
      valid: [
        {
          code: `export const x = 1;`,
          filename: "src/lib/modules/expenses/index.ts",
          languageOptions: ts,
        },
        {
          code: `export const x = 1;`,
          filename: "src/lib/screens/expenses/queries.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `export const x = 1;`,
          filename: "src/lib/modules/expenses/query.ts",
          languageOptions: ts,
          errors: [{ messageId: "redundantWrapper" }],
        },
        {
          code: `export const x = 1;`,
          filename: "src/lib/modules/expenses/command.ts",
          languageOptions: ts,
          errors: [{ messageId: "redundantWrapper" }],
        },
        {
          code: `export const x = 1;`,
          filename: "src/lib/modules/expenses/types.ts",
          languageOptions: ts,
          errors: [{ messageId: "redundantWrapper" }],
        },
        {
          code: `export const x = 1;`,
          filename: "src/lib/modules/expenses/litespec.ts",
          languageOptions: ts,
          errors: [{ messageId: "redundantWrapper" }],
        },
      ],
    });
  });
});