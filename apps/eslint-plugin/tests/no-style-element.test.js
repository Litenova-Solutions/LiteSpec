import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noStyleElement from "../src/no-style-element.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("no-style-element", () => {
  it("refuses style elements in routes and blocks", () => {
    ruleTester.run("no-style-element", noStyleElement, {
      valid: [
        {
          code: `<p class="text-muted-foreground">The list is empty.</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `<section class="grid gap-2"><slot /></section>`,
          filename: "src/lib/components/blocks/metric-strip.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<p>Expenses</p><style>.title { margin: 0; }</style>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "styleElement" }],
        },
        {
          code: `<section><slot /></section><style>section { display: grid; }</style>`,
          filename: "src/lib/components/blocks/metric-strip.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "styleElement" }],
        },
      ],
    });
  });

  it("ignores style elements outside routes and blocks", () => {
    ruleTester.run("no-style-element", noStyleElement, {
      valid: [
        {
          code: `<p>Button</p><style>.label { margin: 0; }</style>`,
          filename: "src/lib/components/ui/button/button.svelte",
          languageOptions: svelte,
        },
        {
          code: `<p>Total</p><style>.amount { margin: 0; }</style>`,
          filename: "src/lib/modules/expenses/expense-total.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });

  it("treats registry/blocks as a block folder, matched on whole path segments", () => {
    ruleTester.run("no-style-element", noStyleElement, {
      valid: [
        {
          code: `<section><slot /></section><style>section { display: grid; }</style>`,
          filename: "registry/other/metric-strip.svelte",
          languageOptions: svelte,
        },
        {
          code: `<section><slot /></section><style>section { display: grid; }</style>`,
          filename: "myregistry/blocks/metric-strip.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<section><slot /></section><style>section { display: grid; }</style>`,
          filename: "registry/blocks/metric-strip.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "styleElement" }],
        },
        {
          code: `<section><slot /></section><style>section { display: grid; }</style>`,
          filename: "D:\\Personal-Projects\\LiteSpec\\registry\\blocks\\metric-strip.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "styleElement" }],
        },
      ],
    });
  });
});
