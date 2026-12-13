import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import routeTemplate from "../src/route-template.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};

// The shape `litespec sync` writes: each screen is `"<id>": {`, its template
// line follows its archetype line, and the entry closes with `  },`. The
// bare screen has no template line, and the screen after it does, so a match
// that ran past the bare entry would wrongly find ListPage.
const contract = `// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const screens = {
  "screen/claimwick-app.home": {
    id: "screen/claimwick-app.home",
    route: "/",
    archetype: "home",
    template: "HomePage",
    href: (): string => "/",
    offers: ["use-case/spending.list-expenses"] as const,
    permissions: ["permission/list-expenses"] as const,
    states: ["loading", "empty", "error"] as const,
    leadsTo: {
      "screen/claimwick-app.expense-list": (): string => "/expenses",
    } as const,
  },
  "screen/claimwick-app.expense-list": {
    id: "screen/claimwick-app.expense-list",
    route: "/expenses",
    archetype: "list",
    template: "ListPage",
    href: (): string => "/expenses",
    offers: ["use-case/spending.list-expenses", "use-case/spending.submit-expense"] as const,
    permissions: ["permission/list-expenses", "permission/request-expense"] as const,
    states: ["first-use", "no-results", "loading", "error"] as const,
    columns: [
      { name: "expenseId", kind: "id" },
      { name: "amount", kind: "money" },
    ] as const,
    list: {
      filters: [] as const,
      identity: "expenseId",
      rowOpens: "screen/claimwick-app.expense-record",
      defaultLimit: 25,
    } as const,
    leadsTo: {
      "screen/claimwick-app.new-expense": (): string => "/expenses/new",
    } as const,
  },
  "screen/claimwick-app.bare": {
    id: "screen/claimwick-app.bare",
    route: "/bare",
    archetype: "custom",
    href: (): string => "/bare",
    offers: [] as const,
    permissions: [] as const,
    states: [] as const,
    leadsTo: {} as const,
  },
  "screen/claimwick-app.settings": {
    id: "screen/claimwick-app.settings",
    route: "/settings",
    archetype: "custom",
    template: "PageFrame",
    href: (): string => "/settings",
    offers: [] as const,
    permissions: [] as const,
    states: [] as const,
    leadsTo: {} as const,
  },
} as const;
`;

/**
 * A temp project root. It holds the screen contract when the text is given.
 * @param {string | null} text the contract text, or null for no contract.
 * @returns {string} the project root.
 */
function projectRoot(text) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "route-template-"));
  if (text !== null) {
    const file = path.join(root, "src", "lib", "app", "screen-contracts.generated.ts");
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, text);
  }
  return root;
}

const withContract = projectRoot(contract);
const withoutContract = projectRoot(null);

/**
 * A route file under a project root.
 * @param {string} root the project root.
 * @param {string} route the route folder under src/routes.
 * @returns {string} the page file path.
 */
function pageOf(root, route) {
  return path.join(root, "src", "routes", route, "+page.svelte");
}

/**
 * The module script that marks a route as a screen.
 * @param {string} screen the screen id.
 * @returns {string} the script element.
 */
function markOf(screen) {
  return `<script module lang="ts">\n  export const litespec = { implements: "${screen}" } as const satisfies LiteSpecMark;\n</script>\n\n`;
}

const expenses = pageOf(withContract, "expenses");
const expenseList = "screen/claimwick-app.expense-list";

describe("route-template", () => {
  it("allows a route that renders the template its screen names", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [
        {
          code: `${markOf(expenseList)}<ListPage title="Expenses" />`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<ListPage title="Expenses" />`,
          filename: pageOf(withContract, "(app)/expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if true}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#snippet body()}<ListPage title="Expenses" />{/snippet}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf("screen/claimwick-app.settings")}<PageFrame title="Settings" />`,
          filename: pageOf(withContract, "settings"),
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });

  it("allows a route whose screen names no template, and a route with no screen to check", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [
        {
          code: `${markOf("screen/claimwick-app.bare")}<p>Bare</p>`,
          filename: pageOf(withContract, "bare"),
          languageOptions: svelte,
        },
        {
          code: `<p>Expenses</p>`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf("screen/claimwick-app.unknown")}<p>Unknown</p>`,
          filename: pageOf(withContract, "unknown"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<p>Expenses</p>`,
          filename: pageOf(withoutContract, "expenses"),
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });

  it("reports a route that renders another template than its screen names", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [],
      invalid: [
        {
          code: `${markOf(expenseList)}<PageFrame title="Expenses" />`,
          filename: expenses,
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "expenses", screen: expenseList, template: "ListPage" },
            },
          ],
        },
        {
          code: `${markOf("screen/claimwick-app.settings")}<ListPage title="Settings" />`,
          filename: pageOf(withContract, "settings"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "settings", screen: "screen/claimwick-app.settings", template: "PageFrame" },
            },
          ],
        },
        {
          code: `${markOf("screen/claimwick-app.settings")}<p>Settings</p>`,
          filename: pageOf(withContract, "settings"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "settings", screen: "screen/claimwick-app.settings", template: "PageFrame" },
            },
          ],
        },
      ],
    });
  });
});
