// Binding-resolution tests for the call collector and the parser facts it
// reads. Each case writes a small project to a temporary folder, collects
// the route calls, and compares the operations, files and lines exactly.
// Run from apps/cli/fe-reader with:
//   node_modules/.bin/esbuild src/calls.test.ts --bundle --platform=node
//     --format=cjs --outfile=/tmp/calls.test.cjs && node /tmp/calls.test.cjs
// The bundle is CommonJS because the TypeScript compiler is CommonJS and
// reads require, which an ES module lacks.

import { mkdirSync, writeFileSync } from "node:fs";
import * as fs from "node:fs";
import { collectOperations, collectRouteCalls, readRefusalSwitches } from "./calls";
import { joinPath, parentDir } from "./files";
import { collectCalls, collectFrontendFacetMarks, collectImportBindings, collectLocalExports, collectMarks, collectReexports, isFrontendFacetMark, parseTypeScript, splitFacetMark } from "./parse";
import { CallFacts, ReaderContext } from "./protocol";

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

function call(operation: string, file: string, line: number): CallFacts {
  return { operation, file, line, fromLayout: false };
}

const ROUTE = "src/routes/expenses/+page.ts";

const GENERATED_CLIENT = source([
  "export async function listExpenses(): Promise<unknown> {",
  "  return [];",
  "}",
  "",
  "export async function submitExpense(): Promise<unknown> {",
  "  return {};",
  "}",
  "",
  "export function listExpensesOptions(): unknown {",
  "  return {};",
  "}",
]);

const GENERATOR_RUNTIME = source([
  "export function createClient(): unknown {",
  "  return {};",
  "}",
]);

// An absolute root: import resolution absolutizes every target path, and
// the walk compares targets against the route and shared roots.
const cwd = (globalThis as unknown as { process: { cwd: () => string } }).process.cwd();
const tmpRoot = mkdtempSync(joinPath(cwd, "fe-reader-calls-test-"));

// Writes one project below the temporary root, collects the calls of its
// single route entry, and checks that no file failed to parse.
function runCase(name: string, extraFiles: Record<string, string>, entryRel: string, expected: CallFacts[]): void {
  const appAbs = joinPath(tmpRoot, name);
  const files: Record<string, string> = {
    "src/api-client/sdk.gen.ts": GENERATED_CLIENT,
    "src/api-client/client/client.gen.ts": GENERATOR_RUNTIME,
    ...extraFiles,
  };
  for (const [rel, content] of Object.entries(files)) {
    const absPath = joinPath(appAbs, ...rel.split("/"));
    mkdirSync(parentDir(absPath), { recursive: true });
    writeFileSync(absPath, content, "utf8");
  }
  const diagnostics: string[] = [];
  const context: ReaderContext = {
    root: appAbs,
    cacheDir: null,
    diagnose: (absPath: string): void => {
      diagnostics.push(absPath);
    },
  };
  const entryAbs = joinPath(appAbs, ...entryRel.split("/"));
  const calls = collectRouteCalls(
    [{ absPath: entryAbs, dirAbs: parentDir(entryAbs) }],
    {
      routeDirAbs: parentDir(entryAbs),
      modulesAbs: joinPath(appAbs, "src/lib/modules"),
      frameAbs: joinPath(appAbs, "src/lib/app"),
      operations: collectOperations(joinPath(appAbs, "src/api-client"), context),
      aliases: { "@gen": joinPath(appAbs, "src/api-client") },
    },
    context,
  );
  check(`${name} diagnostics`, diagnostics, []);
  check(name, calls, expected);
}

