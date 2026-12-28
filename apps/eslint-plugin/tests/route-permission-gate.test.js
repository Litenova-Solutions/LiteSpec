import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { describe, it } from "vitest";
import { RuleTester } from "eslint";
import * as svelteParser from "svelte-eslint-parser";
import tseslint from "typescript-eslint";
import routePermissionGate from "../src/route-permission-gate.js";

const ruleTester = new RuleTester();
const svelte = {
  parser: svelteParser,
  parserOptions: { parser: tseslint.parser, extraFileExtensions: [".svelte"] },
};

// The shape `litespec sync` writes: one screen entry under its quoted id,
// its permissions line inside the entry. The home entry names no
// permission; the expense list entry names two.
const contract = `export const screens = {
  "screen/storefront-web.home": {
    id: "screen/storefront-web.home",
    route: "/",
    template: "HomePage",
    permissions: [] as const,
  },
  "screen/storefront-web.expense-list": {
    id: "screen/storefront-web.expense-list",
    route: "/expenses",
    template: "ListPage",
    permissions: ["permission/list-expenses", "permission/request-expense"] as const,
  },
} as const;
`;

/**
 * A temp project root. It holds the screen contract when text is given.
 * @param {string | null} text the contract text, or null for no contract.
 * @returns {string} the project root.
 */
function projectRoot(text) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "route-permission-gate-"));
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
const home = "screen/storefront-web.home";

