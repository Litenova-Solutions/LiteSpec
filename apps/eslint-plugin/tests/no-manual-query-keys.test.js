import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import noManualQueryKeys from "../src/no-manual-query-keys.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const ts = { parser: tseslint.parser };

describe("no-manual-query-keys", () => {
  it("refuses hand-written query key arrays in routes, screens, and modules", () => {
    ruleTester.run("no-manual-query-keys", noManualQueryKeys, {
      valid: [
        {
          code: `export const options = () => ({ queryKey: listCheckInsQueryKey(), queryFn: loadRows });`,
          filename: "src/lib/modules/health/list-check-ins/query.ts",
          languageOptions: ts,
        },
        {
          code: `export const options = () => ({ queryKey: readCheckInQueryKey(checkInId), queryFn: loadRow });`,
          filename: "src/lib/screens/check-in-record/queries.ts",
          languageOptions: ts,
        },
        {
          code: `export const warm = (client) => client.query({ queryKey: options.queryKey, queryFn: options.queryFn });`,
          filename: "src/lib/screens/check-in-list/prefetch.ts",
          languageOptions: ts,
        },
        {
          code: `export const key = ["health", "check-ins"];`,
          filename: "src/lib/components/blocks/table-helpers.ts",
          languageOptions: ts,
        },
        {
          code: `export const options = { queryKey: ["health"] };`,
          filename: "src/lib/modules/health/query.generated.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `export const options = { queryKey: ["health", "check-ins"], queryFn: loadRows };`,
          filename: "src/lib/modules/health/list-check-ins/query.ts",
          languageOptions: ts,
          errors: [{ messageId: "manualQueryKey", data: { key: '["health", "check-ins"]' } }],
        },
        {
          code: `export const checkInQueryKey = ["health", "check-in"];`,
          filename: "src/lib/screens/check-in-record/queries.ts",
          languageOptions: ts,
          errors: [{ messageId: "manualQueryKey", data: { key: "checkInQueryKey" } }],
        },
        {
          code: `<script>const query = createQuery({ queryKey: ["health", "check-ins"], queryFn: loadRows });</script><p>Check-ins</p>`,
          filename: "src/routes/check-ins/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "manualQueryKey", data: { key: '["health", "check-ins"]' } }],
        },
      ],
    });
  });
});
