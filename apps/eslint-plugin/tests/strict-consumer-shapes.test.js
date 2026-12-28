import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import routeTemplate from "../src/route-template.js";
import routePermissionGate from "../src/route-permission-gate.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};

// The split shape litespec sync writes: the barrel assembles the screens map
// from per-screen contract variables, and each screen-contracts file carries
// one contract object opening with its id line. The barrel also names an
// unknown screen with no split file behind it.
const barrel = `// Written by litespec sync from the records. Edit the records, then run litespec sync.
import { storefrontAppBareContract } from "./screen-contracts/storefront-web-bare.generated";
import { storefrontAppExpenseListContract } from "./screen-contracts/storefront-web-expense-list.generated";

export const screens = {
  "screen/storefront-web.bare": storefrontAppBareContract,
  "screen/storefront-web.expense-list": storefrontAppExpenseListContract,
  "screen/storefront-web.unknown": storefrontAppUnknownContract,
} as const;
`;

const bareSplit = `export const storefrontAppBareContract = {
  id: "screen/storefront-web.bare",
  route: "/bare",
  archetype: "custom",
  shell: null,
  permissions: [] as const,
} as const;
`;

const expenseListSplit = `export const storefrontAppExpenseListContract = {
  id: "screen/storefront-web.expense-list",
  route: "/expenses",
  archetype: "list",
  template: "ListPage",
  permissions: ["permission/list-expenses", "permission/request-expense"] as const,
} as const;
`;

/**
 * A temp project root holding a barrel contract and split contract files.
 * @param {string} barrelText the barrel contract text.
 * @param {object} splits split file names mapped to their texts.
 * @returns {string} the project root.
 */
function projectRoot(barrelText, splits) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "strict-consumer-shapes-"));
  const appDir = path.join(root, "src", "lib", "app");
  const splitDir = path.join(appDir, "screen-contracts");
  fs.mkdirSync(splitDir, { recursive: true });
  fs.writeFileSync(path.join(appDir, "screen-contracts.generated.ts"), barrelText);
  for (const [name, text] of Object.entries(splits)) {
    fs.writeFileSync(path.join(splitDir, name), text);
  }
  return root;
}

const withSplit = projectRoot(barrel, {
  "storefront-web-bare.generated.ts": bareSplit,
  "storefront-web-expense-list.generated.ts": expenseListSplit,
});

/**
 * A route page file under a project root.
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

const expenseList = "screen/storefront-web.expense-list";
const bare = "screen/storefront-web.bare";
const unknown = "screen/storefront-web.unknown";

describe("@litespec/route-template split screen contracts", () => {
  it("loads the template from the split file matching the screen id", () => {
    ruleTester.run("@litespec/route-template", routeTemplate, {
      valid: [
        {
          code: `${markOf(expenseList)}<ListPage title="Expenses" />`,
          filename: pageOf(withSplit, "expenses"),
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${markOf(expenseList)}<p>Expenses</p>`,
          filename: pageOf(withSplit, "expenses"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingTemplate",
              data: { route: "expenses", screen: expenseList, template: "ListPage" },
            },
          ],
        },
        {
          code: `${markOf(expenseList)}<PageFrame title="Expenses" />`,
          filename: pageOf(withSplit, "expenses"),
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

  it("does not give the bare screen the template of the split entry after it", () => {
    ruleTester.run("@litespec/route-template", routeTemplate, {
      valid: [
        {
          code: `${markOf(bare)}<p>Bare</p>`,
          filename: pageOf(withSplit, "bare"),
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });

  it("reports a missing screen entry when no split file carries the marked id", () => {
    ruleTester.run("@litespec/route-template", routeTemplate, {
      valid: [],
      invalid: [
        {
          code: `${markOf(unknown)}<p>Unknown</p>`,
          filename: pageOf(withSplit, "unknown"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingScreenEntry",
              data: { route: "unknown", screen: unknown },
            },
          ],
        },
      ],
    });
  });
});

describe("@litespec/route-permission-gate split screen contracts", () => {
  it("loads the permissions from the split file matching the screen id", () => {
    ruleTester.run("@litespec/route-permission-gate", routePermissionGate, {
      valid: [
        {
          code: `${markOf(expenseList)}<script>const canList = hasPermission("permission/list-expenses"); const canRequest = hasPermission("permission/request-expense");</script>{#if canList && canRequest}<ListPage />{/if}`,
          filename: pageOf(withSplit, "expenses"),
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${markOf(expenseList)}<ListPage title="Expenses" />`,
          filename: pageOf(withSplit, "expenses"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingPermissionGate",
              data: {
                screen: expenseList,
                permissions: "permission/list-expenses, permission/request-expense",
              },
            },
          ],
        },
        {
          code: `${markOf(expenseList)}<script>const allowed = hasPermission("permission/list-expenses");</script>{#if allowed}<ListPage />{/if}`,
          filename: pageOf(withSplit, "expenses"),
          languageOptions: svelte,
          errors: [
            {
              messageId: "missingPermissionGate",
              data: {
                screen: expenseList,
                permissions: "permission/request-expense",
              },
            },
          ],
        },
      ],
    });
  });

  it("requires no gate for a screen with no split id entry or no permissions", () => {
    ruleTester.run("@litespec/route-permission-gate", routePermissionGate, {
      valid: [
        {
          code: `${markOf(unknown)}<ListPage />`,
          filename: pageOf(withSplit, "unknown"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(bare)}<p>Bare</p>`,
          filename: pageOf(withSplit, "bare"),
          languageOptions: svelte,
        },
      ],
      invalid: [],
    });
  });
});
