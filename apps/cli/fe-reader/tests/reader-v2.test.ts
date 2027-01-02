// Version 2 reader tests: Vitest test reading, invalidateQueries and
// refusal-switch extraction, prefetch catch guards, tsconfig flag parsing,
// the +page.server.ts route entry, the src/lib/screens module scan, and the
// cached semantic program fallback. Each case writes a small project to a
// temporary folder, runs the readers, and compares facts exactly.
// Run from apps/cli/fe-reader with:
//   node_modules/.bin/esbuild tests/reader-v2.test.ts --bundle --platform=node
//     --format=cjs --outfile=/tmp/reader-v2.test.cjs && node /tmp/reader-v2.test.cjs
// The bundle is CommonJS because the TypeScript compiler is CommonJS and
// reads require, which an ES module lacks.

import { mkdirSync, writeFileSync } from "node:fs";
import * as fs from "node:fs";
import { collectOperations } from "../src/calls";
import { readFrontendV2Facts } from "../src/index";
import { clearSemanticPrograms, semanticCallBinding } from "../src/program";
import { readModules, readPrefetchCatches, readSvelteRoutes } from "../src/svelte";
import { readTests, readVitestTests } from "../src/tests";
import { readTsConfigFlags } from "../src/tsconfig";
import { joinPath, parentDir } from "../src/files";
import { ReaderContext } from "../src/protocol";

// mkdtempSync and rmSync are test-only helpers the reader's ambient Node
// declarations do not list.
const { mkdtempSync, rmSync } = fs as unknown as {
  mkdtempSync: (prefix: string) => string;
  rmSync: (path: string, options: { recursive: boolean; force: boolean }) => void;
};

let passed = 0;
const failures: string[] = [];

function check(name: string, actual: unknown, expected: unknown): void {
  const actualText = JSON.stringify(actual);
  const expectedText = JSON.stringify(expected);
  if (actualText === expectedText) {
    passed++;
  } else {
    failures.push(`${name}: expected ${expectedText}, got ${actualText}`);
  }
}

function source(lines: string[]): string {
  return lines.join("\n");
}

// An absolute root: import resolution absolutizes every target path, and
// the walk compares targets against the route and shared roots.
const cwd = (globalThis as unknown as { process: { cwd: () => string } }).process.cwd();
const tmpRoot = mkdtempSync(joinPath(cwd, "fe-reader-v2-test-"));

function writeProject(name: string, files: Record<string, string>): string {
  const appAbs = joinPath(tmpRoot, name);
  for (const [rel, content] of Object.entries(files)) {
    const absPath = joinPath(appAbs, ...rel.split("/"));
    mkdirSync(parentDir(absPath), { recursive: true });
    writeFileSync(absPath, content, "utf8");
  }
  return appAbs;
}

function makeContext(root: string, diagnostics: string[]): ReaderContext {
  return {
    root,
    cacheDir: null,
    factsCache: new Map<string, unknown>(),
    importCache: new Map<string, string | null>(),
    diagnose: (absPath: string): void => {
      diagnostics.push(absPath);
    },
  };
}

const TSCONFIG = source([
  "{",
  '  "compilerOptions": {',
  '    "strict": true,',
  '    "noUncheckedIndexedAccess": true,',
  '    "noImplicitOverride": true,',
  '    "target": "ES2022",',
  '    "module": "ESNext",',
  '    "moduleResolution": "Bundler",',
  '    "skipLibCheck": true',
  "  },",
  '  "include": ["src"]',
  "}",
]);

const GENERATED_CLIENT = source([
  "export async function listExpenses(): Promise<unknown> {",
  "  return [];",
  "}",
  "",
  "export async function submitExpense(): Promise<unknown> {",
  "  return {};",
  "}",
]);

