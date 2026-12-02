import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noLayoutUtilities from "../src/no-layout-utilities.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("no-layout-utilities", () => {
  it("refuses layout utilities outside visual files", () => {
    ruleTester.run("no-layout-utilities", noLayoutUtilities, {
      valid: [
        {
          code: `<p class="title">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `const label = cn("title", "emphasis");`,
          filename: "src/lib/modules/health/labels.ts",
        },
      ],
      invalid: [
        {
          code: `<p class="mt-4">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "layoutUtility", data: { token: "mt-4" } }],
        },
        {
          code: `const row = cn(active ? "flex" : "title", "gap-4");`,
          filename: "src/lib/modules/health/labels.ts",
          errors: [
            { messageId: "layoutUtility", data: { token: "flex" } },
            { messageId: "layoutUtility", data: { token: "gap-4" } },
          ],
        },
      ],
    });
  });

  it("allows layout utilities in a visual file", () => {
    ruleTester.run("no-layout-utilities", noLayoutUtilities, {
      valid: [
        {
          code: `<g class="mt-4"><circle r="8" /></g>`,
          filename: "src/lib/seat-map.visual.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });
});