try {
  runCase("direct", {
    [ROUTE]: source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("aliased-import", {
    [ROUTE]: source([
      "import { listExpenses as fetchAll } from \"../../api-client/sdk.gen\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return fetchAll();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("namespace", {
    [ROUTE]: source([
      "import * as api from \"../../api-client/sdk.gen\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return api.listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("alias-specifier", {
    [ROUTE]: source([
      "import { listExpenses } from \"@gen/sdk.gen\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("barrel-export-from", {
    "src/lib/app/barrel.ts": source([
      "export { listExpenses } from \"../../api-client/sdk.gen\";",
    ]),
    [ROUTE]: source([
      "import { listExpenses } from \"../../lib/app/barrel\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("barrel-export-list", {
    "src/lib/app/barrel.ts": source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "export { listExpenses };",
    ]),
    [ROUTE]: source([
      "import { listExpenses } from \"../../lib/app/barrel\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("mixed-barrel-reexport", {
    "src/lib/app/barrel.ts": source([
      "export { listExpenses } from \"../../api-client/sdk.gen\";",
      "export * from \"../../api-client/sdk.gen\";",
      "export type Extra = string;",
      "export const helper = 1;",
      "",
      "export function unusedHelper(): unknown {",
      "  return helper;",
      "}",
    ]),
    [ROUTE]: source([
      "import { listExpenses } from \"../../lib/app/barrel\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("mixed-barrel-local-forwarding", {
    "src/lib/app/barrel.ts": source([
      "import { submitExpense } from \"../../api-client/sdk.gen\";",
      "export { listExpenses } from \"../../api-client/sdk.gen\";",
      "export type Extra = string;",
      "export const loadAll = submitExpense;",
      "export const helper = 1;",
    ]),
    [ROUTE]: source([
      "import { listExpenses, loadAll } from \"../../lib/app/barrel\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  await listExpenses();",
      "  return loadAll();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4), call("submitExpense", ROUTE, 5)]);

  runCase("negative-mixed-barrel-local-name", {
    "src/lib/app/barrel.ts": source([
      "export { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "export function submitExpense(): unknown {",
      "  return null;",
      "}",
    ]),
    [ROUTE]: source([
      "import { submitExpense } from \"../../lib/app/barrel\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return submitExpense();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("callback-reference", {
    [ROUTE]: source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "import { submitExpense } from \"../../api-client/sdk.gen\";",
      "",
      "declare function createQuery(options: unknown): unknown;",
      "declare function createMutation(options: unknown): unknown;",
      "",
      "export function load(): unknown {",
      "  return createQuery({ queryFn: listExpenses });",
      "}",
      "export function save(): unknown {",
      "  return createMutation({ mutationFn: submitExpense });",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 8), call("submitExpense", ROUTE, 11)]);

  runCase("namespace-reference", {
    [ROUTE]: source([
      "import * as api from \"../../api-client/sdk.gen\";",
      "",
      "declare function createQuery(options: unknown): unknown;",
      "",
      "export function load(): unknown {",
      "  return createQuery({ queryFn: api.listExpenses });",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 6)]);

  runCase("helper-call", {
    [ROUTE]: source([
      "import { listExpensesOptions } from \"../../api-client/sdk.gen\";",
      "",
      "export function load(): unknown {",
      "  return listExpensesOptions();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("async-suffix", {
    [ROUTE]: source([
      "import { listExpensesAsync } from \"../../api-client/sdk.gen\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpensesAsync();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("local-alias", {
    [ROUTE]: source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "const loadAll = listExpenses;",
      "",
      "export async function load(): Promise<unknown> {",
      "  return loadAll();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 6)]);

  runCase("wrapper", {
    "src/lib/app/client.ts": source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "export async function loadExpenses(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
    [ROUTE]: source([
      "import { loadExpenses } from \"../../lib/app/client\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return loadExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", "src/lib/app/client.ts", 4)]);

  runCase("export-const-forwarding", {
    "src/lib/app/client.ts": source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "export const loadAll = listExpenses;",
    ]),
    [ROUTE]: source([
      "import { loadAll } from \"../../lib/app/client\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return loadAll();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("export-const-namespace-forwarding", {
    "src/lib/app/client.ts": source([
      "import * as api from \"../../api-client/sdk.gen\";",
      "",
      "export const loadAll = api.listExpenses;",
    ]),
    [ROUTE]: source([
      "import { loadAll } from \"../../lib/app/client\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return loadAll();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("export-const-forwarding-reference", {
    "src/lib/app/client.ts": source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "export const loadAll = listExpenses;",
    ]),
    [ROUTE]: source([
      "import { loadAll } from \"../../lib/app/client\";",
      "",
      "declare function createQuery(options: unknown): unknown;",
      "",
      "export function load(): unknown {",
      "  return createQuery({ queryFn: loadAll });",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 6)]);

  runCase("export-const-namespace-object-forwarding", {
    "src/lib/app/client.ts": source([
      "import * as api from \"../../api-client/sdk.gen\";",
      "",
      "export const ops = api;",
    ]),
    [ROUTE]: source([
      "import { ops } from \"../../lib/app/client\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return ops.listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("barrel-namespace-reexport", {
    "src/lib/app/barrel.ts": source([
      "export * as api from \"../../api-client/sdk.gen\";",
    ]),
    [ROUTE]: source([
      "import { api } from \"../../lib/app/barrel\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return api.listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("barrel-namespace-reexport-namespace-import", {
    "src/lib/app/barrel.ts": source([
      "export * as api from \"../../api-client/sdk.gen\";",
    ]),
    [ROUTE]: source([
      "import * as barrel from \"../../lib/app/barrel\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return barrel.api.listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("barrel-namespace-reexport-reference", {
    "src/lib/app/barrel.ts": source([
      "export * as api from \"../../api-client/sdk.gen\";",
    ]),
    [ROUTE]: source([
      "import { api } from \"../../lib/app/barrel\";",
      "",
      "declare function createQuery(options: unknown): unknown;",
      "",
      "export function load(): unknown {",
      "  return createQuery({ queryFn: api.listExpenses });",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 6)]);

  runCase("svelte-callback", {
    "src/routes/expenses/+page.svelte": source([
      "<script lang=\"ts\">",
      "  import { listExpenses } from \"../../api-client/sdk.gen\";",
      "  declare function createQuery(options: unknown): unknown;",
      "  const query = createQuery({ queryFn: listExpenses });",
      "</script>",
      "",
      "<h1>Expenses</h1>",
    ]),
  }, "src/routes/expenses/+page.svelte", [call("listExpenses", "src/routes/expenses/+page.svelte", 4)]);

  runCase("bare-package-operation", {
    [ROUTE]: source([
      "import { listExpenses } from \"@scope/api\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("workspace-package", {
    "packages/api/package.json": source([
      "{",
      "  \"name\": \"@scope/api\",",
      "  \"version\": \"0.0.0\",",
      "  \"exports\": { \".\": \"./src/index.ts\" }",
      "}",
    ]),
    "packages/api/src/index.ts": source([
      "export { listExpenses } from \"../../../src/api-client/sdk.gen\";",
    ]),
    [ROUTE]: source([
      "import { listExpenses } from \"@scope/api\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, [call("listExpenses", ROUTE, 4)]);

  runCase("negative-prototype-name", {
    [ROUTE]: source([
      "declare function valueOf(): unknown;",
      "",
      "export function load(): unknown {",
      "  return valueOf();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("prototype-operation", {
    "src/api-client/sdk.gen.ts": `${GENERATED_CLIENT}\n\nexport function valueOf(): unknown {\n  return null;\n}`,
    [ROUTE]: source([
      "import { valueOf } from \"../../api-client/sdk.gen\";",
      "",
      "export function load(): unknown {",
      "  return valueOf();",
      "}",
    ]),
  }, ROUTE, [call("valueOf", ROUTE, 4)]);

  runCase("negative-stale-relative-path", {
    "src/lib/modules/spending/list-expenses/client.ts": source([
      "import { listExpenses } from \"../../../api-client/sdk.gen\";",
      "",
      "export async function loadExpenses(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
    [ROUTE]: source([
      "import { loadExpenses } from \"../../lib/modules/spending/list-expenses/client\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return loadExpenses();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-local-function", {
    [ROUTE]: source([
      "function listExpenses(): Promise<unknown> {",
      "  return Promise.resolve([]);",
      "}",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-non-generated-import", {
    "src/lib/app/helper.ts": source([
      "export async function listExpenses(): Promise<unknown> {",
      "  return [];",
      "}",
    ]),
    [ROUTE]: source([
      "import { listExpenses } from \"../../lib/app/helper\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-property-access", {
    [ROUTE]: source([
      "const actions = {",
      "  listExpenses: async (): Promise<unknown> => [],",
      "};",
      "",
      "export async function load(): Promise<unknown> {",
      "  return actions.listExpenses();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-shadowed-parameter", {
    [ROUTE]: source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "export async function load(listExpenses: () => Promise<unknown>): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-generator-runtime", {
    [ROUTE]: source([
      "import { createClient } from \"../../api-client/client/client.gen\";",
      "",
      "export function load(): unknown {",
      "  return createClient();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-unresolved-bare-specifier", {
    [ROUTE]: source([
      "import { listExpenses } from \"api-client/sdk.gen\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return listExpenses();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-barrel-namespace-unknown-operation", {
    "src/lib/app/barrel.ts": source([
      "export * as api from \"../../api-client/sdk.gen\";",
    ]),
    [ROUTE]: source([
      "import { api } from \"../../lib/app/barrel\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return api.unknownOperation();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-barrel-namespace-extra-property", {
    "src/lib/app/barrel.ts": source([
      "export * as api from \"../../api-client/sdk.gen\";",
    ]),
    [ROUTE]: source([
      "import { api } from \"../../lib/app/barrel\";",
      "",
      "declare function createQuery(options: unknown): unknown;",
      "",
      "export function load(): unknown {",
      "  return createQuery({ queryFn: api.listExpenses.extra });",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-non-exported-forwarding", {
    "src/lib/app/client.ts": source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "const loadAll = listExpenses;",
      "",
      "export function other(): unknown {",
      "  return loadAll;",
      "}",
    ]),
    [ROUTE]: source([
      "import { loadAll } from \"../../lib/app/client\";",
      "",
      "export async function load(): Promise<unknown> {",
      "  return loadAll();",
      "}",
    ]),
  }, ROUTE, []);

  runCase("negative-unused-alias", {
    [ROUTE]: source([
      "import { listExpenses } from \"../../api-client/sdk.gen\";",
      "",
      "const loadAll = listExpenses;",
      "",
      "export const value = loadAll;",
    ]),
  }, ROUTE, []);

  const parsed = parseTypeScript("case.ts", source([
    "import { listExpenses as fetchAll, submitExpense } from \"../../api-client/sdk.gen\";",
    "import * as api from \"../../api-client/sdk.gen\";",
    "import client from \"../../api-client/client/client.gen\";",
    "",
    "declare function createQuery(options: unknown): unknown;",
    "",
    "export async function load(): Promise<unknown> {",
    "  const a = await fetchAll();",
    "  const b = await api.listExpenses();",
    "  return createQuery({ queryFn: fetchAll });",
    "}",
  ]));
  check("parse bindings", parsed === null ? null : collectImportBindings(parsed), {
    fetchAll: { specifier: "../../api-client/sdk.gen", exportedName: "listExpenses" },
    submitExpense: { specifier: "../../api-client/sdk.gen", exportedName: "submitExpense" },
    api: { specifier: "../../api-client/sdk.gen", exportedName: "*" },
    client: { specifier: "../../api-client/client/client.gen", exportedName: "default" },
  });
  check("parse call sites", parsed === null ? null : collectCalls(parsed, 0), [
    { name: "fetchAll", line: 8, root: "fetchAll", properties: [], reference: false },
    { name: "listExpenses", line: 9, root: "api", properties: ["listExpenses"], reference: false },
    { name: "createQuery", line: 10, root: "createQuery", properties: [], reference: false },
    { name: "fetchAll", line: 10, root: "fetchAll", properties: [], reference: true },
  ]);

  const shadowed = parseTypeScript("case.ts", source([
    "import { listExpenses } from \"../../api-client/sdk.gen\";",
    "",
    "export async function load(listExpenses: () => Promise<unknown>): Promise<unknown> {",
    "  return listExpenses();",
    "}",
  ]));
  check("parse shadowed parameter", shadowed === null ? null : collectCalls(shadowed, 0), []);

  const forwarded = parseTypeScript("case.ts", source([
    "import { listExpenses } from \"../../api-client/sdk.gen\";",
    "import * as api from \"../../api-client/sdk.gen\";",
    "",
    "export const loadAll = listExpenses;",
    "export const loadOne = api.listExpenses;",
    "const inner = listExpenses;",
    "export { inner as loadInner };",
    "const hidden = listExpenses;",
  ]));
  check("parse local exports", forwarded === null ? null : collectLocalExports(forwarded), {
    loadAll: "loadAll",
    loadOne: "loadOne",
    loadInner: "inner",
  });

  const mixedBarrel = parseTypeScript("case.ts", source([
    "import { submitExpense } from \"../../api-client/sdk.gen\";",
    "export { listExpenses, submitExpense as saveExpense } from \"../../api-client/sdk.gen\";",
    "export type { Extra } from \"../../api-client/sdk.gen\";",
    "export { type Other } from \"../../api-client/sdk.gen\";",
    "export * from \"../../api-client/sdk.gen\";",
    "export const helper = 1;",
    "const local = 2;",
    "",
    "export function unused(): unknown {",
    "  return local;",
    "}",
  ]));
  check("mixed barrel reexports", mixedBarrel === null ? null : collectReexports(mixedBarrel), {
    listExpenses: "../../api-client/sdk.gen",
    saveExpense: "../../api-client/sdk.gen",
  });

  const localShadow = parseTypeScript("case.ts", source([
    "export { listExpenses } from \"../../api-client/sdk.gen\";",
    "",
    "export function listExpenses(): unknown {",
    "  return null;",
    "}",
    "",
    "export { submitExpense } from \"../../api-client/sdk.gen\";",
  ]));
  check("mixed barrel local name stays local", localShadow === null ? null : collectReexports(localShadow), {
    submitExpense: "../../api-client/sdk.gen",
  });

  check("split facet mark", splitFacetMark("use-case/library.borrow-copy#refusal-handler"), {
    id: "use-case/library.borrow-copy",
    facet: "refusal-handler",
  });
  check("split bare mark", splitFacetMark("use-case/library.borrow-copy"), {
    id: "use-case/library.borrow-copy",
    facet: null,
  });
  check("split malformed facet", splitFacetMark("use-case/library.borrow-copy#Bad_Facet"), {
    id: "use-case/library.borrow-copy#Bad_Facet",
    facet: null,
  });
  check("frontend facet marks", [
    isFrontendFacetMark("use-case/library.borrow-copy#query"),
    isFrontendFacetMark("use-case/library.borrow-copy#mutation"),
    isFrontendFacetMark("screen/library-app.loan-list#route"),
    isFrontendFacetMark("screen/library-app.loan-list#permission-gate"),
    isFrontendFacetMark("use-case/library.borrow-copy#route"),
    isFrontendFacetMark("screen/library-app.loan-list#query"),
    isFrontendFacetMark("aggregate/lending.loan#state"),
    isFrontendFacetMark("use-case/library.borrow-copy"),
  ], [true, true, true, true, false, false, false, false]);

  const faceted = parseTypeScript("case.ts", source([
    "export const litespec = {",
    "  implements: [",
    "    \"use-case/library.borrow-copy#query\",",
    "    \"use-case/library.borrow-copy#refusal-handler\",",
    "    \"screen/library-app.loan-list#cell\",",
    "    \"screen/library-app.loan-list#bogus\",",
    "    \"use-case/library.borrow-copy\",",
    "  ],",
    "} as const;",
  ]));
  check("collect frontend facet marks", faceted === null ? null : collectFrontendFacetMarks(collectMarks(faceted)), [
    { id: "use-case/library.borrow-copy", facet: "query", line: 1 },
    { id: "use-case/library.borrow-copy", facet: "refusal-handler", line: 1 },
    { id: "screen/library-app.loan-list", facet: "cell", line: 1 },
  ]);

  const refusalApp = joinPath(tmpRoot, "refusal-facet");
  const refusalFile = joinPath(refusalApp, "src/lib/screens/loan-detail/refusal.ts");
  mkdirSync(parentDir(refusalFile), { recursive: true });
  writeFileSync(refusalFile, source([
    "export const litespec = { implements: \"use-case/library.borrow-copy#refusal-handler\" } as const;",
    "",
    "export function borrowRefusalText(code: string): string {",
    "  switch (code) {",
    "    case \"lending.copy-not-available\":",
    "      return \"Unavailable.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
  ]), "utf8");
  const refusalContext: ReaderContext = {
    root: refusalApp,
    cacheDir: null,
    diagnose: (): void => {},
  };
  check("refusal switch facet attribution", readRefusalSwitches([joinPath(refusalApp, "src/lib")], refusalContext), [{
    file: "src/lib/screens/loan-detail/refusal.ts",
    line: 4,
    useCase: "use-case/library.borrow-copy",
    handledCodes: ["lending.copy-not-available"],
    usesSharedPresenter: false,
    marks: ["use-case/library.borrow-copy#refusal-handler"],
    facet: "refusal-handler",
  }]);

  const plainFile = joinPath(refusalApp, "src/lib/screens/loan-list/plain.ts");
  mkdirSync(parentDir(plainFile), { recursive: true });
  writeFileSync(plainFile, source([
    "export function listRefusalText(code: string): string {",
    "  switch (code) {",
    "    case \"lending.no-active-loans\":",
    "      return \"None.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
  ]), "utf8");
  check("refusal switch without mark keeps enclosing name", readRefusalSwitches([joinPath(refusalApp, "src/lib/screens/loan-list")], refusalContext), [{
    file: "src/lib/screens/loan-list/plain.ts",
    line: 2,
    useCase: "listRefusalText",
    handledCodes: ["lending.no-active-loans"],
    usesSharedPresenter: false,
    marks: [],
    facet: null,
  }]);

  const panelMarks = [
    "use-case/library.borrow-copy#mutation",
    "use-case/library.extend-loan#mutation",
    "use-case/library.renew-loan#form",
    "screen/library-app.settings#route",
  ];
  const panelFile = joinPath(refusalApp, "src/lib/screens/settings-panel/panel.ts");
  mkdirSync(parentDir(panelFile), { recursive: true });
  writeFileSync(panelFile, source([
    "export const litespec = { implements: [\"use-case/library.borrow-copy#mutation\", \"use-case/library.extend-loan#mutation\", \"use-case/library.renew-loan#form\", \"screen/library-app.settings#route\"] } as const;",
    "",
    "export function refusalCopyForBorrowCopy(code: string): string {",
    "  switch (code) {",
    "    case \"lending.copy-not-available\":",
    "      return \"Unavailable.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
    "",
    "export function refusalCopyForExtendLoan(code: string): string {",
    "  switch (code) {",
    "    case \"lending.loan-already-extended\":",
    "      return \"Extended.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
    "",
    "export function refusalCopyForRenewLoan(code: string): string {",
    "  switch (code) {",
    "    case \"lending.loan-not-renewable\":",
    "      return \"Not renewable.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
  ]), "utf8");
  check("refusal switches attribute by mutation and form stem", readRefusalSwitches([joinPath(refusalApp, "src/lib/screens/settings-panel")], refusalContext), [
    {
      file: "src/lib/screens/settings-panel/panel.ts",
      line: 4,
      useCase: "use-case/library.borrow-copy",
      handledCodes: ["lending.copy-not-available"],
      usesSharedPresenter: false,
      marks: panelMarks,
      facet: "mutation",
    },
    {
      file: "src/lib/screens/settings-panel/panel.ts",
      line: 13,
      useCase: "use-case/library.extend-loan",
      handledCodes: ["lending.loan-already-extended"],
      usesSharedPresenter: false,
      marks: panelMarks,
      facet: "mutation",
    },
    {
      file: "src/lib/screens/settings-panel/panel.ts",
      line: 22,
      useCase: "use-case/library.renew-loan",
      handledCodes: ["lending.loan-not-renewable"],
      usesSharedPresenter: false,
      marks: panelMarks,
      facet: "form",
    },
  ]);

  const otherFile = joinPath(refusalApp, "src/lib/screens/other-panel/other.ts");
  mkdirSync(parentDir(otherFile), { recursive: true });
  writeFileSync(otherFile, source([
    "export const litespec = { implements: [\"use-case/library.borrow-copy#mutation\", \"screen/library-app.settings#route\"] } as const;",
    "",
    "export function refusalCopyForSomethingElse(code: string): string {",
    "  switch (code) {",
    "    case \"lending.copy-not-available\":",
    "      return \"Unavailable.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
  ]), "utf8");
  check("refusal switch falls through to screen facet when no stem matches", readRefusalSwitches([joinPath(refusalApp, "src/lib/screens/other-panel")], refusalContext), [{
    file: "src/lib/screens/other-panel/other.ts",
    line: 4,
    useCase: "screen/library-app.settings",
    handledCodes: ["lending.copy-not-available"],
    usesSharedPresenter: false,
    marks: ["use-case/library.borrow-copy#mutation", "screen/library-app.settings#route"],
    facet: "route",
  }]);

  const handlerFile = joinPath(refusalApp, "src/lib/screens/handler-panel/handler.ts");
  mkdirSync(parentDir(handlerFile), { recursive: true });
  writeFileSync(handlerFile, source([
    "export const litespec = { implements: [\"use-case/library.borrow-copy#refusal-handler\", \"use-case/library.extend-loan#mutation\"] } as const;",
    "",
    "export function refusalCopyForExtendLoan(code: string): string {",
    "  switch (code) {",
    "    case \"lending.loan-already-extended\":",
    "      return \"Extended.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
  ]), "utf8");
  check("refusal-handler mark wins over matching mutation stem", readRefusalSwitches([joinPath(refusalApp, "src/lib/screens/handler-panel")], refusalContext), [{
    file: "src/lib/screens/handler-panel/handler.ts",
    line: 4,
    useCase: "use-case/library.borrow-copy",
    handledCodes: ["lending.loan-already-extended"],
    usesSharedPresenter: false,
    marks: ["use-case/library.borrow-copy#refusal-handler", "use-case/library.extend-loan#mutation"],
    facet: "refusal-handler",
  }]);

  const unmatchedFile = joinPath(refusalApp, "src/lib/screens/plain-panel/plain.ts");
  mkdirSync(parentDir(unmatchedFile), { recursive: true });
  writeFileSync(unmatchedFile, source([
    "export const litespec = { implements: \"use-case/library.borrow-copy#mutation\" } as const;",
    "",
    "export function refusalCopyForSomethingElse(code: string): string {",
    "  switch (code) {",
    "    case \"lending.copy-not-available\":",
    "      return \"Unavailable.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
  ]), "utf8");
  check("refusal switch without matching stem keeps enclosing name", readRefusalSwitches([joinPath(refusalApp, "src/lib/screens/plain-panel")], refusalContext), [{
    file: "src/lib/screens/plain-panel/plain.ts",
    line: 4,
    useCase: "refusalCopyForSomethingElse",
    handledCodes: ["lending.copy-not-available"],
    usesSharedPresenter: false,
    marks: ["use-case/library.borrow-copy#mutation"],
    facet: null,
  }]);

  const mixedCodesFile = joinPath(refusalApp, "src/lib/screens/mixed-panel/commands.generated.ts");
  mkdirSync(parentDir(mixedCodesFile), { recursive: true });
  writeFileSync(mixedCodesFile, source([
    "export const litespec = { implements: [\"use-case/library.borrow-copy#mutation\"] } as const;",
    "",
    "export function refusalCopyForBorrowCopy(code: string): string {",
    "  switch (code) {",
    "    case \"authorization.forbidden\":",
    "      return \"Forbidden.\";",
    "    case \"not-found\":",
    "      return \"Not found.\";",
    "    case \"unauthenticated\":",
    "      return \"Sign in.\";",
    "    default:",
    "      return \"Unknown.\";",
    "  }",
    "}",
  ]), "utf8");
  check("refusal switch on code keeps both dotted and generic refusal codes", readRefusalSwitches([joinPath(refusalApp, "src/lib/screens/mixed-panel")], refusalContext), [{
    file: "src/lib/screens/mixed-panel/commands.generated.ts",
    line: 4,
    useCase: "use-case/library.borrow-copy",
    handledCodes: ["authorization.forbidden", "not-found", "unauthenticated"],
    usesSharedPresenter: false,
    marks: ["use-case/library.borrow-copy#mutation"],
    facet: "mutation",
  }]);
} finally {
  rmSync(tmpRoot, { recursive: true, force: true });
}

if (failures.length > 0) {
  throw new Error(`calls.test.ts failed:\n${failures.join("\n")}`);
}
console.log(`calls.test.ts: ${passed} checks passed`);