const EXPENSES_PAGE = source([
  'import { listExpenses } from "../../api-client/sdk.gen";',
  'import { presentRefusal } from "../../lib/app/refusal";',
  "",
  "export async function load(): Promise<unknown> {",
  "  const loadAll = listExpenses;",
  "  return loadAll();",
  "}",
  "",
  "export function describeExpenseRefusal(result: { code: string }): string {",
  "  switch (result.code) {",
  '    case "expense.not-found":',
  "      return presentRefusal(result);",
  '    case "expense.archived":',
  '      return "archived";',
  "  }",
  "}",
]);

const PLAIN_PAGE = source([
  'import { listExpensesQueryKey } from "../../lib/modules/spending/list-expenses/queries";',
  "",
  "export async function load(input: { queryClient: Client }): Promise<void> {",
  "  const { queryClient } = input;",
  "  await queryClient.prefetchQuery({ queryKey: listExpensesQueryKey(), queryFn: listExpensesQueryKey });",
  '  await queryClient.query({ queryKey: ["expenses"], queryFn: listExpensesQueryKey }).catch(() => undefined);',
  "  try {",
  '    await queryClient.ensureQueryData({ queryKey: "expenses", queryFn: listExpensesQueryKey });',
  "  } catch {",
  "    return;",
  "  }",
  "}",
  "",
  "interface Client {",
  "  prefetchQuery(options: unknown): Promise<void>;",
  "  query(options: unknown): Promise<unknown>;",
  "  ensureQueryData(options: unknown): Promise<unknown>;",
  "}",
]);

