import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import noSmContainerInBlocks from "../src/no-sm-container-in-blocks.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("no-sm-container-in-blocks", () => {
  it("allows @md: and @lg: container variants and the sm: viewport variant in blocks", () => {
    ruleTester.run("no-sm-container-in-blocks", noSmContainerInBlocks, {
      valid: [
        {
          code: `<div class="hidden @md:table-cell">Amount</div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="grid @lg:grid-cols-4 sm:grid-cols-2"><slot /></div>`,
          filename: "src/lib/components/blocks/metric-strip.svelte",
          languageOptions: svelte,
        },
        {
          code: `export const secondaryCellClass = "hidden @md:table-cell";`,
          filename: "src/lib/components/blocks/table-helpers.ts",
        },
        {
          code: `<script>const cellClass = "hidden @md:table-cell";</script><div class={cellClass}>Amount</div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class={cn("@md:flex", "hidden")}>Amount</div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<div class="@sm:flex">Amount</div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "smContainer", data: { token: "@sm:flex" } }],
        },
        {
          code: `<div class="hidden @sm:table-cell">Amount</div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "smContainer", data: { token: "@sm:table-cell" } }],
        },
        {
          code: `export const cellClass = "@sm:table-cell";`,
          filename: "src/lib/components/blocks/table-helpers.ts",
          errors: [{ messageId: "smContainer", data: { token: "@sm:table-cell" } }],
        },
        {
          code: `<script>const cellClass = \`@sm:table-cell\`;</script><div class={cellClass}>Amount</div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "smContainer", data: { token: "@sm:table-cell" } }],
        },
        {
          code: `<div class={"@sm:flex"}>Amount</div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "smContainer", data: { token: "@sm:flex" } }],
        },
        {
          code: `<div class={cn("@sm:hidden", "flex")}>Amount</div>`,
          filename: "src/lib/components/blocks/data-table.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "smContainer", data: { token: "@sm:hidden" } }],
        },
        {
          code: `export const cellClass = cn("@sm:table-cell", "hidden");`,
          filename: "src/lib/components/blocks/table-helpers.ts",
          errors: [{ messageId: "smContainer", data: { token: "@sm:table-cell" } }],
        },
      ],
    });
  });

  it("ignores the @sm: variant outside blocks", () => {
    ruleTester.run("no-sm-container-in-blocks", noSmContainerInBlocks, {
      valid: [
        {
          code: `<div class="@sm:flex">Label</div>`,
          filename: "src/lib/components/ui/button/button.svelte",
          languageOptions: svelte,
        },
        {
          code: `export const cellClass = "@sm:table-cell";`,
          filename: "src/lib/modules/expenses/cells.ts",
        },
      ],
      invalid: [],
    });
  });

  it("treats registry/blocks as a block folder, matched on whole path segments", () => {
    ruleTester.run("no-sm-container-in-blocks", noSmContainerInBlocks, {
      valid: [
        {
          code: `<div class="@sm:flex">Amount</div>`,
          filename: "registry/other/data-table.svelte",
          languageOptions: svelte,
        },
        {
          code: `<div class="@sm:flex">Amount</div>`,
          filename: "myregistry/blocks/data-table.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<div class="@sm:flex">Amount</div>`,
          filename: "registry/blocks/data-table.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "smContainer", data: { token: "@sm:flex" } }],
        },
        {
          code: `<div class="@sm:flex">Amount</div>`,
          filename: "D:\\Personal-Projects\\LiteSpec\\registry\\blocks\\data-table.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "smContainer", data: { token: "@sm:flex" } }],
        },
      ],
    });
  });
});
