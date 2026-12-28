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
  "screen/storefront-web.home": {
    id: "screen/storefront-web.home",
    route: "/",
    archetype: "home",
    template: "HomePage",
    href: (): string => "/",
    offers: ["use-case/spending.list-expenses"] as const,
    permissions: ["permission/list-expenses"] as const,
    states: ["loading", "empty", "error"] as const,
    leadsTo: {
      "screen/storefront-web.expense-list": (): string => "/expenses",
    } as const,
  },
  "screen/storefront-web.expense-list": {
    id: "screen/storefront-web.expense-list",
    route: "/expenses",
    archetype: "list",
    template: "ListPage",
    shell: "ListScreenShell",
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
      rowOpens: "screen/storefront-web.expense-record",
      defaultLimit: 25,
    } as const,
    leadsTo: {
      "screen/storefront-web.new-expense": (): string => "/expenses/new",
    } as const,
  },
  "screen/storefront-web.bare": {
    id: "screen/storefront-web.bare",
    route: "/bare",
    archetype: "custom",
    shell: null,
    href: (): string => "/bare",
    offers: [] as const,
    permissions: [] as const,
    states: [] as const,
    leadsTo: {} as const,
  },
  "screen/storefront-web.shell-only": {
    id: "screen/storefront-web.shell-only",
    route: "/shell-only",
    archetype: "detail",
    shell: "DetailScreenShell",
    href: (): string => "/shell-only",
    offers: [] as const,
    permissions: [] as const,
    states: [] as const,
    leadsTo: {} as const,
  },
  "screen/storefront-web.settings": {
    id: "screen/storefront-web.settings",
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

// The same entries at other indentation and line layouts. The bare entry
// closes at column zero and the templated entry after it closes with two
// spaces, so a reading that stops only at the two-space closing line would
// give the bare screen the ListPage template of the screen after it.
const contractAtColumnZeroClose = `export const screens = {
"screen/storefront-web.bare": {
    id: "screen/storefront-web.bare",
    route: "/bare",
    archetype: "custom",
},
"screen/storefront-web.expense-list": {
    id: "screen/storefront-web.expense-list",
    route: "/expenses",
    archetype: "list",
\ttemplate: "ListPage",
    href: (): string => "/expenses",
  },
} as const;
`;

// The same entries reformatted again: tab indentation, the opening brace on
// the line after the key, spaces around the template colon, a tab closing
// line, and the settings entry written on one line with no closing comma.
const contractReformatted = `export const screens = {
\t"screen/storefront-web.expense-list"
\t\t: {
\t\tid: "screen/storefront-web.expense-list",
\t\troute: "/expenses",
\t\ttemplate :    "ListPage",
\t\thref: (): string => "/expenses",
\t\tleadsTo: {
\t\t\t"screen/storefront-web.settings": (): string => "/settings",
\t\t} as const,
\t},
\t"screen/storefront-web.settings": { id: "screen/storefront-web.settings", route: "/settings", archetype: "custom", template: "PageFrame", href: (): string => "/settings" }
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
const withColumnZeroClose = projectRoot(contractAtColumnZeroClose);
const withReformatted = projectRoot(contractReformatted);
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
const expenseList = "screen/storefront-web.expense-list";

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
          code: `${markOf(expenseList)}{#if ready}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if 1}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if "ready"}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if !false}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if 1 === 1}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if null ?? "ready"}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if false}<p>Hidden</p>{:else}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if 0}<p>Hidden</p>{:else if true}<ListPage title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}{#if null}<ListPage title="Expenses" />{/if}<ListPage title="Expenses" />`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf("screen/storefront-web.settings")}<PageFrame title="Settings" />`,
          filename: pageOf(withContract, "settings"),
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });

  it("accepts a reachable shell render in place of the template", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [
        {
          code: `${markOf(expenseList)}<ListScreenShell title="Expenses" />`,
          filename: expenses,
          languageOptions: svelte,
        },
        {
          code: `${markOf("screen/storefront-web.shell-only")}<DetailScreenShell title="Expense" />`,
          filename: pageOf(withContract, "shell-only"),
          languageOptions: svelte,
        },
        {
          code: `${markOf("screen/storefront-web.bare")}<p>Bare</p>`,
          filename: pageOf(withContract, "bare"),
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${markOf("screen/storefront-web.shell-only")}<p>Expense</p>`,
          filename: pageOf(withContract, "shell-only"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "shell-only", screen: "screen/storefront-web.shell-only", template: "DetailScreenShell" },
            },
          ],
        },
        {
          code: `${markOf(expenseList)}{#if false}<ListScreenShell title="Expenses" />{/if}`,
          filename: expenses,
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "expenses", screen: expenseList, template: "ListPage" },
            },
          ],
        },
      ],
    });
  });

  it("allows a route whose screen names no template, and any route when no contract file exists", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [
        {
          code: `${markOf("screen/storefront-web.bare")}<p>Bare</p>`,
          filename: pageOf(withContract, "bare"),
          languageOptions: svelte,
        },
        {
          code: `<p>Expenses</p>`,
          filename: pageOf(withoutContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<p>Expenses</p>`,
          filename: pageOf(withoutContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf("screen/storefront-web.unknown")}<p>Unknown</p>`,
          filename: pageOf(withoutContract, "unknown"),
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });

  it("reports a missing screen mark and a missing contract entry when a contract file exists", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [],
      invalid: [
        {
          code: `<p>Expenses</p>`,
          filename: expenses,
          languageOptions: svelte,
          errors: [{ messageId: "missingScreenMark", data: { route: "expenses" } }],
        },
        {
          code: `<p>Home</p>`,
          filename: pageOf(withContract, ""),
          languageOptions: svelte,
          errors: [{ messageId: "missingScreenMark", data: { route: "/" } }],
        },
        {
          code: `${markOf("screen/storefront-web.unknown")}<p>Unknown</p>`,
          filename: pageOf(withContract, "unknown"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingScreenEntry",
              data: { route: "unknown", screen: "screen/storefront-web.unknown" },
            },
          ],
        },
      ],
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
          code: `${markOf("screen/storefront-web.settings")}<ListPage title="Settings" />`,
          filename: pageOf(withContract, "settings"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "settings", screen: "screen/storefront-web.settings", template: "PageFrame" },
            },
          ],
        },
        {
          code: `${markOf("screen/storefront-web.settings")}<p>Settings</p>`,
          filename: pageOf(withContract, "settings"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "settings", screen: "screen/storefront-web.settings", template: "PageFrame" },
            },
          ],
        },
      ],
    });
  });

  it("reports a route whose only template render sits in a branch that can never render", () => {
    const page = `<ListPage title="Expenses" />`;
    const unreachable = [
      `{#if false}${page}{/if}`,
      `{#if 0}${page}{/if}`,
      `{#if null}${page}{/if}`,
      `{#if ""}${page}{/if}`,
      `{#if undefined}${page}{/if}`,
      `{#if !true}${page}{/if}`,
      `{#if false && ready}${page}{/if}`,
      `{#if 0 || ""}${page}{/if}`,
      `{#if undefined ?? false}${page}{/if}`,
      `{#if true ? false : true}${page}{/if}`,
      `{#if 1 === 2}${page}{/if}`,
      `{#if void ready}${page}{/if}`,
      `{#if false}<div>${page}</div>{/if}`,
      `{#if true}{#if false}${page}{/if}{/if}`,
      `{#if false}${page}{:else}<p>Shown</p>{/if}`,
      `{#if true}<p>Shown</p>{:else}${page}{/if}`,
      `{#if false}<p>Shown</p>{:else if 0}${page}{/if}`,
    ];
    ruleTester.run("route-template", routeTemplate, {
      valid: [],
      invalid: unreachable.map((markup) => ({
        code: `${markOf(expenseList)}${markup}`,
        filename: expenses,
        languageOptions: svelte,
        errors: [
          {
            messageId: "missingTemplate",
            data: { route: "expenses", screen: expenseList, template: "ListPage" },
          },
        ],
      })),
    });
  });

  it("reads the template from a contract written at other indentation and line layouts", () => {
    ruleTester.run("route-template", routeTemplate, {
      valid: [
        {
          code: `${markOf("screen/storefront-web.bare")}<p>Bare</p>`,
          filename: pageOf(withColumnZeroClose, "bare"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<ListPage title="Expenses" />`,
          filename: pageOf(withColumnZeroClose, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<ListPage title="Expenses" />`,
          filename: pageOf(withReformatted, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf("screen/storefront-web.settings")}<PageFrame title="Settings" />`,
          filename: pageOf(withReformatted, "settings"),
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${markOf(expenseList)}<p>Expenses</p>`,
          filename: pageOf(withColumnZeroClose, "expenses"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "expenses", screen: expenseList, template: "ListPage" },
            },
          ],
        },
        {
          code: `${markOf(expenseList)}<p>Expenses</p>`,
          filename: pageOf(withReformatted, "expenses"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "expenses", screen: expenseList, template: "ListPage" },
            },
          ],
        },
        {
          code: `${markOf("screen/storefront-web.settings")}<ListPage title="Settings" />`,
          filename: pageOf(withReformatted, "settings"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "settings", screen: "screen/storefront-web.settings", template: "PageFrame" },
            },
          ],
        },
      ],
    });
  });
});