try {
  const appAbs = writeProject("main", {
    "tsconfig.json": TSCONFIG,
    "src/api-client/sdk.gen.ts": GENERATED_CLIENT,
    "src/lib/modules/spending/submit-expense/litespec.ts":
      'export const litespec = { implements: "use-case/spending.submit-expense" };\n',
    "src/lib/modules/spending/submit-expense/commands.ts": source([
      'import { listExpensesQueryKey } from "../list-expenses/queries";',
      "",
      "export async function submitExpenseCommand(client: Client): Promise<void> {",
      "  await client.submitExpense({});",
      "  await client.invalidateQueries({ queryKey: listExpensesQueryKey(), exact: false });",
      "}",
      "",
      "interface Client {",
      "  submitExpense(input: unknown): Promise<unknown>;",
      "  invalidateQueries(options: unknown): Promise<void>;",
      "}",
    ]),
    "src/lib/modules/spending/list-expenses/queries.ts": source([
      "export function listExpensesQueryKey(): string[] {",
      '  return ["expenses"];',
      "}",
      "",
      "export const invalidateExpenseLists = (client: Client): Promise<void> =>",
      '  client.invalidateQueries({ queryKey: ["expenses", "archived-expenses"] });',
      "",
      "interface Client {",
      "  invalidateQueries(options: unknown): Promise<void>;",
      "}",
    ]),
    "src/lib/screens/expense-list/litespec.ts":
      'export const litespec = { implements: "screen/web.expense-list" };\n',
    "src/lib/screens/expense-list/commands.ts": source([
      "export function refreshExpenseList(client: Client): Promise<void> {",
      '  return client.invalidateQueries({ queryKey: ["expenses", "list"] });',
      "}",
      "",
      "interface Client {",
      "  invalidateQueries(options: unknown): Promise<void>;",
      "}",
    ]),
    "src/lib/screens/expense-list/queries.ts": source([
      'void client.invalidateQueries({ queryKey: "expenses" });',
      "",
      "export function listState(state: string): string {",
      "  switch (state) {",
      '    case "loading":',
      '      return "Loading";',
      "    default:",
      "      return state;",
      "  }",
      "}",
    ]),
    "src/routes/expenses/+page.svelte": source([
      '<script module lang="ts">',
      '  export const litespec = { implements: "screen/web.expense-list" };',
      "</script>",
      "",
      "<h1>Expenses</h1>",
    ]),
    "src/routes/expenses/+page.ts": EXPENSES_PAGE,
    "src/routes/expenses/+page.server.ts": source([
      'import { submitExpense } from "../../api-client/sdk.gen";',
      "",
      "export async function load(): Promise<unknown> {",
      "  return submitExpense({});",
      "}",
    ]),
    "src/routes/plain/+page.svelte": "<h1>Plain</h1>\n",
    "src/routes/plain/+page.ts": PLAIN_PAGE,
    "src/lib/money.test.ts": source([
      'import { describe, expect, it } from "vitest";',
      "",
      'describe("money", () => {',
      '  it("formats whole coins", proves("use-case/spending.list-expenses"), () => {',
      "    expect(100).toBe(100);",
      '    expect("EUR").toBe("EUR");',
      "  });",
      "});",
    ]),
    "tests/unit/money.test.ts": source([
      'import { expect, test } from "vitest";',
      "",
      'test("adds coins", async () => {',
      "  expect(1 + 2).toBe(3);",
      "});",
    ]),
    "tests/expenses.spec.ts": source([
      'import { test, expect } from "@playwright/test";',
      "",
      'test("lists expenses", async ({ page }) => {',
      '  await page.goto("/expenses");',
      '  await expect(page.getByText("Expense submitted")).toBeVisible();',
      "});",
    ]),
  });

  const diagnostics: string[] = [];
  const context = makeContext(appAbs, diagnostics);
  const modulesAbs = joinPath(appAbs, "src/lib/modules");
  const screensAbs = joinPath(appAbs, "src/lib/screens");
  const routesAbs = joinPath(appAbs, "src/routes");
  const testsAbs = joinPath(appAbs, "tests");

  check("tsconfig flags", readTsConfigFlags(appAbs, context), {
    file: "tsconfig.json",
    strict: true,
    noUncheckedIndexedAccess: true,
    noImplicitOverride: true,
    noFallthroughCasesInSwitch: false,
    verbatimModuleSyntax: false,
  });

  check("vitest tests", readVitestTests([testsAbs], context), [
    {
      file: "src/lib/money.test.ts",
      line: 4,
      title: "formats whole coins",
      proves: ["use-case/spending.list-expenses"],
      expectations: 2,
    },
    {
      file: "tests/unit/money.test.ts",
      line: 3,
      title: "adds coins",
      proves: [],
      expectations: 1,
    },
  ]);

  check("playwright tests skip vitest files", readTests([testsAbs], context), [
    {
      file: "tests/expenses.spec.ts",
      line: 3,
      title: "lists expenses",
      proves: [],
      flow: null,
      gotos: ["/expenses"],
      codes: [],
      texts: ["Expense submitted"],
    },
  ]);

  const scan = readModules(modulesAbs, context);
  check("modules include screens slices", scan.modules, [
    {
      folder: "src/lib/modules/spending/list-expenses",
      file: "src/lib/modules/spending/list-expenses/litespec.ts",
      line: 1,
      marks: [],
    },
    {
      folder: "src/lib/modules/spending/submit-expense",
      file: "src/lib/modules/spending/submit-expense/litespec.ts",
      line: 1,
      marks: ["use-case/spending.submit-expense"],
    },
    {
      folder: "src/lib/screens/expense-list",
      file: "src/lib/screens/expense-list/litespec.ts",
      line: 1,
      marks: ["screen/web.expense-list"],
    },
  ]);
  check("screens folder scanned", scan.folders.has(joinPath(screensAbs, "expense-list")), true);

  const v2 = readFrontendV2Facts({ routesAbs, modulesAbs, testRootsAbs: [testsAbs] }, context);
  check("invalidations", v2.invalidations, [
    {
      file: "src/lib/modules/spending/list-expenses/queries.ts",
      line: 6,
      command: "invalidateExpenseLists",
      invalidates: ["expenses", "archived-expenses"],
    },
    {
      file: "src/lib/modules/spending/submit-expense/commands.ts",
      line: 5,
      command: "submitExpenseCommand",
      invalidates: ["listExpensesQueryKey"],
    },
    {
      file: "src/lib/screens/expense-list/commands.ts",
      line: 2,
      command: "refreshExpenseList",
      invalidates: ["expenses", "list"],
    },
    {
      file: "src/lib/screens/expense-list/queries.ts",
      line: 1,
      command: "expense-list",
      invalidates: ["expenses"],
    },
  ]);
  check("refusal switches", v2.refusalSwitches, [
    {
      file: "src/routes/expenses/+page.ts",
      line: 10,
      useCase: "describeExpenseRefusal",
      handledCodes: ["expense.not-found", "expense.archived"],
      usesSharedPresenter: true,
      marks: [],
      facet: null,
    },
  ]);
  check("prefetch catches", v2.prefetchCatches, [
    { file: "src/routes/plain/+page.ts", line: 5, query: "listExpensesQueryKey", hasCatch: false },
    { file: "src/routes/plain/+page.ts", line: 6, query: "expenses", hasCatch: true },
    { file: "src/routes/plain/+page.ts", line: 8, query: "expenses", hasCatch: true },
  ]);
  check("prefetch reader agrees", readPrefetchCatches(routesAbs, context), v2.prefetchCatches);

  const operations = collectOperations(joinPath(appAbs, "src/api-client"), context);
  const routes = readSvelteRoutes(
    routesAbs,
    modulesAbs,
    joinPath(appAbs, "src/lib/app"),
    { operations, aliases: {} },
    context,
  );
  check(
    "semantic binding for local alias",
    semanticCallBinding(joinPath(appAbs, "src/routes/expenses/+page.ts"), 6, "loadAll", [], appAbs)?.declarationName ?? null,
    "listExpenses",
  );
  const expenses = routes.find(route => route.address === "/expenses");
  check("server entry and semantic calls", expenses?.calls ?? null, [
    { operation: "submitExpense", file: "src/routes/expenses/+page.server.ts", line: 4, fromLayout: false },
    { operation: "listExpenses", file: "src/routes/expenses/+page.ts", line: 6, fromLayout: false },
  ]);
  const plain = routes.find(route => route.address === "/plain");
  check("plain route calls", plain?.calls ?? null, []);

  // Without a tsconfig.json the semantic program stays off and the local
  // alias inside load() resolves to nothing, as the syntax-only reader does.
  clearSemanticPrograms();
  const bareAbs = writeProject("bare", {
    "src/api-client/sdk.gen.ts": GENERATED_CLIENT,
    "src/routes/expenses/+page.svelte": "<h1>Expenses</h1>\n",
    "src/routes/expenses/+page.ts": EXPENSES_PAGE,
    "src/routes/expenses/+page.server.ts": source([
      'import { submitExpense } from "../../api-client/sdk.gen";',
      "",
      "export async function load(): Promise<unknown> {",
      "  return submitExpense({});",
      "}",
    ]),
  });
  const bareDiagnostics: string[] = [];
  const bareContext = makeContext(bareAbs, bareDiagnostics);
  check("no tsconfig no flags", readTsConfigFlags(bareAbs, bareContext), null);
  const bareRoutes = readSvelteRoutes(
    joinPath(bareAbs, "src/routes"),
    joinPath(bareAbs, "src/lib/modules"),
    joinPath(bareAbs, "src/lib/app"),
    { operations: collectOperations(joinPath(bareAbs, "src/api-client"), bareContext), aliases: {} },
    bareContext,
  );
  const bareExpenses = bareRoutes.find(route => route.address === "/expenses");
  check("semantic fallback off without tsconfig", bareExpenses?.calls ?? null, [
    { operation: "submitExpense", file: "src/routes/expenses/+page.server.ts", line: 4, fromLayout: false },
  ]);

  check("diagnostics", diagnostics, []);
  check("bare diagnostics", bareDiagnostics, []);
} finally {
  rmSync(tmpRoot, { recursive: true, force: true });
}

if (failures.length > 0) {
  throw new Error(`reader-v2.test.ts failed:\n${failures.join("\n")}`);
}
console.log(`reader-v2.test.ts: ${passed} checks passed`);
