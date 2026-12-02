import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import routeImports from "../src/route-imports.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

describe("route-imports", () => {
  it("allows the page type package, module entry points, app helpers, generated navigation and i18n", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `<script>import { ListPage } from "@litespec/ui-svelte";
import { checkInsQueryFn } from "#lib/modules/health/check-ins-query.ts";
import { goto } from "$app/navigation";
import { buildNavigation } from "$lib/app/navigation.generated";
import { title } from "$lib/i18n";</script><ListPage title={title} />`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `<script>import { QueryClient } from "@tanstack/svelte-query";</script><p>Text</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
          errors: [
            { messageId: "disallowedImport", data: { source: "@tanstack/svelte-query" } },
          ],
        },
      ],
    });
  });

  it("ignores imports outside route files", () => {
    ruleTester.run("route-imports", routeImports, {
      valid: [
        {
          code: `import { QueryClient } from "@tanstack/svelte-query";`,
          filename: "src/lib/modules/health/check-ins-query.ts",
        },
      ],
      invalid: [],
    });
  });
});
