import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import thinRouteScript from "../src/thin-route-script.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};

const mark = `<script module lang="ts">
  export const litespec = { implements: "screen/storefront-web.expense-list" } as const;
</script>

`;

describe("thin-route-script", () => {
  it("refuses data calls, route state, and functions in a page script", () => {
    ruleTester.run("thin-route-script", thinRouteScript, {
      valid: [
        {
          code: `${mark}<script>import { expenseListScreen } from "#lib/screens/expense-list/state.svelte.ts";\nconst screen = expenseListScreen();</script><ListPage labels={screen.labels} rows={screen.rows} />`,
            filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `${mark}<script>let { data } = $props();\nconst record = $derived(data.expense);</script><DetailPage record={record} />`,
          filename: "src/routes/expenses/[expenseId]/+page.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script>const query = createQuery(() => options());\nlet draft = $state("");\nfunction rowHref(row) { return row.id; }</script><p>{draft}</p>`,
          filename: "src/lib/screens/expense-list/view.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script>let { children } = $props();</script>{@render children()}`,
          filename: "src/routes/+layout.svelte",
          languageOptions: svelte,
        },
        {
          code: `<script>import { createForm } from "@tanstack/svelte-form";\nconst form = createForm(() => ({}));</script><p>Form</p>`,
          filename: "src/lib/screens/expense-list/form.svelte",
          languageOptions: svelte,
        },
        {
          code: `${mark}<script>import { createSubmitExpenseForm } from "#lib/screens/submit-expense/forms.generated.svelte.ts";\nconst form = createSubmitExpenseForm(queryClient);</script><FormPage />`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${mark}<script>import { createQuery } from "@tanstack/svelte-query";\nconst query = createQuery(() => listExpensesQueryOptions());</script><ListPage />`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "thickRouteScript", data: { name: "createQuery" } }],
        },
        {
          code: `${mark}<script>let draft = $state("");</script><p>{draft}</p>`,
        filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "routeState", data: { name: "draft" } }],
        },
        {
          code: `${mark}<script>function rowHref(row) { return "/expenses/" + row.id; }</script><ListPage />`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "thickRouteScript", data: { name: "rowHref" } }],
        },
        {
          code: `${mark}<script>import { createForm } from "@tanstack/svelte-form";\nconst form = createForm(() => ({}));</script><FormPage />`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          errors: [{ messageId: "thickRouteScript", data: { name: "createForm" } }],
        },
      ],
    });
  });
});
