import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noArbitraryValues from "../src/no-arbitrary-values.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("no-arbitrary-values", () => {
  it("refuses arbitrary values in app files", () => {
    ruleTester.run("no-arbitrary-values", noArbitraryValues, {
      valid: [
        {
          code: `<p class="title">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<p class="w-[12px]">The list is empty.</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "arbitraryValue", data: { token: "w-[12px]" } }],
        },
      ],
    });
  });

  it("still refuses arbitrary values in a visual file", () => {
    ruleTester.run("no-arbitrary-values", noArbitraryValues, {
      valid: [],
      invalid: [
        {
          code: `<g class="w-[12px]"><circle r="8" /></g>`,
          filename: "src/lib/seat-map.visual.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "arbitraryValue", data: { token: "w-[12px]" } }],
        },
      ],
    });
  });

  it("reads a route id outside a class position as no class list", () => {
    ruleTester.run("no-arbitrary-values", noArbitraryValues, {
      valid: [
        {
          code: [
            "<script>",
            '  import { resolve } from "$app/paths";',
            '  const tab = "history";',
            '  const href = resolve("/contacts/[contactId]", { contactId: "c1" });',
            "  const address = `/contacts/[contactId]?tab=${tab}`;",
            "</script>",
            "<a href={href}>{address}</a>",
          ].join("\n"),
          filename: "src/routes/contacts/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: [
            "<script>",
            "  const wide = true;",
            "</script>",
            '<p class={`w-[12px] ${wide ? "wide" : ""}`}>The list is empty.</p>',
          ].join("\n"),
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "arbitraryValue", data: { token: "w-[12px]" } }],
        },
      ],
    });
  });
});
