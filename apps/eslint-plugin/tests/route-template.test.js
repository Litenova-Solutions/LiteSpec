import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import routeTemplate from "../src/route-template.js";

const ruleTester = new RuleTester();
const svelte = { parser: svelteParser };

const options = [
  {
    archetypeTemplates: { list: "ListPage", detail: "DetailPage" },
    screenArchetypes: { expenses: "list", "/expenses/[id]/": "detail" },
  },
];

describe("route-template", () => {
  it("allows a route that composes its template, an unmapped route, and any route without options", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [
        { code: `<ListPage title="Expenses" />`, filename: "src/routes/expenses/+page.svelte", languageOptions: svelte, options },
        { code: `<ListPage title="Expenses" />`, filename: "src/routes/(app)/expenses/+page.svelte", languageOptions: svelte, options },
        { code: `<p>Settings</p>`, filename: "src/routes/settings/+page.svelte", languageOptions: svelte, options },
        { code: `<p>Expenses</p>`, filename: "src/routes/expenses/+page.svelte", languageOptions: svelte },
        { code: `<p>Expenses</p>`, filename: "src/routes/expenses/+layout.svelte", languageOptions: svelte, options },
        { code: `<p>Home</p>`, filename: "src/routes/archetype-free/+page.svelte", languageOptions: svelte, options: [{ archetypeTemplates: { list: "ListPage" }, screenArchetypes: {} }] },
      ],
      invalid: [],
    });
  });

  it("reports a route that does not compose the template of its archetype", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [],
      invalid: [
        {
          code: `<div class="page"><h1>Expenses</h1></div>`,
          filename: "src/routes/expenses/+page.svelte",
          languageOptions: svelte,
          options,
          errors: [{ messageId: "missingTemplate", data: { route: "expenses", archetype: "list", template: "ListPage" } }],
        },
        {
          code: `<ListPage title="Expense" />`,
          filename: "src/routes/expenses/[id]/+page.svelte",
          languageOptions: svelte,
          options,
          errors: [{ messageId: "missingTemplate", data: { route: "expenses/[id]", archetype: "detail", template: "DetailPage" } }],
        },
      ],
    });
  });
});
