import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import noRawFetch from "../src/no-raw-fetch.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const ts = { parser: tseslint.parser };

describe("no-raw-fetch", () => {
  it("refuses global fetch calls outside transport glue", () => {
    ruleTester.run("no-raw-fetch", noRawFetch, {
      valid: [
        {
          code: `export const rows = () => listCheckIns({ fetchFn });`,
          filename: "src/lib/modules/health/list-check-ins/query.ts",
          languageOptions: ts,
        },
        {
          code: `export async function load(fetchFn: typeof fetch = fetch) { return fetchFn("/api/check-ins"); }`,
          filename: "src/lib/modules/health/list-check-ins/query.ts",
          languageOptions: ts,
        },
        {
          code: `export const refresh = () => client.fetch("/api/check-ins");`,
          filename: "src/lib/screens/check-in-list/queries.ts",
          languageOptions: ts,
        },
        {
          code: `export const load = () => fetch("/api/check-ins");`,
          filename: "src/lib/app/api/client.ts",
          languageOptions: ts,
        },
        {
          code: `export const load = () => fetch("/api/check-ins");`,
          filename: "src/lib/api.generated.ts",
          languageOptions: ts,
        },
        {
          code: `export const load = () => fetch("/api/check-ins");`,
          filename: "src/lib/api.gen.ts",
          languageOptions: ts,
        },
        {
          code: `export const load = () => fetch("/api/check-ins");`,
          filename: "packages/api/src/client.gen.ts",
          languageOptions: ts,
        },
        {
          code: `export const load = () => fetch("/api/check-ins");`,
          filename: "packages/api/src/default.gen.ts",
          languageOptions: ts,
        },
        {
          code: `export const load = () => fetch("/api/check-ins");`,
          filename: "src/hooks.server.ts",
          languageOptions: ts,
        },
        {
          code: `<script>const rows = listCheckInsQueryOptions();</script><p>Check-ins</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `export const load = () => fetch("/api/check-ins");`,
          filename: "src/lib/modules/health/list-check-ins/query.ts",
          languageOptions: ts,
          errors: [{ messageId: "rawFetch" }],
        },
        {
          code: `export const load = () => fetch("/api/check-ins");`,
          filename: "src/lib/app/apiary/client.ts",
          languageOptions: ts,
          errors: [{ messageId: "rawFetch" }],
        },
        {
          code: `export const load = () => globalThis.fetch("/api/check-ins");`,
          filename: "src/lib/screens/check-in-list/queries.ts",
          languageOptions: ts,
          errors: [{ messageId: "rawFetch" }],
        },
        {
          code: `<script>await fetch("/api/check-ins");</script><p>Check-ins</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "rawFetch" }],
        },
      ],
    });
  });
});
