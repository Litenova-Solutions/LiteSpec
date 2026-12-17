import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import blockImports from "../src/block-imports.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("block-imports", () => {
  it("allows primitives, product pieces, and app glue in blocks", () => {
    ruleTester.run("block-imports", blockImports, {
      valid: [
        {
          code: `<script>import Button from "#lib/components/ui/button/button.svelte";
import { Money } from "#lib/components/product/money.svelte";
import { cn } from "#lib/app/utils.ts";</script><section><slot /></section>`,
          filename: "src/lib/components/blocks/metric-strip.svelte",
          languageOptions: svelte,
        },
        {
          code: `import { formatAmount } from "#lib/components/product/money.ts";
export const label = formatAmount;`,
          filename: "src/lib/components/blocks/table-helpers.ts",
        },
      ],
      invalid: [
        {
          code: `<script>import { listInvoices } from "#lib/modules/invoicing/index.ts";</script><section><slot /></section>`,
          filename: "src/lib/components/blocks/metric-strip.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "disallowedImport", data: { source: "#lib/modules/invoicing/index.ts" } },
          ],
        },
        {
          code: `import { invoicesQuery } from "#lib/modules/invoicing/list-invoices/query.ts";
export const query = invoicesQuery;`,
          filename: "src/lib/components/blocks/data-table.ts",
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "#lib/modules/invoicing/list-invoices/query.ts" },
            },
          ],
        },
        {
          code: `<script>import Page from "../../../routes/expenses/+page.svelte";</script><section><slot /></section>`,
          filename: "src/lib/components/blocks/metric-strip.svelte",
          languageOptions: svelte,
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "../../../routes/expenses/+page.svelte" },
            },
          ],
        },
        {
          code: `import { invoicesQuery } from "../../modules/invoicing/list-invoices/query.ts";
export const query = invoicesQuery;`,
          filename: "src/lib/components/blocks/data-table.ts",
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "../../modules/invoicing/list-invoices/query.ts" },
            },
          ],
        },
        {
          code: `export const load = () => import("#lib/modules/invoicing/index.ts");`,
          filename: "src/lib/components/blocks/data-table.ts",
          errors: [
            { messageId: "disallowedImport", data: { source: "#lib/modules/invoicing/index.ts" } },
          ],
        },
      ],
    });
  });

  it("ignores module and route imports outside blocks", () => {
    ruleTester.run("block-imports", blockImports, {
      valid: [
        {
          code: `import { listInvoices } from "#lib/modules/invoicing/index.ts";
export const query = listInvoices;`,
          filename: "src/routes/expenses/+page.ts",
        },
        {
          code: `import { readInvoice } from "#lib/modules/invoicing/read-invoice/query.ts";
export const query = readInvoice;`,
          filename: "src/lib/components/product/invoice.ts",
        },
      ],
      invalid: [],
    });
  });

  it("treats registry/blocks as a block folder, matched on whole path segments", () => {
    ruleTester.run("block-imports", blockImports, {
      valid: [
        {
          code: `import { listInvoices } from "#lib/modules/invoicing/index.ts";`,
          filename: "registry/other/metric-strip.ts",
        },
        {
          code: `import { listInvoices } from "#lib/modules/invoicing/index.ts";`,
          filename: "myregistry/blocks/metric-strip.ts",
        },
      ],
      invalid: [
        {
          code: `import { listInvoices } from "#lib/modules/invoicing/index.ts";`,
          filename: "registry/blocks/metric-strip.ts",
          errors: [
            { messageId: "disallowedImport", data: { source: "#lib/modules/invoicing/index.ts" } },
          ],
        },
        {
          code: `import { listInvoices } from "#lib/modules/invoicing/index.ts";`,
          filename: "D:\\Personal-Projects\\LiteSpec\\registry\\blocks\\metric-strip.ts",
          errors: [
            { messageId: "disallowedImport", data: { source: "#lib/modules/invoicing/index.ts" } },
          ],
        },
      ],
    });
  });
});
