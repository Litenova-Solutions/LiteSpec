import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import routeImports from "../src/route-imports.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("route-imports", () => {
  it("allows components, blocks, product, screens, app glue, module entry points, the query cache, SvelteKit helpers, generated contracts, i18n and stylesheets", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `<script>import Button from "#lib/components/ui/button/button.svelte";
import { PageFrame } from "#lib/components/blocks/page-frame.svelte";
import { Money } from "#lib/components/product/money.svelte";
import { expenseListScreen } from "#lib/screens/expense-list/state.svelte.ts";
import { buildNavigation } from "#lib/app/navigation.generated";
import { screenContracts } from "#lib/app/screen-contracts.generated";
import { listInvoicesQueryOptions } from "#lib/modules/invoicing/index.ts";
import { createQuery } from "@tanstack/svelte-query";
import { goto } from "$app/navigation";
import { title } from "$lib/i18n";
import "../app.css";</script><p>Invoices</p>`,
          filename: "src/routes/invoices/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `import { readInvoiceQueryOptions } from "#lib/modules/invoicing/index.js";`,
          filename: "src/routes/invoices/[invoiceId]/+page.ts",
        },
        {
          code: `import { noop } from "@tanstack/svelte-query";
import { readInvoiceQueryOptions } from "#lib/modules/invoicing/index";
import { load } from "./$types";`,
          filename: "src/routes/invoices/[invoiceId]/+page.ts",
        },
        {
          code: `import { readSession } from "#lib/app/session/session.ts";`,
          filename: "src/routes/invoices/+page.ts",
        },
        {
          code: `<script>import { setSessionContext } from "#lib/app/session/session.ts";</script><slot />`,
          filename: "src/routes/+layout.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<script>import { Money } from "#lib/domain/money.svelte";</script><p>Text</p>`,
          filename: "src/routes/invoices/+page.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "disallowedImport", data: { source: "#lib/domain/money.svelte" } },
          ],
        },
        {
          code: `<script>import { Chart } from "#lib/components/charts/chart.svelte";</script><p>Text</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "disallowedImport", data: { source: "#lib/components/charts/chart.svelte" } },
          ],
        },
        {
          code: `<script>import { checkInsQueryFn } from "#lib/modules/health/health-checks/list-check-ins/query.ts";</script><p>Text</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "#lib/modules/health/health-checks/list-check-ins/query.ts" },
            },
          ],
        },
        {
          code: `<script>import { Dialog } from "bits-ui";</script><p>Text</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "bits-ui" } }],
        },
        {
          code: `import { load } from "../$types";`,
          filename: "src/routes/check-ins/[checkInId]/+page.ts",
          errors: [{ messageId: "disallowedImport", data: { source: "../$types" } }],
        },
      ],
    });
  });

  it("ignores imports outside route files", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `import { Dialog } from "bits-ui";`,
          filename: "src/lib/modules/health/check-ins-query.ts",
        },
      ],
      invalid: [],
    });
  });

  it("allows the import sources named in the allow option, matched exactly", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `<script>import { PreviewLocale } from "#lib/catalog.js";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["#lib/catalog.js"] }],
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<script>import { PreviewLocale } from "#lib/catalog.js";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/catalog.js" } }],
        },
        {
          code: `<script>import { PreviewLocale } from "#lib/other.js";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["#lib/catalog.js"] }],
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/other.js" } }],
        },
        {
          code: `<script>import { PreviewLocale } from "#lib/catalog.jsx";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["#lib/catalog.js"] }],
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/catalog.jsx" } }],
        },
      ],
    });
  });

  it("allows import sources that match a wildcard allow entry by prefix", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `<script>import { Shell } from "@acme/ui/shell";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["@acme/ui/*"] }],
          languageOptions: svelte,
        },
        {
          code: `<script>import { Floorplans } from "@acme/ui/floorplans";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["@acme/ui/*"] }],
          languageOptions: svelte,
        },
        {
          code: `<script>import { GalleryCard } from "#lib/dev/gallery/gallery-cards.svelte";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["#lib/dev/gallery/*"] }],
          languageOptions: svelte,
        },
        {
          code: `<script>import { Shell } from "@acme/ui/shell";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["@acme/ui*"] }],
          languageOptions: svelte,
        },
        {
          code: `<script>import { Shell } from "@acme/ui/shell/index.js";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["@acme/ui/*", "#lib/catalog.js"] }],
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<script>import { Shell } from "@acme/ui";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["@acme/ui/*"] }],
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "@acme/ui" } }],
        },
        {
          code: `<script>import { Other } from "@acme/other/shell";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["@acme/ui/*"] }],
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "@acme/other/shell" } }],
        },
        {
          code: `<script>import { GalleryCard } from "#lib/dev/cards.svelte";</script><p>Catalog</p>`,
          filename: "src/routes/+page.svelte",
          options: [{ allow: ["#lib/dev/gallery/*"] }],
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/dev/cards.svelte" } }],
        },
      ],
    });
  });

  it("allows @sveltejs/kit, checks dynamic import(), narrows .generated to a suffix, and keeps #lib/app/api/ out of page files", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `import { redirect } from "@sveltejs/kit";`,
          filename: "src/routes/invoices/+page.ts",
        },
        {
          code: `export const frame = () => import("#lib/components/blocks/page-frame.svelte");`,
          filename: "src/routes/invoices/[invoiceId]/+page.ts",
        },
        {
          code: `import { api } from "#lib/app/api/client.ts";`,
          filename: "src/routes/+layout.ts",
        },
        {
          code: `<script>import { screens } from "#lib/app/screen-contracts.generated.ts";</script><p>Invoices</p>`,
          filename: "src/routes/invoices/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `const target = "#lib/other/page.svelte"; export const loadPage = () => import(target);`,
          filename: "src/routes/invoices/+page.ts",
        },
      ],
      invalid: [
        {
          code: `export const chart = () => import("bits-ui");`,
          filename: "src/routes/check-ins/+page.ts",
          errors: [{ messageId: "disallowedImport", data: { source: "bits-ui" } }],
        },
        {
          code: `<script>import { api } from "#lib/app/api/client.ts";</script><p>Invoices</p>`,
          filename: "src/routes/invoices/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/app/api/client.ts" } }],
        },
        {
          code: `import { api } from "#lib/app/api/client.ts";`,
          filename: "src/routes/invoices/+page.ts",
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/app/api/client.ts" } }],
        },
        {
          code: `<script>const client = () => import("#lib/app/api/client.ts");</script><p>Invoices</p>`,
          filename: "src/routes/invoices/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/app/api/client.ts" } }],
        },
        {
          code: "export const chart = () => import(`bits-ui`);",
          filename: "src/routes/check-ins/+page.ts",
          errors: [{ messageId: "disallowedImport", data: { source: "bits-ui" } }],
        },
        {
          code: `<script>import { value } from "#lib/foo.generated/bar.js";</script><p>Invoices</p>`,
          filename: "src/routes/invoices/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/foo.generated/bar.js" } }],
        },
      ],
    });
  });
});
