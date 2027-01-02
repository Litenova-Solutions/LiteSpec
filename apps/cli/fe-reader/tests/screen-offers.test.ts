// Screen-offers false-positive regression tests for the frontend reader:
// layout +layout.svelte calls must be marked fromLayout, screen query/command
// wrappers under lib/screens must resolve to their module use cases, and direct
// module calls keep working. Run from apps/cli/fe-reader with:
//   node_modules/.bin/esbuild tests/screen-offers.test.ts --bundle --platform=node
//     --format=cjs --outfile=/tmp/screen-offers.test.cjs && node /tmp/screen-offers.test.cjs
import { mkdirSync, writeFileSync } from "node:fs";
import * as fs from "node:fs";
import { readSvelteRoutes } from "../src/svelte";
import { collectOperations } from "../src/calls";
import { joinPath, parentDir } from "../src/files";
import { ReaderContext } from "../src/protocol";

const { mkdtempSync, rmSync } = fs as unknown as {
  mkdtempSync: (prefix: string) => string;
  rmSync: (path: string, options: { recursive: boolean; force: boolean }) => void;
};

let passed = 0;
const failures: string[] = [];

function check(name: string, actual: unknown, expected: unknown): void {
  if (JSON.stringify(actual) === JSON.stringify(expected)) passed++;
  else failures.push(`${name}: expected ${JSON.stringify(expected)}, got ${JSON.stringify(actual)}`);
}

function source(lines: string[]): string {
  return lines.join("\n");
}

const cwd = process.cwd();
const tmpRoot = mkdtempSync(joinPath(cwd, "fe-reader-screen-offers-test-"));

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
    diagnose: (absPath: string): void => { diagnostics.push(absPath); },
  };
}

try {
  const appAbs = writeProject("main", {
    "tsconfig.json": "{}",
    "src/api-client/sdk.gen.ts": source([
      "export async function readSession(): Promise<unknown> { return {}; }",
      "export async function listAccounts(): Promise<unknown> { return []; }",
    ]),
    "src/lib/modules/accounts/read-session/litespec.ts":
      'export const litespec = { implements: "use-case/accounts.read-session" };\n',
    "src/lib/modules/accounts/list-accounts/query.ts": source([
      'import { listAccounts } from "../../../../api-client/sdk.gen";',
      "export function listAccountsQuery(): Promise<unknown> { return listAccounts(); }",
    ]),
    "src/lib/screens/account/queries.svelte.ts": source([
      'import { listAccountsQuery } from "../../modules/accounts/list-accounts/query";',
      "export function useAccountQueries(): unknown { return listAccountsQuery(); }",
    ]),
    "src/routes/+layout.svelte": source([
      "<script lang=\"ts\">",
      '  import { readSession } from "../api-client/sdk.gen";',
      "  readSession();",
      "</script>",
    ]),
    "src/routes/child/+page.svelte": source([
      "<script lang=\"ts\">",
      '  import { useAccountQueries } from "$lib/screens/account/queries";',
      "  useAccountQueries();",
      "</script>",
      "<h1>Child</h1>",
    ]),
    "src/routes/direct/+page.svelte": source([
      "<script lang=\"ts\">",
      '  import { listAccountsQuery } from "$lib/modules/accounts/list-accounts/query";',
      "  listAccountsQuery();",
      "</script>",
      "<h1>Direct</h1>",
    ]),
  });

  const diagnostics: string[] = [];
  const context = makeContext(appAbs, diagnostics);
  const modulesAbs = joinPath(appAbs, "src/lib/modules");
  const routesAbs = joinPath(appAbs, "src/routes");
  const frameAbs = joinPath(appAbs, "src/lib/app");
  const operations = collectOperations(joinPath(appAbs, "src/api-client"), context);
  const routes = readSvelteRoutes(
    routesAbs,
    modulesAbs,
    frameAbs,
    { operations, aliases: { "$lib": joinPath(appAbs, "src/lib"), "#lib": joinPath(appAbs, "src/lib") } },
    context,
  );

  const child = routes.find(route => route.address === "/child");
  check("child route found", child !== undefined, true);
  check("layout call is marked fromLayout", child?.calls.some(call => call.operation === "readSession" && call.fromLayout === true), true);
  check("no unflagged layout call", child?.calls.some(call => call.operation === "readSession" && call.fromLayout === false), false);
  check("wrapper resolves to module use case", child?.calls.some(call => call.operation === "listAccounts" && call.fromLayout === false), true);

  const direct = routes.find(route => route.address === "/direct");
  check("direct route found", direct !== undefined, true);
  check("direct module call works", direct?.calls.some(call => call.operation === "listAccounts" && call.fromLayout === false), true);

  check("diagnostics", diagnostics, []);
} finally {
  rmSync(tmpRoot, { recursive: true, force: true });
}

if (failures.length > 0) {
  throw new Error(`screen-offers.test.ts failed:\n${failures.join("\n")}`);
}
console.log(`screen-offers.test.ts: ${passed} checks passed`);