describe("route-permission-gate", () => {
  it("refuses an ungated or partially gated route whose screen names permissions", () => {
    ruleTester.run("route-permission-gate", routePermissionGate, {
      valid: [
        {
          code: `${markOf(home)}<HomePage />`,
          filename: pageOf(withContract, ""),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script>const canList = hasPermission("permission/list-expenses"); const canRequest = hasPermission("permission/request-expense");</script>{#if canList && canRequest}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script>const required = ["permission/list-expenses", "permission/request-expense"] as const; const allowed = required.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script>const canList = hasPermission("permission/list-expenses"); const canRequest = hasPermission("permission/request-expense");</script>{#if canList && canRequest}<ListPage />{/if}`,
          filename: path.join(withContract, "src", "lib", "modules", "spending", "screens", "expense-list.svelte"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script>for (const perm of ["permission/list-expenses", "permission/request-expense"]) { hasPermission(perm); }</script><ListPage />`,
          filename: pageOf(withContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<ListPage />`,
          filename: pageOf(withoutContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `<ListPage />`,
          filename: path.join(withContract, "src", "lib", "components", "blocks", "list-page.svelte"),
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${markOf(expenseList)}<ListPage title="Expenses" />`,
          filename: pageOf(withContract, "expenses"),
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
          code: `${markOf(expenseList)}<script>let { data } = $props();</script><ListPage rows={data.rows} />`,
          filename: path.join(withContract, "src", "lib", "screens", "expense-list", "view.svelte"),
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
          code: `${markOf(expenseList)}<ListPage title="Expenses" />`,
          filename: path.join(withContract, "src", "lib", "modules", "spending", "screens", "expense-list.svelte"),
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
          code: `${markOf(expenseList)}<script>const can = true; const permission = "any";</script>{#if can && permission}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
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
          filename: pageOf(withContract, "expenses"),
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
        {
          code: `${markOf(expenseList)}<script>const unused = ["permission/list-expenses", "permission/request-expense"];</script><ListPage />`,
          filename: pageOf(withContract, "expenses"),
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
          code: `${markOf(expenseList)}<script>["permission/list-expenses", "permission/request-expense"].forEach(() => {});</script><ListPage />`,
          filename: pageOf(withContract, "expenses"),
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
          code: `${markOf(expenseList)}<script>["permission/list-expenses", "permission/request-expense"].map((p) => p);</script><ListPage />`,
          filename: pageOf(withContract, "expenses"),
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
          code: `${markOf(expenseList)}<script>for (const perm of ["permission/list-expenses", "permission/request-expense"]) { const ok = true; }</script><ListPage />`,
          filename: pageOf(withContract, "expenses"),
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
          code: `${markOf(expenseList)}<script>const a = "permission/list-expenses" === "permission/list-expenses"; const b = "permission/request-expense" === "permission/request-expense";</script>{#if a && b}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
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
      ],
    });
  });
});

/**
 * Write the generated queries file of the expense list slice under a
 * project root, or leave it absent when the tuple text is null.
 * @param {string} root the project root.
 * @param {string | null} tuple the permissions tuple line, or null.
 */
function writeSliceQueries(root, tuple) {
  if (tuple === null) {
    return;
  }
  const file = path.join(root, "src", "lib", "screens", "expense-list", "queries.generated.ts");
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, `export const expenseListPermissions = ${tuple} as const;\n`);
}

const withExactTuple = projectRoot(contract);
writeSliceQueries(withExactTuple, `["permission/list-expenses", "permission/request-expense"]`);
const withDriftedTuple = projectRoot(contract);
writeSliceQueries(withDriftedTuple, `["permission/list-expenses"]`);
const withReorderedTuple = projectRoot(contract);
writeSliceQueries(withReorderedTuple, `["permission/request-expense", "permission/list-expenses"]`);
const withoutTupleFile = projectRoot(contract);

/**
 * The screen slice view file of the expense list screen under a root.
 * @param {string} root the project root.
 * @returns {string} the view file path.
 */
function sliceViewOf(root) {
  return path.join(root, "src", "lib", "screens", "expense-list", "view.svelte");
}

describe("route-permission-gate generated permissions tuple", () => {
  it("credits a generated tuple that matches the contract permissions exactly", () => {
    ruleTester.run("route-permission-gate", routePermissionGate, {
      valid: [
        {
          code: `${markOf(expenseList)}<script>import { expenseListPermissions } from "./queries.generated.ts";\nconst allowed = expenseListPermissions.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: sliceViewOf(withExactTuple),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script>import { expenseListPermissions } from "./queries.generated.ts";\nconst required = expenseListPermissions;\nconst allowed = required.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: sliceViewOf(withExactTuple),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script>import { expenseListPermissions } from "../../lib/screens/expense-list/queries.generated.ts";\nconst allowed = checkPermissions(expenseListPermissions);</script>{#if allowed}<ListPage />{/if}`,
          filename: pageOf(withExactTuple, "expenses"),
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${markOf(expenseList)}<script>import { expenseListPermissions } from "./queries.generated.ts";\nconst allowed = expenseListPermissions.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: sliceViewOf(withDriftedTuple),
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
          code: `${markOf(expenseList)}<script>import { expenseListPermissions } from "./queries.generated.ts";\nconst allowed = expenseListPermissions.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: sliceViewOf(withReorderedTuple),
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
          code: `${markOf(expenseList)}<script>import { expenseListPermissions } from "./queries.generated.ts";\nconst allowed = expenseListPermissions.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: sliceViewOf(withoutTupleFile),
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
      ],
    });
  });
});

describe("route-permission-gate screen contract permissions", () => {
  it("credits gating on contract.permissions from screens[screenId] and rejects ungated contract bindings", () => {
    ruleTester.run("route-permission-gate", routePermissionGate, {
      valid: [
        {
          code: `${markOf(expenseList)}<script lang="ts">import { screens } from "#lib/app/screen-contracts.generated.ts";\nconst contract = screens["screen/storefront-web.expense-list"];\nconst allowed = contract.permissions.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script lang="ts">import { screens } from "#lib/app/screen-contracts.generated.ts";\nconst contract = screens["screen/storefront-web.expense-list"];\nconst allowed = hasAllPermissions(session, contract.permissions);</script>{#if allowed}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script lang="ts">import { screens as appScreens } from "$lib/app/screen-contracts.generated";\nconst { permissions } = appScreens["screen/storefront-web.expense-list"];\nconst allowed = permissions.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script lang="ts">import { screens } from "#lib/app/screen-contracts.generated.ts";\nconst contract = screens["screen/storefront-web.expense-list"];\nfor (const perm of contract.permissions) { hasPermission(perm); }</script><ListPage />`,
          filename: pageOf(withContract, "expenses"),
          languageOptions: svelte,
        },
        {
          code: `${markOf(expenseList)}<script lang="ts">import { screens } from "#lib/app/screen-contracts.generated.ts";</script>{#if screens["screen/storefront-web.expense-list"].permissions.every((perm) => hasPermission(perm))}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
          languageOptions: svelte,
        },
      ],
      invalid: [
        {
          code: `${markOf(expenseList)}<script lang="ts">import { screens } from "#lib/app/screen-contracts.generated.ts";\nconst contract = screens["screen/storefront-web.expense-list"];</script><ListPage title={contract.route} />`,
          filename: pageOf(withContract, "expenses"),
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
          code: `${markOf(expenseList)}<script lang="ts">import { screens } from "#lib/app/screen-contracts.generated.ts";\nconst contract = screens["screen/storefront-web.expense-list"];\ncontract.permissions.forEach(() => {});</script><ListPage />`,
          filename: pageOf(withContract, "expenses"),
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
          code: `${markOf(expenseList)}<script lang="ts">import { screens } from "#lib/app/screen-contracts.generated.ts";\nconst contract = screens["screen/storefront-web.home"];\nconst allowed = contract.permissions.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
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
          code: `${markOf(expenseList)}<script lang="ts">import { screens } from "#lib/app/i18n/en/screens/index.ts";\nconst contract = screens["screen/storefront-web.expense-list"];\nconst allowed = contract.permissions.every((perm) => hasPermission(perm));</script>{#if allowed}<ListPage />{/if}`,
          filename: pageOf(withContract, "expenses"),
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
      ],
    });
  });
});
