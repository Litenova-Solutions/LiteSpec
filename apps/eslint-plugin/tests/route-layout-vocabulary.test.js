import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import routeLayoutVocabulary from "../src/route-layout-vocabulary.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const file = "src/routes/expenses/+page.svelte";

/** One expected report for a token and the category it sets. */
const report = (token, category) => ({
  messageId: "layoutClass",
  data: { token, category },
});

describe("route-layout-vocabulary", () => {
  it("allows arrangement classes, a dynamic class part, and files outside routes", () => {
    ruleTester.run("route-layout-vocabulary", routeLayoutVocabulary, {
      valid: [
        { code: `<div class="flex items-center justify-between">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="grid-cols-2 items-start hidden md:flex">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class={\`flex \${size}\`}>A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="p-4">A</div>`, filename: "src/lib/components/ui/card/card.svelte", languageOptions: svelte },
      ],
      invalid: [],
    });
  });

  it("reports spacing, sizing, typography, color, arbitrary values and inline styles in routes", () => {
    ruleTester.run("route-layout-vocabulary", routeLayoutVocabulary, {
      valid: [],
      invalid: [
        {
          code: `<div class="p-4">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
        {
          code: `<div class="md:mt-4 !text-lg text-muted-foreground">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [
            report("md:mt-4", "spacing"),
            report("!text-lg", "typography"),
            report("text-muted-foreground", "a color"),
          ],
        },
        {
          code: `<ListPage class="w-64" />`,
          filename: file,
          languageOptions: svelte,
          errors: [report("w-64", "a width or height")],
        },
        {
          code: `<div class="[mask-type:luminance]">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("[mask-type:luminance]", "an arbitrary value")],
        },
        {
          code: `<div style="color: red">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [{ messageId: "inlineStyle" }],
        },
        {
          code: `<div style:color="red">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [{ messageId: "inlineStyle" }],
        },
        {
          code: "<div class={`flex ${size} p-4`}>A</div>",
          filename: file,
          languageOptions: svelte,
          errors: [report("p-4", "spacing")],
        },
      ],
    });
  });
});
