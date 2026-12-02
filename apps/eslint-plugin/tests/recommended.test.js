import { describe, expect, it } from "vitest";
import { ESLint } from "eslint";
import litespec from "../index.js";

// A consumer whose eslint.config.js holds only the recommended spread must be
// able to lint a TypeScript Svelte component and a TypeScript module.
function lint(code, filePath) {
  const eslint = new ESLint({
    overrideConfigFile: true,
    overrideConfig: [...litespec.configs.recommended],
    cwd: process.cwd(),
  });
  return eslint.lintText(code, { filePath });
}

describe("configs.recommended", () => {
  it("parses a TypeScript Svelte component on its own and reports its layout utility", async () => {
    const [result] = await lint(
      `<script lang="ts">\n  let count: number = 0;\n</script>\n\n<p class="mt-4">{count}</p>\n`,
      "src/lib/modules/expenses/expense-total.svelte",
    );
    expect(result.messages.filter((m) => m.fatal)).toEqual([]);
    expect(result.messages.map((m) => m.ruleId)).toEqual(["@litespec/no-layout-utilities"]);
  });

  it("parses a TypeScript module on its own and accepts plain code", async () => {
    const [result] = await lint(
      `export type Total = { amount: number };\nexport const zero: Total = { amount: 0 };\n`,
      "src/lib/modules/expenses/total.ts",
    );
    expect(result.messages).toEqual([]);
  });
});
