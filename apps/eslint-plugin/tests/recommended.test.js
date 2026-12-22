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

  it("exports all twenty-seven rules", () => {
    expect(Object.keys(litespec.rules).sort()).toEqual([
      "block-chrome",
      "block-imports",
      "closed-lib-folders",
      "component-size-budget",
      "exhaustive-refusal-handling",
      "logical-direction",
      "module-entry-imports",
      "no-block-outer-margin",
      "no-iso-date-constructor",
      "no-legacy-svelte-stores",
      "no-manual-query-keys",
      "no-non-const-assertions",
      "no-raw-color",
      "no-raw-fetch",
      "no-redundant-wrappers",
      "no-sm-container-in-blocks",
      "no-state-sync-effect",
      "no-style-element",
      "no-unpaired-overflow-x",
      "no-vague-names",
      "route-imports",
      "route-layout-vocabulary",
      "route-permission-gate",
      "route-template",
      "single-screen-tree",
      "thin-route-script",
      "use-shared-form-creator",
    ]);
  });

  it("enables the nine coding-discipline rules as errors on their files", () => {
    const enabled = Object.assign({}, ...litespec.configs.recommended.map((entry) => entry.rules ?? {}));
    const scopes = {
      "@litespec/no-raw-fetch": ["src/**/*.svelte", "src/**/*.ts"],
      "@litespec/no-manual-query-keys": ["src/routes/**", "src/lib/screens/**", "src/lib/modules/**"],
      "@litespec/no-legacy-svelte-stores": ["src/**/*.svelte", "src/**/*.ts"],
      "@litespec/no-state-sync-effect": ["src/**/*.svelte", "src/**/*.svelte.ts"],
      "@litespec/module-entry-imports": ["src/lib/modules/**", "src/lib/screens/**"],
      "@litespec/use-shared-form-creator": [
        "src/routes/**/*.svelte",
        "src/lib/screens/**/*.svelte",
        "src/lib/modules/**/*.svelte",
      ],
      "@litespec/exhaustive-refusal-handling": ["src/routes/**", "src/lib/screens/**", "src/lib/modules/**"],
      "@litespec/route-permission-gate": [
        "src/routes/**/*.svelte",
        "src/lib/screens/**/*.svelte",
        "src/lib/modules/**/screens/**",
      ],
      "@litespec/thin-route-script": ["src/routes/**/+page.svelte"],
    };
    for (const [ruleId, files] of Object.entries(scopes)) {
      expect(enabled[ruleId], ruleId).toBe("error");
      const entry = litespec.configs.recommended.find((config) => config.rules?.[ruleId]);
      expect(entry.files, ruleId).toEqual(files);
    }
  });

  it("enables the layout rules and the route template rule as errors", () => {
    const enabled = Object.assign({}, ...litespec.configs.recommended.map((entry) => entry.rules ?? {}));
    expect(enabled["@litespec/route-layout-vocabulary"]).toBe("error");
    expect(enabled["@litespec/no-block-outer-margin"]).toBe("error");
    expect(enabled["@litespec/block-chrome"]).toBe("error");
    expect(enabled["@litespec/route-template"]).toBe("error");
  });

  it("scopes the route template rule to route page files", () => {
    const entry = litespec.configs.recommended.find((config) => config.rules?.["@litespec/route-template"]);
    expect(entry.files).toEqual(["src/routes/**/+page.svelte"]);
  });

  it("reports a route class that sets spacing as an error", async () => {
    const [result] = await lint(
      `<script>\n  let total = 0;\n</script>\n\n<div class="p-4">{total}</div>\n`,
      "src/routes/expenses/+page.svelte",
    );
    const vocabulary = result.messages.filter((m) => m.ruleId === "@litespec/route-layout-vocabulary");
    expect(vocabulary.map((m) => m.severity)).toEqual([2]);
  });

  it("reports physical direction classes in reusable blocks only", async () => {
    const [blockResult] = await lint(
      `<div class="pl-4 text-right">Amount</div>\n`,
      "src/lib/components/blocks/data-table.svelte",
    );
    expect(blockResult.messages.map((m) => m.ruleId)).toEqual([
      "@litespec/logical-direction",
      "@litespec/logical-direction",
    ]);

    const [routeResult] = await lint(
      `<div class="pl-4 text-right">Amount</div>\n`,
      "src/routes/expenses/+page.svelte",
    );
    expect(routeResult.messages.map((m) => m.ruleId)).not.toContain("@litespec/logical-direction");
  });

  it("reports non-const assertions in modules and routes only", async () => {
    const [moduleResult] = await lint(
      `declare const payload: unknown;\nexport const invoice = payload as Invoice;\n`,
      "src/lib/modules/invoicing/invoice.ts",
    );
    expect(moduleResult.messages.map((m) => m.ruleId)).toContain(
      "@litespec/no-non-const-assertions",
    );

    const [generatedResult] = await lint(
      `declare const payload: unknown;\nexport const invoice = payload as Invoice;\n`,
      "src/lib/modules/invoicing/invoice.generated.ts",
    );
    expect(generatedResult.messages).toEqual([]);

    const [uiResult] = await lint(
      `declare const payload: unknown;\nexport const label = payload as string;\n`,
      "src/lib/components/ui/button/button.ts",
    );
    expect(uiResult.messages).toEqual([]);
  });

  it("reports style elements in routes and blocks only", async () => {
    const styleCode = `<style>\n  .title { margin: 0; }\n</style>\n\n<p class="text-muted-foreground">Expenses</p>\n`;
    const [routeResult] = await lint(styleCode, "src/routes/expenses/+page.svelte");
    expect(routeResult.messages.map((m) => m.ruleId)).toContain("@litespec/no-style-element");

    const [blockResult] = await lint(
      styleCode,
      "src/lib/components/blocks/metric-strip.svelte",
    );
    expect(blockResult.messages.map((m) => m.ruleId)).toContain("@litespec/no-style-element");

    const [uiResult] = await lint(
      styleCode,
      "src/lib/components/ui/button/button.svelte",
    );
    expect(uiResult.messages).toEqual([]);
  });

  it("reports unpaired overflow-x and @sm: in blocks only", async () => {
    const [unpairedResult] = await lint(
      `<div class="overflow-x-auto"><slot /></div>\n`,
      "src/lib/components/blocks/data-table.svelte",
    );
    expect(unpairedResult.messages.map((m) => m.ruleId)).toContain(
      "@litespec/no-unpaired-overflow-x",
    );

    const [pairedResult] = await lint(
      `<div class="overflow-x-auto" role="region" tabindex="0"><slot /></div>\n`,
      "src/lib/components/blocks/data-table.svelte",
    );
    expect(pairedResult.messages).toEqual([]);

    const [smResult] = await lint(
      `<div class="hidden @sm:table-cell">Amount</div>\n`,
      "src/lib/components/blocks/data-table.svelte",
    );
    expect(smResult.messages.map((m) => m.ruleId)).toContain(
      "@litespec/no-sm-container-in-blocks",
    );

    const [mdResult] = await lint(
      `<div class="hidden @md:table-cell">Amount</div>\n`,
      "src/lib/components/blocks/data-table.svelte",
    );
    expect(mdResult.messages).toEqual([]);
  });

  it("reports date-only constructor literals and block module imports", async () => {
    const [dateResult] = await lint(
      `export const start = new Date("2026-01-15");\n`,
      "src/lib/modules/expenses/dates.ts",
    );
    expect(dateResult.messages.map((m) => m.ruleId)).toContain(
      "@litespec/no-iso-date-constructor",
    );

    const [blockResult] = await lint(
      `<script>\nimport { listInvoices } from "#lib/modules/invoicing/index.ts";\n</script>\n\n<section><slot /></section>\n`,
      "src/lib/components/blocks/metric-strip.svelte",
    );
    expect(blockResult.messages.map((m) => m.ruleId)).toContain("@litespec/block-imports");

    const [uiBlockResult] = await lint(
      `<script>\nimport { listInvoices } from "#lib/modules/invoicing/index.ts";\n</script>\n\n<section><slot /></section>\n`,
      "src/lib/components/ui/button/button.svelte",
    );
    expect(uiBlockResult.messages).toEqual([]);
  });

  it("scopes the style, overflow, container and direction rules to product components", () => {
    const productRules = [
      "@litespec/no-style-element",
      "@litespec/logical-direction",
      "@litespec/no-unpaired-overflow-x",
      "@litespec/no-sm-container-in-blocks",
    ];
    const enabled = Object.assign({}, ...litespec.configs.recommended.map((entry) => entry.rules ?? {}));
    for (const ruleId of productRules) {
      const files = litespec.configs.recommended
        .filter((entry) => entry.rules?.[ruleId])
        .flatMap((entry) => entry.files ?? []);
      expect(files, ruleId).toContain("src/lib/components/product/**/*.svelte");
      expect(enabled[ruleId], ruleId).toBe("error");
    }
  });

  it("scopes the vocabulary rule to route files only", () => {
    const entry = litespec.configs.recommended.find(
      (config) => config.rules?.["@litespec/route-layout-vocabulary"],
    );
    expect(entry.files).toEqual(["src/routes/**/*.svelte"]);
  });

  it("reports style elements in product components", async () => {
    const [result] = await lint(
      `<style>\n  .title { margin: 0; }\n</style>\n\n<p class="flex">Expenses</p>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(result.messages.filter((m) => m.fatal)).toEqual([]);
    expect(result.messages.map((m) => m.ruleId)).toContain("@litespec/no-style-element");
  });

  it("reports unpaired overflow-x and @sm: in product components only", async () => {
    const [unpairedResult] = await lint(
      `<div class="overflow-x-auto"><slot /></div>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(unpairedResult.messages.map((m) => m.ruleId)).toContain(
      "@litespec/no-unpaired-overflow-x",
    );

    const [pairedResult] = await lint(
      `<div class="overflow-x-auto" role="region" tabindex="0"><slot /></div>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(pairedResult.messages).toEqual([]);

    const [smResult] = await lint(
      `<div class="hidden @sm:table-cell">Amount</div>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(smResult.messages.map((m) => m.ruleId)).toContain(
      "@litespec/no-sm-container-in-blocks",
    );

    const [mdResult] = await lint(
      `<div class="hidden @md:table-cell">Amount</div>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(mdResult.messages).toEqual([]);
  });

  it("reports physical direction classes in product components only", async () => {
    const [productResult] = await lint(
      `<div class="pl-4 text-right">Amount</div>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(
      productResult.messages.filter((m) => m.ruleId === "@litespec/logical-direction"),
    ).toHaveLength(2);

    const [uiResult] = await lint(
      `<div class="pl-4 text-right">Amount</div>\n`,
      "src/lib/components/ui/button/button.svelte",
    );
    expect(uiResult.messages.map((m) => m.ruleId)).not.toContain("@litespec/logical-direction");
  });

  it("reports layout classes in routes only, not in product components", async () => {
    const [productResult] = await lint(
      `<div class="p-4">Amount</div>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(productResult.messages.map((m) => m.ruleId)).not.toContain(
      "@litespec/route-layout-vocabulary",
    );

    const [productConstResult] = await lint(
      `<script>\n  const cls = "p-4";\n</script>\n\n<div class={cls}>Amount</div>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(productConstResult.messages.map((m) => m.ruleId)).not.toContain(
      "@litespec/route-layout-vocabulary",
    );

    const [routeResult] = await lint(
      `<div class="p-4">Amount</div>\n`,
      "src/routes/expenses/+page.svelte",
    );
    const routeVocabulary = routeResult.messages.filter(
      (m) => m.ruleId === "@litespec/route-layout-vocabulary",
    );
    expect(routeVocabulary.map((m) => m.severity)).toEqual([2]);

    const [routeConstResult] = await lint(
      `<script>\n  const cls = "text-lg";\n</script>\n\n<div class={cn(cls, "flex")}>Amount</div>\n`,
      "src/routes/expenses/+page.svelte",
    );
    expect(routeConstResult.messages.map((m) => m.ruleId)).toContain(
      "@litespec/route-layout-vocabulary",
    );

    const [composedResult] = await lint(
      `<script>\nimport { DataTable } from "#lib/components/blocks/data-table.svelte";\n</script>\n\n<section class="flex"><DataTable /></section>\n`,
      "src/lib/components/product/money.svelte",
    );
    expect(composedResult.messages).toEqual([]);

    const [uiResult] = await lint(
      `<div class="p-4">Amount</div>\n`,
      "src/lib/components/ui/card/card.svelte",
    );
    expect(uiResult.messages.map((m) => m.ruleId)).not.toContain(
      "@litespec/route-layout-vocabulary",
    );

    const [nonColorResult] = await lint(
      `<div class="text-left bg-cover border-collapse outline-none decoration-wavy">Amount</div>\n`,
      "src/routes/expenses/+page.svelte",
    );
    expect(nonColorResult.messages.map((m) => m.ruleId)).not.toContain(
      "@litespec/route-layout-vocabulary",
    );
  });

  it("enables the closed folder, vague name and size budget rules as errors", () => {
    const enabled = Object.assign({}, ...litespec.configs.recommended.map((entry) => entry.rules ?? {}));
    expect(enabled["@litespec/closed-lib-folders"]).toBe("error");
    expect(enabled["@litespec/no-vague-names"]).toBe("error");
    expect(enabled["@litespec/component-size-budget"]).toBe("error");
    const closedEntry = litespec.configs.recommended.find((config) => config.rules?.["@litespec/closed-lib-folders"]);
    expect(closedEntry.files).toEqual(["src/lib/**"]);
    const vagueEntry = litespec.configs.recommended.find((config) => config.rules?.["@litespec/no-vague-names"]);
    expect(vagueEntry.files).toEqual(["src/**/*.svelte", "src/**/*.ts"]);
    const sizeEntry = litespec.configs.recommended.find((config) => config.rules?.["@litespec/component-size-budget"]);
    expect(sizeEntry.files).toEqual(["src/**/*.svelte", "src/**/*.ts"]);
  });

  it("reports flat lib files, vague names and oversized files", async () => {
    const [flatResult] = await lint(`export const total = 1;\n`, "src/lib/utils.ts");
    expect(flatResult.messages.map((m) => m.ruleId)).toContain("@litespec/closed-lib-folders");
    expect(flatResult.messages.map((m) => m.ruleId)).toContain("@litespec/no-vague-names");

    const [folderResult] = await lint(`export const total = 1;\n`, "src/lib/features/total.ts");
    expect(folderResult.messages.map((m) => m.ruleId)).toContain("@litespec/closed-lib-folders");

    const [cleanFolderResult] = await lint(`export const total = 1;\n`, "src/lib/app/total.ts");
    expect(cleanFolderResult.messages).toEqual([]);

    const [vagueResult] = await lint(
      `export const dateUtils = 1;\n`,
      "src/lib/modules/spending/dates.ts",
    );
    expect(vagueResult.messages.map((m) => m.ruleId)).toContain("@litespec/no-vague-names");

    const [sanctionedResult] = await lint(
      `export const utils = 1;\n`,
      "src/lib/components/ui/utils.ts",
    );
    expect(sanctionedResult.messages.map((m) => m.ruleId)).not.toContain("@litespec/no-vague-names");

    const bigCode = Array.from({ length: 301 }, (_, index) => `export const value${index} = ${index};`).join("\n");
    const [bigResult] = await lint(bigCode, "src/lib/modules/spending/big.ts");
    expect(bigResult.messages.map((m) => m.ruleId)).toContain("@litespec/component-size-budget");

    const pageCode = Array.from({ length: 301 }, () => `<p>Amount</p>`).join("\n");
    const [pageResult] = await lint(pageCode, "src/routes/expenses/+page.svelte");
    expect(pageResult.messages.map((m) => m.ruleId)).not.toContain("@litespec/component-size-budget");
  });
});
