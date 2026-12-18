import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import singleScreenTree from "../src/single-screen-tree.js";

const ruleTester = new RuleTester();
const ts = { parser: tseslint.parser };
const svelte = { parser: svelteParser };

describe("single-screen-tree", () => {
  it("refuses split screen trees and imports into them", () => {
    ruleTester.run("single-screen-tree", singleScreenTree, {
      valid: [
        {
          code: `import { loadRows } from "#lib/screens/expenses/queries.ts";\nexport const rows = loadRows;`,
          filename: "src/lib/screens/expenses/view.ts",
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
          filename: "src/lib/modules/expenses/screens/detail/view.ts",
          languageOptions: ts,
          errors: [{ messageId: "splitScreenFile" }],
        },
        {
          code: `import { loadRows } from "#lib/modules/expenses/screens/detail/queries.ts";\nexport const rows = loadRows;`,
          filename: "src/lib/screens/expenses/view.ts",
          languageOptions: ts,
          errors: [{ messageId: "splitScreenTree", data: { source: "#lib/modules/expenses/screens/detail/queries.ts" } }],
        },
      ],
    });
  });
});