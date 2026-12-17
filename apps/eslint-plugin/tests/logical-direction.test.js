import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import logicalDirection from "../src/logical-direction.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const file = "src/lib/components/blocks/data-table.svelte";

/** One expected report for a physical class token and its logical class. */
const report = (token, replacement) => ({
  messageId: "physicalDirection",
  data: { token, replacement },
});

describe("logical-direction", () => {
  it("allows logical classes and physical classes outside the rule's list", () => {
    ruleTester.run("logical-direction", logicalDirection, {
      valid: [
        { code: `<div class="ps-4 pe-2 ms-auto me-1 text-start text-end">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="px-4 mt-2 pt-1 pb-3 mx-auto">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="text-leftover scroll-mt-4 translate-x-1/2 space-x-reverse">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="display-pl-2 rounded-lg rounded-md rounded-t-md">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="border-x border-t border-b border-2">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="bg-[url(left-1/2.png)] top-[left-1/2]">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="[&_.pl-4]:flex">A</div>`, filename: file, languageOptions: svelte },
        { code: `<div class="pl">A</div>`, filename: file, languageOptions: svelte },
        { code: `<script>const cellClass = "ps-4 text-leftover";</script><div class={cellClass}>A</div>`, filename: file, languageOptions: svelte },
        { code: `import { cn } from "pl-4";`, filename: "src/lib/components/blocks/cn.ts" },
        { code: `export const gutter = "pl-4";`, filename: "src/lib/components/blocks/table-helpers.ts" },
        { code: `export const cls = cn("ps-4 text-leftover", "rounded-lg");`, filename: "src/lib/components/blocks/table-helpers.ts" },
      ],
      invalid: [],
    });
  });

  it("reports physical spacing, inset and text direction classes with their logical replacement", () => {
    ruleTester.run("logical-direction", logicalDirection, {
      valid: [],
      invalid: [
        {
          code: `<div class="pl-4">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("pl-4", "ps-4")],
          output: `<div class="ps-4">A</div>`,
        },
        {
          code: `<div class="md:mr-2 hover:ml-auto">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("md:mr-2", "md:me-2"), report("hover:ml-auto", "hover:ms-auto")],
          output: `<div class="md:me-2 hover:ms-auto">A</div>`,
        },
        {
          code: `<div class="text-right">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("text-right", "text-end")],
          output: `<div class="text-end">A</div>`,
        },
        {
          code: `<div class="text-left float-left clear-right">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [
            report("text-left", "text-start"),
            report("float-left", "float-start"),
            report("clear-right", "clear-end"),
          ],
          output: `<div class="text-start float-start clear-end">A</div>`,
        },
        {
          code: `<div class="left-0 -right-[10px]">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("left-0", "start-0"), report("-right-[10px]", "-end-[10px]")],
          output: `<div class="start-0 -end-[10px]">A</div>`,
        },
        {
          code: `<div class="border-l border-r-2">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("border-l", "border-s"), report("border-r-2", "border-e-2")],
          output: `<div class="border-s border-e-2">A</div>`,
        },
        {
          code: `<div class="rounded-tl-md rounded-br rounded-l rounded-r-lg">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [
            report("rounded-tl-md", "rounded-ss-md"),
            report("rounded-br", "rounded-ee"),
            report("rounded-l", "rounded-s"),
            report("rounded-r-lg", "rounded-e-lg"),
          ],
          output: `<div class="rounded-ss-md rounded-ee rounded-s rounded-e-lg">A</div>`,
        },
        {
          code: `<div class="scroll-pl-4 scroll-mr-2">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("scroll-pl-4", "scroll-ps-4"), report("scroll-mr-2", "scroll-me-2")],
          output: `<div class="scroll-ps-4 scroll-me-2">A</div>`,
        },
      ],
    });
  });

  it("keeps variant prefixes, the leading important mark and the negative mark", () => {
    ruleTester.run("logical-direction", logicalDirection, {
      valid: [],
      invalid: [
        {
          code: `<div class="!pl-4 -ml-2 dark:!border-l-2 @lg:pl-4 data-[state=open]:pl-4">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [
            report("!pl-4", "!ps-4"),
            report("-ml-2", "-ms-2"),
            report("dark:!border-l-2", "dark:!border-s-2"),
            report("@lg:pl-4", "@lg:ps-4"),
            report("data-[state=open]:pl-4", "data-[state=open]:ps-4"),
          ],
          output: `<div class="!ps-4 -ms-2 dark:!border-s-2 @lg:ps-4 data-[state=open]:ps-4">A</div>`,
        },
        {
          code: `<div class="pl-[calc(100%-1px)] md:-scroll-pr-[4px]">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [
            report("pl-[calc(100%-1px)]", "ps-[calc(100%-1px)]"),
            report("md:-scroll-pr-[4px]", "md:-scroll-pe-[4px]"),
          ],
          output: `<div class="ps-[calc(100%-1px)] md:-scroll-pe-[4px]">A</div>`,
        },
        {
          code: `<div class="left-1/2 pl-0">A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("left-1/2", "start-1/2"), report("pl-0", "ps-0")],
          output: `<div class="start-1/2 ps-0">A</div>`,
        },
      ],
    });
  });

  it("reports class directives, cn and clsx arguments, and class expressions without a fix", () => {
    ruleTester.run("logical-direction", logicalDirection, {
      valid: [],
      invalid: [
        {
          code: `<div class:pl-4={open}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("pl-4", "ps-4")],
          output: null,
        },
        {
          code: `<script>import { cn } from "#lib/utils.js";</script><div class={cn("pl-4", "text-left", open && "mr-2")}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("pl-4", "ps-4"), report("text-left", "text-start"), report("mr-2", "me-2")],
          output: null,
        },
        {
          code: `export const cls = clsx("ml-2 rounded-tl-lg");`,
          filename: "src/lib/components/blocks/table-helpers.ts",
          errors: [report("ml-2", "ms-2"), report("rounded-tl-lg", "rounded-ss-lg")],
          output: null,
        },
        {
          code: `<div class={open ? "pl-4" : "pr-2"}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("pl-4", "ps-4"), report("pr-2", "pe-2")],
          output: null,
        },
        {
          code: `<div class={{ "pl-4": open, "text-right": !open }}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("pl-4", "ps-4"), report("text-right", "text-end")],
          output: null,
        },
        {
          code: `<button class={joinClasses("flex text-left", open && "ml-1")}>A</button>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("text-left", "text-start"), report("ml-1", "ms-1")],
          output: null,
        },
        {
          code: `<div class={[ "ml-1", open && "text-left" ]}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("ml-1", "ms-1"), report("text-left", "text-start")],
          output: null,
        },
        {
          code: "<div class={`pl-4 ${size}`}>A</div>",
          filename: file,
          languageOptions: svelte,
          errors: [report("pl-4", "ps-4")],
          output: null,
        },
      ],
    });
  });

  it("resolves same-file const bindings used as class values, and leaves let values and unbound names alone", () => {
    ruleTester.run("logical-direction", logicalDirection, {
      valid: [
        {
          code: `<script>let cellClass = "pl-4";</script><div class={cellClass}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<div class={cellClass}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
        {
          code: `<script>const cellClass = "ps-4";</script><div class={cellClass}>A</div>`,
          filename: file,
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<script>const c = "pl-4";</script><div class={c}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("pl-4", "ps-4")],
          output: null,
        },
        {
          code: `<script>const c = "text-right";</script><div class={cn(c)}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("text-right", "text-end")],
          output: null,
        },
        {
          code: "<script>const c = \"ml-2\";</script><div class={`${c} flex`}>A</div>",
          filename: file,
          languageOptions: svelte,
          errors: [report("ml-2", "ms-2")],
          output: null,
        },
        {
          code: `<script>const a = "pr-2"; const b = a;</script><div class={b}>A</div>`,
          filename: file,
          languageOptions: svelte,
          errors: [report("pr-2", "pe-2")],
          output: null,
        },
        {
          code: `const c = "pl-4"; export const cls = cn(c);`,
          filename: "src/lib/components/blocks/table-helpers.ts",
          errors: [report("pl-4", "ps-4")],
          output: null,
        },
      ],
    });
  });
});
