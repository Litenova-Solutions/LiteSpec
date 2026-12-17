import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import noNonConstAssertions from "../src/no-non-const-assertions.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};
const ts = { parser: tseslint.parser };

describe("no-non-const-assertions", () => {
  it("allows `as const` and `satisfies` in route, module, product, and screen files", () => {
    ruleTester.run("no-non-const-assertions", noNonConstAssertions, {
      valid: [
        {
          code: `export const currencies = ["EUR", "USD"] as const;`,
          filename: "src/lib/modules/expenses/currencies.ts",
          languageOptions: ts,
        },
        {
          code: `export const defaults = { pageSize: 25 } satisfies Record<string, number>;`,
          filename: "src/lib/components/product/pagination.ts",
          languageOptions: ts,
        },
        {
          code: `<script lang="ts">const labels = { title: "Expenses" } as const;</script><p>{labels.title}</p>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `export const defaults = { pageSize: 25 } satisfies Record<string, number>;`,
          filename: "src/lib/screens/expense-list/view.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `export const total = amount as string;`,
          filename: "src/lib/modules/expenses/total.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonConstAssertion", data: { assertion: "string" } }],
        },
        {
          code: `export const invoice = payload as Invoice;`,
          filename: "src/routes/invoices/+page.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonConstAssertion", data: { assertion: "Invoice" } }],
        },
        {
          code: `export const code = value as unknown;`,
          filename: "src/lib/components/product/codes.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonConstAssertion", data: { assertion: "unknown" } }],
        },
        {
          code: `export const label = <string>value;`,
          filename: "src/lib/modules/expenses/label.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonConstAssertion", data: { assertion: "string" } }],
        },
        {
          code: `export const total = amount as string;`,
          filename: "src/lib/screens/expense-list/view.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonConstAssertion", data: { assertion: "string" } }],
        },
      ],
    });
  });

  it("ignores assertions outside routes, modules, product, and screens, and in generated and api files", () => {
    ruleTester.run("no-non-const-assertions", noNonConstAssertions, {
      valid: [
        {
          code: `export const label = value as string;`,
          filename: "src/lib/components/ui/button/button.ts",
          languageOptions: ts,
        },
        {
          code: `export const label = value as string;`,
          filename: "src/lib/components/blocks/data-table.ts",
          languageOptions: ts,
        },
        {
          code: `export const invoice = payload as Invoice;`,
          filename: "src/lib/modules/invoicing/invoice.generated.ts",
          languageOptions: ts,
        },
        {
          code: `export const form = state as FormState;`,
          filename: "src/lib/screens/expense-list/forms.generated.svelte.ts",
          languageOptions: ts,
        },
        {
          code: `<script lang="ts">const row = data as Row;</script><p>{row}</p>`,
          filename: "src/lib/screens/expense-list/ExpenseListScreenShell.generated.svelte",
          languageOptions: svelte,
        },
        {
          code: `// Written by litespec sync from the records. Edit the records, then run litespec sync.\nexport const load = () => payload as Invoice;`,
          filename: "src/routes/expenses/+page.ts",
          languageOptions: ts,
        },
        {
          code: `export const invoice = payload as Invoice;`,
          filename: "src/lib/app/api/client.ts",
          languageOptions: ts,
        },
      ],
      invalid: [
        {
          code: `// Hand-written loader\nexport const load = () => payload as Invoice;`,
          filename: "src/routes/expenses/+page.ts",
          languageOptions: ts,
          errors: [{ messageId: "nonConstAssertion", data: { assertion: "Invoice" } }],
        },
      ],
    });
  });
});
