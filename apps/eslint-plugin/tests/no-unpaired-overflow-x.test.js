import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noUnpairedOverflowX from "../src/no-unpaired-overflow-x.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("no-unpaired-overflow-x", () => {
  it("allows overflow-x paired with the region role and tabindex in blocks", () => {
    ruleTester.run("no-unpaired-overflow-x", noUnpairedOverflowX, {
      valid: [
        {
          code: `<div class="overflow-x-auto" role="region" tabindex="0"><table><caption>Expenses</caption></table></div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="overflow-x-scroll" role="region" tabindex={0}><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class={cn("overflow-x-auto overflow-y-hidden")}><slot /></div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="overflow-x-auto overflow-y-hidden"><table><caption>Expenses</caption></table></div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="overflow-x-scroll overflow-y-hidden"><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="overflow-y-auto"><slot /></div>`,
          filename: "src/lib/components/blocks/nav-list.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="p-4"><slot /></div>`,
          filename: "src/lib/components/blocks/page-frame.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<div class="overflow-x-auto"><table><caption>Expenses</caption></table></div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
        {
          code: `<div class="overflow-x-auto" role="region"><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
        {
          code: `<div class="overflow-x-auto" tabindex="0"><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
        {
          code: `<section class="overflow-x-auto" role="group" tabindex="0"><slot /></section>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "section" } },
          ],
        },
        {
          code: `<div class:overflow-x-auto={wide}><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
        {
          code: `<div class={"overflow-x-auto"}><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
        {
          code: `<div class="overflow-x-auto" role="region" tabindex="-1"><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
        {
          code: `<div class="overflow-x-auto" role="region" tabindex={-1}><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
        {
          code: `<div class={cn("overflow-x-auto")}><slot /></div>`,
          filename: "src/lib/components/blocks/scroll-region.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
      ],
    });
  });

  it("ignores overflow-x outside blocks", () => {
    ruleTester.run("no-unpaired-overflow-x", noUnpairedOverflowX, {
      valid: [
        {
          code: `<div class="overflow-x-auto"><slot /></div>`,
          filename: "src/lib/components/ui/scroll-area/scroll-area.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="overflow-x-auto"><p>Expenses</p></div>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });

  it("treats registry/blocks as a block folder, matched on whole path segments", () => {
    ruleTester.run("no-unpaired-overflow-x", noUnpairedOverflowX, {
      valid: [
        {
          code: `<div class="overflow-x-auto"><table><caption>Expenses</caption></table></div>`,
          filename: "registry/other/data-table.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="overflow-x-auto" role="region" tabindex="0"><slot /></div>`,
          filename: "registry/blocks/data-table.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<div class="overflow-x-auto"><table><caption>Expenses</caption></table></div>`,
          filename: "registry/blocks/data-table.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
        {
          code: `<div class="overflow-x-auto"><table><caption>Expenses</caption></table></div>`,
          filename: "D:\\Personal-Projects\\LiteSpec\\registry\\blocks\\data-table.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "unpairedOverflowX", data: { token: "overflow-x-auto", tag: "div" } },
          ],
        },
      ],
    });
  });
});
