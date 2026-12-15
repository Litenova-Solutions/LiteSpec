import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import noLegacySvelteStores from "../src/no-legacy-svelte-stores.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const ts = { parser: tseslint.parser };

describe("no-legacy-svelte-stores", () => {
  it("refuses svelte/store and $app/stores imports", () => {
    ruleTester.run("no-legacy-svelte-stores", noLegacySvelteStores, {
      valid: [
        {
          code: `<script>import { page } from "$app/state";\nconst path = page.url.pathname;</script><p>{path}</p>`,
          filename: "src/routes/+layout.svelte",
          languageOptions: svelte,
        },
        {
          code: `let count = $state(0);\nexport const total = () => count;`,
          filename: "src/lib/screens/check-in-list/state.svelte.ts",
          languageOptions: ts,
        },
        {
          code: `import { createQuery } from "@tanstack/svelte-query";\nexport const query = createQuery;`,
          filename: "src/lib/screens/check-in-list/state.svelte.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `import { writable } from "svelte/store";\nexport const note = writable("");`,
          filename: "src/lib/screens/check-in-record/state.svelte.ts",
          languageOptions: ts,
          errors: [{ messageId: "legacyStore", data: { source: "svelte/store" } }],
        },
        {
          code: `<script>import { page } from "$app/stores";\nconst path = $page.url.pathname;</script><p>{path}</p>`,
          filename: "src/routes/+layout.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "legacyStore", data: { source: "$app/stores" } }],
        },
        {
          code: `export const load = () => import("svelte/store");`,
          filename: "src/lib/modules/health/store.ts",
          languageOptions: ts,
          errors: [{ messageId: "legacyStore", data: { source: "svelte/store" } }],
        },
      ],
    });
  });
});
