import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import moduleEntryImports from "../src/module-entry-imports.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };
const ts = { parser: tseslint.parser };

describe("module-entry-imports", () => {
  it("refuses imports past another module entry point and into another screen", () => {
    ruleTester.run("module-entry-imports", moduleEntryImports, {
      valid: [
        {
          code: `import { SignInRequiredError } from "../../sign-in-required.ts";\nexport const errorType = SignInRequiredError;`,
          filename: "src/lib/modules/health/health-checks/list-check-ins/query.ts",
          languageOptions: ts,
        },
        {
          code: `import { listCheckInsQueryOptions } from "#lib/modules/health/index.ts";\nexport const options = listCheckInsQueryOptions;`,
          filename: "src/lib/screens/check-in-list/queries.ts",
          languageOptions: ts,
        },
        {
          code: `import { checkInListScreen } from "./state.svelte.ts";\nexport const screen = checkInListScreen;`,
          filename: "src/lib/screens/check-in-list/prefetch.ts",
          languageOptions: ts,
        },
        {
          code: `import { listCheckInsQueryOptions } from "#lib/modules/health/index";\nexport const options = listCheckInsQueryOptions;`,
          filename: "src/lib/modules/reporting/summary/query.ts",
          languageOptions: ts,
        },
        {
          code: `import { anything } from "#lib/modules/health/health-checks/list-check-ins/query.ts";`,
          filename: "src/routes/check-ins/+page.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `import { listCheckInsQueryOptions } from "#lib/modules/health/health-checks/list-check-ins/query.ts";\nexport const options = listCheckInsQueryOptions;`,
          filename: "src/lib/screens/check-in-list/queries.ts",
          languageOptions: ts,
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "#lib/modules/health/health-checks/list-check-ins/query.ts" },
            },
          ],
        },
        {
          code: `import { listCheckInsQueryOptions } from "#lib/modules/health/health-checks/list-check-ins/query.ts";\nexport const options = listCheckInsQueryOptions;`,
          filename: "src/lib/modules/reporting/summary/query.ts",
          languageOptions: ts,
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "#lib/modules/health/health-checks/list-check-ins/query.ts" },
            },
          ],
        },
        {
          code: `import { toRows } from "../../../modules/health/health-checks/list-check-ins/types.ts";\nexport const rows = toRows;`,
          filename: "src/lib/screens/check-in-list/view.ts",
          languageOptions: ts,
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "../../../modules/health/health-checks/list-check-ins/types.ts" },
            },
          ],
        },
        {
          code: `import { checkInRecordScreen } from "../check-in-record/state.svelte.ts";\nexport const screen = checkInRecordScreen;`,
          filename: "src/lib/screens/check-in-list/state.svelte.ts",
          languageOptions: ts,
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "../check-in-record/state.svelte.ts" },
            },
          ],
        },
        {
          code: `<script>import { loadRows } from "#lib/modules/health/health-checks/list-check-ins/query.ts";</script><p>Summary</p>`,
          filename: "src/lib/modules/reporting/screens/summary/view.svelte",
          languageOptions: svelte,
          errors: [
            {
              messageId: "disallowedImport",
              data: { source: "#lib/modules/health/health-checks/list-check-ins/query.ts" },
            },
          ],
        },
      ],
    });
  });
});
