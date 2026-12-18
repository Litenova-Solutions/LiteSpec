import { describe, expect, it } from "vitest";
import { Linter, RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import componentSizeBudget from "../src/component-size-budget.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};
const ts = { parser: tseslint.parser };

/**
 * TypeScript code with exactly `count` lines, one export per line.
 * @param {number} count the line count to write.
 * @returns {string} the code text.
 */
function tsLines(count) {
  return Array.from({ length: count }, (_, index) => `export const value${index} = ${index};`).join("\n");
}

/**
 * Svelte code with exactly `count` lines, one amount per line.
 * @param {number} count the line count to write.
 * @returns {string} the code text.
 */
function svelteLines(count) {
  return Array.from({ length: count }, () => `<p>Amount</p>`).join("\n");
}

/**
 * The reports the rule makes for a direct invocation that bypasses
 * ESLint schema validation, so the runtime cap is exercised alone.
 * @param {{code: string, filename: string, max: number}} input the invocation inputs.
 * @returns {object[]} the reports the rule made.
 */
function reportsForDirectInvocation({ code, filename, max }) {
  const reports = [];
  const sourceCode = { text: code };
  const context = {
    physicalFilename: filename,
    filename,
    options: [{ max }],
    sourceCode,
    getSourceCode: () => sourceCode,
    /**
     * @param {object} entry the report entry.
     */
    report(entry) {
      reports.push(entry);
    },
  };
  const handlers = componentSizeBudget.create(context);
  handlers.Program({ type: "Program" });
  return reports;
}

describe("component-size-budget", () => {
  it("refuses non-generated components and logic files past the line budget", () => {
    ruleTester.run("component-size-budget", componentSizeBudget, {
      valid: [
        {
          code: tsLines(300),
          filename: "src/lib/modules/spending/total.ts",
          languageOptions: ts,
        },
        {
          code: svelteLines(301),
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: tsLines(301),
          filename: "src/lib/modules/spending/total.generated.ts",
          languageOptions: ts,
        },
        {
          code: tsLines(301),
          filename: "src/lib/modules/spending/total.js",
          languageOptions: ts,
        },
        {
          code: tsLines(3),
          filename: "src/lib/modules/spending/total.ts",
          languageOptions: ts,
          options: [{ max: 3 }],
        },
        {
          code: tsLines(300),
          filename: "src/lib/modules/spending/total.ts",
          languageOptions: ts,
          options: [{ max: 300 }],
        },
      ],
      invalid: [
        {
          code: tsLines(301),
          filename: "src/lib/modules/spending/total.ts",
          languageOptions: ts,
          errors: [
            { messageId: "oversizedFile", data: { file: "total.ts", lines: "301", max: "300" } },
          ],
        },
        {
          code: svelteLines(301),
          filename: "src/lib/components/product/money.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "oversizedFile", data: { file: "money.svelte", lines: "301", max: "300" } },
          ],
        },
        {
          code: tsLines(4),
          filename: "src/lib/modules/spending/total.ts",
          languageOptions: ts,
          options: [{ max: 3 }],
          errors: [
            { messageId: "oversizedFile", data: { file: "total.ts", lines: "4", max: "3" } },
          ],
        },
        {
          code: tsLines(301),
          filename: "src/lib/modules/spending/total.ts",
          languageOptions: ts,
          options: [{ max: 300 }],
          errors: [
            { messageId: "oversizedFile", data: { file: "total.ts", lines: "301", max: "300" } },
          ],
        },
      ],
    });
  });

  it("caps the max option at 300 lines in its schema and at runtime", () => {
    expect(componentSizeBudget.meta.schema[0].properties.max.maximum).toBe(300);
    expect(componentSizeBudget.meta.schema[0].properties.max.minimum).toBe(1);

    const overBudget = reportsForDirectInvocation({
      code: tsLines(301),
      filename: "src/lib/modules/spending/total.ts",
      max: 999,
    });
    expect(overBudget).toHaveLength(1);
    expect(overBudget[0].data).toEqual({ file: "total.ts", lines: "301", max: "300" });

    const atBudget = reportsForDirectInvocation({
      code: tsLines(300),
      filename: "src/lib/modules/spending/total.ts",
      max: 999,
    });
    expect(atBudget).toHaveLength(0);
  });

  it("rejects a max option above 300 in an ESLint configuration", () => {
    const linter = new Linter();
    const config = [
      {
        files: ["**/*.ts"],
        plugins: {
          test: { rules: { "component-size-budget": componentSizeBudget } },
        },
        rules: { "test/component-size-budget": ["error", { max: 301 }] },
        languageOptions: { parserOptions: { ecmaVersion: 2022, sourceType: "module" } },
      },
    ];
    expect(() =>
      linter.verify(tsLines(3), config, { filename: "src/lib/modules/spending/total.ts" }),
    ).toThrow(/should be <= 300/);
  });
});
