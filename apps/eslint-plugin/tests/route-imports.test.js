import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import routeImports from "../src/route-imports.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("route-imports", () => {
  it("allows the page type package, module entry points, the query cache, SvelteKit helpers, generated navigation, i18n and stylesheets", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `<script>import { createQuery } from "@tanstack/svelte-query";
import { ListPage } from "@litespec/ui-svelte";
import { listCheckInsQueryOptions } from "#lib/modules/health/index.ts";
import { goto } from "$app/navigation";
import { buildNavigation } from "$lib/app/navigation.generated";
import { title } from "$lib/i18n";
import "../styles.css";</script><script module>import { mark } from "#lib/app/litespec-records.ts";</script><ListPage title={title} />`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `import { noop } from "@tanstack/svelte-query";
import { readCheckInQueryOptions } from "#lib/modules/health/index";
import { load } from "./$types";`,
          filename: "src/routes/check-ins/[checkInId]/+page.ts",
        },
      ],
      invalid: [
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
          code: `<script>import { words } from "#lib/app/records-helpers.ts";</script><p>Text</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/app/records-helpers.ts" } }],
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

  it("lets a layout file import the frame code under #lib/app/ and nothing past the module entry points", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `<script>import { setSessionContext } from "#lib/app/session/session.ts";</script><slot />`,
          filename: "src/routes/+layout.svelte",
          languageOptions: svelte,
        },
        {
          code: `import { createAppQueryClient } from "#lib/app/api/client.ts";`,
          filename: "src/routes/(console)/+layout.ts",
        },
      ],
      invalid: [
        {
          code: `<script>import { checkInsQueryFn } from "#lib/modules/health/health-checks/list-check-ins/query.ts";</script><slot />`,
          filename: "src/routes/+layout.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/modules/health/health-checks/list-check-ins/query.ts" } }],
        },
        {
          code: `import { readSession } from "#lib/app/session/session.ts";`,
          filename: "src/routes/check-ins/+page.ts",
          errors: [{ messageId: "disallowedImport", data: { source: "#lib/app/session/session.ts" } }],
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
});
