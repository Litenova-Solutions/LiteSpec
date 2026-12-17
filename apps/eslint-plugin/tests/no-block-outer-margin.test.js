import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noBlockOuterMargin from "../src/no-block-outer-margin.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const file = "registry/blocks/metric-strip.svelte";

const margin = (token) => ({ messageId: "outerMargin", data: { token } });
const width = (token) => ({ messageId: "fixedWidth", data: { token } });

describe("no-block-outer-margin", () => {
  it("allows a root without outer margin or fixed width, several roots, and files outside blocks", () => {
    ruleTester.run("no-block-outer-margin", noBlockOuterMargin, {
      valid: [
        { code: `<section class="w-full max-w-md min-w-0 flex gap-4">A</section>`, filename: file, languageOptions: svelte },
        { code: `<section class="w-fit"><p class="mt-2">A</p></section>`, filename: file, languageOptions: svelte },
        { code: `<div class="mt-4">A</div>\n<div class="mb-4">B</div>`, filename: file, languageOptions: svelte },
        { code: `{#if a}<div class="w-full">A</div>{:else}<div class="max-w-md">B</div>{/if}`, filename: file, languageOptions: svelte },
        { code: `<div class="mt-4 w-64">A</div>`, filename: "src/routes/expenses/+page.svelte", languageOptions: svelte },
      ],
      invalid: [],
    });
  });

  it("reports an outer margin and a fixed width on the root, variants included", () => {
    ruleTester.run("no-block-outer-margin", noBlockOuterMargin, {
      valid: [],
      invalid: [
        {
          code: `<section class="mt-4 w-64">A</section>`,
          filename: file,
          languageOptions: svelte,
          errors: [margin("mt-4"), width("w-64")],
        },
        {
          code: `<div class="md:mx-auto">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [margin("md:mx-auto")],
        },
        {
          code: `<div class="-m-2 w-[20rem]">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [margin("-m-2"), width("w-[20rem]")],
        },
      ],
    });
  });

  it("checks the root of each branch of a single top-level if block", () => {
    ruleTester.run("no-block-outer-margin", noBlockOuterMargin, {
      valid: [],
      invalid: [
        {
          code: `{#if a}<div class="-m-2">A</div>{:else}<div class="w-80">B</div>{/if}`,
          filename: file,
          languageOptions: svelte,
          errors: [margin("-m-2"), width("w-80")],
        },
      ],
    });
  });

  it("ignores top-level snippet declarations when finding the root", () => {
    ruleTester.run("no-block-outer-margin", noBlockOuterMargin, {
      valid: [
        {
          code: `{#snippet body()}<p class="mt-2 w-64">x</p>{/snippet}<section class="w-full max-w-md">A</section>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<section class="w-full">A</section>{#snippet body()}<p class="mt-2">x</p>{/snippet}`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `{#snippet body()}<p class="mt-2 w-64">x</p>{/snippet}`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `{#snippet header()}<h2>T</h2>{/snippet}<div class="mt-4">A</div>\n<div class="mb-4">B</div>{#snippet body()}<p>x</p>{/snippet}`,
          filename: file,
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `{#snippet header()}<h2>T</h2>{/snippet}{#snippet body()}<p>x</p>{/snippet}<section class="mt-4 w-64">A</section>`,
          filename: file,
          languageOptions: svelte,
          errors: [margin("mt-4"), width("w-64")],
        },
        {
          code: `<div class="md:mx-auto">A</div>{#snippet body()}<p>x</p>{/snippet}`,
          filename: file,
          languageOptions: svelte,
          errors: [margin("md:mx-auto")],
        },
        {
          code: `{#snippet body()}<p>x</p>{/snippet}{#if a}<div class="-m-2">A</div>{:else}<div class="w-80">B</div>{/if}`,
          filename: file,
          languageOptions: svelte,
          errors: [margin("-m-2"), width("w-80")],
        },
      ],
    });
  });
});
