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
  it("parses a TypeScript Svelte component on its own and accepts plain code", async () => {
    const [result] = await lint(
      `<script lang="ts">\n  let count: number = 0;\n</script>\n\n<p class="text-muted-foreground">{count}</p>\n`,
      "src/lib/modules/expenses/expense-total.svelte",
    );
    expect(result.messages.filter((m) => m.fatal)).toEqual([]);
    expect(result.messages).toEqual([]);
  });

  it("parses a TypeScript module on its own and accepts plain code", async () => {
    const [result] = await lint(
      `export type Total = { amount: number };\nexport const zero: Total = { amount: 0 };\n`,
      "src/lib/modules/expenses/total.ts",
    );
    expect(result.messages).toEqual([]);
  });

  it("reports raw colors in components and modules", async () => {
    const [svelteResult] = await lint(
      `<script lang="ts">\n  const ink = "#2563eb";\n</script>\n\n<g fill="#2563eb"><circle r="8" /></g>\n`,
      "src/lib/modules/expenses/expense-total.svelte",
    );
    expect(svelteResult.messages.filter((m) => m.fatal)).toEqual([]);
    expect(svelteResult.messages.map((m) => m.ruleId)).toContain("@litespec/no-raw-color");

    const [moduleResult] = await lint(`export const ink = "#fff";\n`, "src/lib/modules/expenses/ink.ts");
    expect(moduleResult.messages.map((m) => m.ruleId)).toContain("@litespec/no-raw-color");
  });

  it("reports disallowed route imports", async () => {
    const [result] = await lint(
      `<script>\nimport { Chart } from "#lib/components/charts/chart.svelte";\n</script>\n\n<p>Text</p>\n`,
      "src/routes/check-ins/+page.svelte",
    );
    expect(result.messages.filter((m) => m.fatal)).toEqual([]);
    expect(result.messages.map((m) => m.ruleId)).toContain("@litespec/route-imports");
  });
});
