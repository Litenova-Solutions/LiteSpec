import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noRawStyles from "../src/no-raw-styles.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("no-raw-styles", () => {
  it("refuses class directives outside visual files", () => {
    ruleTester.run("no-raw-styles", noRawStyles, {
      valid: [
        {
          code: `<p class="title">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<p class:active={ready}>The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "classDirective", data: { name: "active" } }],
        },
        {
          code: `<p style:color={ink}>The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "styleDirective", data: { name: "color" } }],
        },
      ],
    });
  });

  it("allows raw styles in a visual file", () => {
    ruleTester.run("no-raw-styles", noRawStyles, {
      valid: [
        {
          code: `<g style="color: red"><circle r="8" /></g>`,
          filename: "src/lib/seat-map.visual.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });
});
