// Reader entry point. Reads one JSON request from standard input, writes one
// JSON response to standard output, and exits zero. Any failure exits non-zero
// with exactly one line on standard error; unparseable source files never fail
// the run but yield diagnostics in the response.

import { readFileSync, writeFileSync } from "node:fs";
import { exit, stdout } from "node:process";
import { collectOperations, sharedRootOf } from "./calls";
import { absolute, canonical, ensureDir, isDirectory, joinPath, relativeTo, toPosix } from "./files";
import { readTests } from "./tests";
import { parseRequest, Diagnostic, FrontendFacts, FrontendRequest, PROTOCOL_VERSION, READER_VERSION, ReaderContext, ReaderResponse } from "./protocol";
import * as ts from "typescript";
import { VERSION as SVELTE_VERSION } from "svelte/compiler";
import { readModules, readSvelteRoutes } from "./svelte";
import { readFrontendV2Facts } from "./index";

function readStdin(): string {
  return readFileSync(0, "utf8");
}

function fail(message: string): never {
  writeFileSync(2, `${message.replace(/[\r\n]+/g, " ").trim() || "reader error"}\n`, "utf8");
  exit(1);
}

function readFrontend(request: FrontendRequest, cacheDir: string | null): FrontendFacts {
  const root = request.root === "" ? absolute(".") : absolute(request.root);
  const diagnostics: Diagnostic[] = [];
  const attempted = new Set<string>();
  const context: ReaderContext = {
    root,
    cacheDir,
    factsCache: new Map<string, unknown>(),
    importCache: new Map<string, string | null>(),
    diagnose: (absPath: string, kind: "typescript" | "svelte"): void => {
      if (attempted.has(canonical(absPath))) return;
      attempted.add(canonical(absPath));
      const file = relativeTo(root, absPath) ?? toPosix(absPath);
      diagnostics.push({ file, line: 1, message: `parse error: ${kind} syntax error` });
    },
  };

  const missing = joinPath(root, ".litespec-missing");
  const at = (path: string): string => (path === "" ? missing : absolute(path));
  const modulesAbs = at(request.modules);
  const scan = readModules(modulesAbs, context);
  const operations = collectOperations(at(request.apiClient), context);
  const aliases = { ...request.aliases };
  // Standard SvelteKit sources import shared code as $lib/... while the CLI
  // sends the #lib mapping its package manifest declares. When the request
  // names no $lib mapping, point it at the shared source root holding the
  // modules, the frame, and the inline component and domain folders, so those
  // imports resolve to project files instead of reading as bare specifiers.
  // An explicit request mapping always wins.
  if (aliases["$lib"] === undefined) {
    const sharedAbs = sharedRootOf(modulesAbs, at(request.frame));
    if (isDirectory(sharedAbs)) aliases["$lib"] = sharedAbs;
  }
  const routesAbs = at(request.routes);
  const frameAbs = at(request.frame);
  const routes =
    request.platform === "svelte"
      ? readSvelteRoutes(routesAbs, modulesAbs, frameAbs, { operations, aliases }, context)
      : [];
  const testRootsAbs = request.testRoots.map(at);
  const tests = readTests(testRootsAbs, context);
  const v2Facts = readFrontendV2Facts({ routesAbs, modulesAbs, testRootsAbs }, context);
  diagnostics.sort((a, b) => (a.file < b.file ? -1 : a.file > b.file ? 1 : a.line - b.line));
  return {
    name: request.name,
    modules: scan.modules,
    routes,
    tests,
    diagnostics,
    vitestTests: v2Facts.vitestTests,
    invalidations: v2Facts.invalidations,
    refusalSwitches: v2Facts.refusalSwitches,
    prefetchCatches: v2Facts.prefetchCatches,
    tsconfigFlags: v2Facts.tsconfigFlags,
  };
}

async function writeStdout(payload: string): Promise<void> {
  await new Promise<void>((resolve, reject) => {
    stdout.write(payload, "utf8", (error) => {
      if (error) reject(error);
      else resolve();
    });
  });
}

async function main(): Promise<void> {
  let text: string;
  try {
    text = readStdin();
  } catch {
    fail("reader error: cannot read standard input");
  }
  let request;
  try {
    request = parseRequest(text);
  } catch (error) {
    fail(error instanceof Error ? error.message : "reader error: invalid request");
  }
  if (request.cache !== null && request.cache !== "") ensureDir(absolute(request.cache));
  const frontends: FrontendFacts[] = [];
  for (const frontend of request.frontends) {
    try {
      frontends.push(readFrontend(frontend, request.cache));
    } catch (error) {
      fail(error instanceof Error ? `reader error: ${error.message}` : "reader error: cannot read frontend");
    }
  }
  const response: ReaderResponse = {
    protocol: PROTOCOL_VERSION,
    reader: READER_VERSION,
    typescript: ts.version,
    svelte: SVELTE_VERSION,
    frontends,
  };
  try {
    await writeStdout(`${JSON.stringify(response)}\n`);
  } catch {
    fail("reader error: cannot write standard output");
  }
}

void main().catch((error: unknown) => {
  fail(error instanceof Error ? error.message : "reader error");
});
