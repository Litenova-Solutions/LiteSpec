// Use-case module reading and Svelte route reading. A module
// entry comes from a use-case folder below the modules root: a module-level
// use case two levels deep, {module}/{use-case}/, or an aggregate use case
// three levels deep, {module}/{aggregate}/{use-case}/; its marks are every
// implements value of every exported litespec constant. A litespec.ts
// elsewhere names no module. A Svelte route entry is a folder
// holding a +page.svelte; its mark comes from the module script of the
// +page.svelte, because SvelteKit refuses any other export from a +page.ts.
// Each route also counts the calls and navigations of its ancestor layouts,
// the +layout.ts and +layout.server.ts files above it, with every file those
// layouts reach through the frame and the use-case modules.

import * as ts from "typescript";
import { collectLayoutCalls, collectLayoutLinks, collectLayoutNavigations, collectRouteCalls, collectRouteLinks, collectRouteNavigations, CallScope, RouteEntry } from "./calls";
import { baseName, canonical, isFile, isWithin, joinPath, listDirsRecursive, listFilesRecursive, parentDir, readText, relativeTo, toPosix } from "./files";
import { firstMarkLine, lineOf, markValues, parseTypeScript, plainText, readFacts, walk } from "./parse";
import { CallFacts, LinkFacts, ModuleFacts, NavigationFacts, PrefetchFacts, ReaderContext, RouteFacts } from "./protocol";

export interface ModuleScan {
  modules: ModuleFacts[];
  folders: Set<string>;
}

// The screen-slice root beside the modules root: src/lib/screens holding one
// {screen}/ folder per screen slice, beside src/lib/modules. A modules root
// that already is the screens root has no sibling to scan.
export function screensRootOf(modulesAbs: string): string | null {
  if (baseName(modulesAbs) === "screens") return null;
  const sibling = joinPath(parentDir(modulesAbs), "screens");
  return canonical(sibling) === canonical(modulesAbs) ? null : sibling;
}

type ModuleFolderRule = (depth: number, hasMarkFile: boolean, hasChildDir: boolean) => boolean;

function scanModuleRoot(rootAbs: string, rule: ModuleFolderRule, context: ReaderContext): ModuleScan {
  const modules: ModuleFacts[] = [];
  const folders = new Set<string>();
  for (const { dir, hasChildDir } of listDirsRecursive(rootAbs)) {
    const rel = relativeTo(rootAbs, dir);
    const depth = rel === null ? 0 : rel.split("/").length;
    const hasMarkFile = isFile(joinPath(dir, "litespec.ts"));
    if (!rule(depth, hasMarkFile, hasChildDir)) continue;
    folders.add(canonical(dir));
    const folder = relativeTo(context.root, dir) ?? toPosix(dir);
    const markAbs = joinPath(dir, "litespec.ts");
    if (!hasMarkFile) {
      modules.push({ folder, file: `${folder}/litespec.ts`, line: 1, marks: [] });
      continue;
    }
    const facts = readFacts(markAbs, "ts", context);
    if (facts === null) {
      modules.push({ folder, file: relativeTo(context.root, markAbs) ?? toPosix(markAbs), line: 1, marks: [] });
      continue;
    }
    modules.push({
      folder,
      file: relativeTo(context.root, markAbs) ?? toPosix(markAbs),
      line: firstMarkLine(facts.marks),
      marks: markValues(facts.marks),
    });
  }
  return { modules, folders };
}

// Every use-case folder below the modules root: a folder two levels deep,
// {module}/{use-case}/, holding a mark file or no child folder, or a folder
// three levels deep, {module}/{aggregate}/{use-case}/, holding a mark file.
// A two-level folder with child folders and no mark file is an aggregate
// container, and a three-level folder without a mark file reads as a partials
// folder: neither names a module. A litespec.ts at any other depth names no
// module. Beside the modules root, every screen-slice folder one level deep
// below the screens root, {screen}/, holding a mark file names a module the
// same way, so screens/{screen}/litespec.ts marks count beside
// modules/{module}/{use-case}/litespec.ts marks. Entries come out sorted by
// folder.
export function readModules(modulesAbs: string, context: ReaderContext): ModuleScan {
  const modulesRule: ModuleFolderRule = (depth, hasMarkFile, hasChildDir) =>
    (depth === 2 && (hasMarkFile || !hasChildDir)) || (depth === 3 && hasMarkFile);
  const scan = scanModuleRoot(modulesAbs, modulesRule, context);
  const modules = [...scan.modules];
  const folders = new Set(scan.folders);
  const screensAbs = screensRootOf(modulesAbs);
  if (screensAbs !== null) {
    const screensRule: ModuleFolderRule = (depth, hasMarkFile) => depth === 1 && hasMarkFile;
    const screenScan = scanModuleRoot(screensAbs, screensRule, context);
    modules.push(...screenScan.modules);
    for (const folder of screenScan.folders) folders.add(folder);
  }
  modules.sort((a, b) => (a.folder < b.folder ? -1 : a.folder > b.folder ? 1 : 0));
  return { modules, folders };
}

function routeAddress(routesAbs: string, pageDirAbs: string): string {
  const rel = relativeTo(routesAbs, pageDirAbs);
  if (rel === null || rel === "") return "/";
  const kept = rel.split("/").filter(segment => !/^\(.*\)$/.test(segment));
  return kept.length === 0 ? "/" : `/${kept.join("/")}`;
}

// The layout entries above a route folder: the +layout.ts and +layout.server.ts
// at each level from the route folder up to the routes root. Layouts nest, so
// a route counts every ancestor layout's contribution.
function layoutEntries(routesAbs: string, dirAbs: string): RouteEntry[] {
  const entries: RouteEntry[] = [];
  let current = dirAbs;
  while (isWithin(routesAbs, current)) {
    for (const name of ["+layout.ts", "+layout.server.ts", "+layout.svelte"]) {
      const absPath = joinPath(current, name);
      if (isFile(absPath)) entries.push({ absPath, dirAbs: current });
    }
    if (canonical(current) === canonical(routesAbs)) break;
    const parent = parentDir(current);
    if (parent === current) break;
    current = parent;
  }
  return entries;
}

function byFileLine(a: { file: string; line: number }, b: { file: string; line: number }): number {
  return a.file < b.file ? -1 : a.file > b.file ? 1 : a.line - b.line;
}

// Every Svelte route entry: each folder below the routes root holding a
// +page.svelte (with its +page.ts and +page.server.ts scripts and ancestor
// layouts), plus every LiteUI screen component (*Screen.svelte or
// *Screen.generated.svelte) under the frontend's src/ root outside routes.
// Entries come out sorted by file.
function isLiteUiScreenFile(filePath: string): boolean {
  const name = baseName(filePath);
  return name.endsWith("Screen.svelte") || name.endsWith("Screen.generated.svelte");
}

function liteUiScreenAddress(srcAbs: string, screenAbs: string): string {
  const rel = relativeTo(srcAbs, screenAbs);
  if (rel === null || rel === "") return "/";
  const stem = rel.replace(/Screen(?:\.generated)?\.svelte$/, "").replace(/\/index$/, "");
  return stem.length === 0 ? "/" : `/${stem}`;
}

export function readSvelteRoutes(
  routesAbs: string,
  modulesAbs: string,
  frameAbs: string,
  scope: Omit<CallScope, "routeDirAbs" | "modulesAbs" | "frameAbs">,
  context: ReaderContext,
): RouteFacts[] {
  const routes: RouteFacts[] = [];
  const seenFiles = new Set<string>();
  const pages = listFilesRecursive(routesAbs, [".svelte"]).filter(page => baseName(page) === "+page.svelte");
  for (const pageAbs of pages) {
    seenFiles.add(canonical(pageAbs));
    const dirAbs = parentDir(pageAbs);
    const scriptAbs = joinPath(dirAbs, "+page.ts");
    const hasScript = isFile(scriptAbs);
    const serverScriptAbs = joinPath(dirAbs, "+page.server.ts");
    const hasServerScript = isFile(serverScriptAbs);
    const file = relativeTo(context.root, pageAbs) ?? toPosix(pageAbs);
    let line = 1;
    let marks: string[] = [];
    const facts = readFacts(pageAbs, "svelte", context);
    if (facts !== null) {
      line = firstMarkLine(facts.marks);
      marks = markValues(facts.marks);
    }
    const entries = [
      { absPath: pageAbs, dirAbs },
      ...(hasScript ? [{ absPath: scriptAbs, dirAbs }] : []),
      ...(hasServerScript ? [{ absPath: serverScriptAbs, dirAbs }] : []),
    ];
    const layouts = layoutEntries(routesAbs, dirAbs);
    const layoutScope = { frameAbs, modulesAbs, operations: scope.operations, aliases: scope.aliases };
    const calls: CallFacts[] = [
      ...collectRouteCalls(entries, { ...scope, routeDirAbs: dirAbs, modulesAbs, frameAbs }, context),
      ...collectLayoutCalls(layouts, layoutScope, context),
    ].sort(byFileLine);
    const navigations: NavigationFacts[] = [
      ...collectRouteNavigations(entries, { ...scope, routeDirAbs: dirAbs, modulesAbs, frameAbs }, context),
      ...collectLayoutNavigations(layouts, layoutScope, context),
    ].sort(byFileLine);
    const links: LinkFacts[] = [
      ...collectRouteLinks(entries, { ...scope, routeDirAbs: dirAbs, modulesAbs, frameAbs }, context),
      ...collectLayoutLinks(layouts, layoutScope, context),
    ].sort(byFileLine);
    routes.push({
      file,
      line,
      address: routeAddress(routesAbs, dirAbs),
      marks,
      calls,
      navigations,
      links,
    });
  }

  // Also scan LiteUI screen components (*Screen.svelte / *Screen.generated.svelte) under src/.
  const srcAbs = parentDir(routesAbs);
  if (baseName(srcAbs) === "src") {
    const screens = listFilesRecursive(srcAbs, [".svelte"]).filter(
      candidate => isLiteUiScreenFile(candidate) && !isWithin(routesAbs, candidate) && !seenFiles.has(canonical(candidate)),
    );
    for (const screenAbs of screens) {
      const dirAbs = parentDir(screenAbs);
      const file = relativeTo(context.root, screenAbs) ?? toPosix(screenAbs);
      let line = 1;
      let marks: string[] = [];
      const facts = readFacts(screenAbs, "svelte", context);
      if (facts !== null) {
        line = firstMarkLine(facts.marks);
        marks = markValues(facts.marks);
      }
      const entries = [{ absPath: screenAbs, dirAbs }];
      const calls: CallFacts[] = collectRouteCalls(
        entries,
        { ...scope, routeDirAbs: dirAbs, modulesAbs, frameAbs },
        context,
      ).sort(byFileLine);
      const navigations: NavigationFacts[] = collectRouteNavigations(
        entries,
        { ...scope, routeDirAbs: dirAbs, modulesAbs, frameAbs },
        context,
      ).sort(byFileLine);
      const links: LinkFacts[] = collectRouteLinks(
        entries,
        { ...scope, routeDirAbs: dirAbs, modulesAbs, frameAbs },
        context,
      ).sort(byFileLine);
      routes.push({
        file,
        line,
        address: liteUiScreenAddress(srcAbs, screenAbs),
        marks,
        calls,
        navigations,
        links,
      });
    }
  }

  routes.sort((a, b) => (a.file < b.file ? -1 : a.file > b.file ? 1 : 0));
  return routes;
}

// Route loader prefetch extraction. A prefetch is a prefetchQuery,
// prefetchInfiniteQuery or ensureQueryData call, or a query call whose
// options object holds a queryKey, in a +page.ts loader. The query names the
// root of its queryKey expression, and a catch guard is a .catch(...) call
// chained over the prefetch or a try block holding it, found without
// crossing a function boundary.

const PREFETCH_NAMES = new Set(["prefetchQuery", "prefetchInfiniteQuery", "ensureQueryData"]);

function unwrapPrefetch(node: ts.Expression): ts.Expression {
  let current = node;
  while (ts.isParenthesizedExpression(current)) current = current.expression;
  return current;
}

function calleePropertyName(callee: ts.Expression): string | null {
  const unwrapped = unwrapPrefetch(callee);
  if (ts.isIdentifier(unwrapped)) return unwrapped.text;
  if (ts.isPropertyAccessExpression(unwrapped) && ts.isIdentifier(unwrapped.name)) return unwrapped.name.text;
  return null;
}

// The queryKey initializer of a call options object, or null when the first
// argument holds none.
function queryKeyInitializerOf(call: ts.CallExpression): ts.Expression | null {
  const first = call.arguments[0];
  if (first === undefined) return null;
  const unwrapped = unwrapPrefetch(first);
  if (!ts.isObjectLiteralExpression(unwrapped)) return null;
  for (const prop of unwrapped.properties) {
    if (!ts.isPropertyAssignment(prop)) continue;
    const key = ts.isIdentifier(prop.name) ? prop.name.text : plainText(prop.name);
    if (key === "queryKey") return prop.initializer;
  }
  return null;
}

function isPrefetchCall(node: ts.CallExpression): boolean {
  const name = calleePropertyName(node.expression);
  if (name === null) return false;
  if (PREFETCH_NAMES.has(name)) return true;
  return name === "query" && queryKeyInitializerOf(node) !== null;
}

// The query a prefetch prefetches: the text of a literal key, the root
// identifier of a key chain such as options.queryKey, the callee name of a
// key factory call, or the first entry of a key array.
function queryNameOf(expression: ts.Expression): string {
  const unwrapped = unwrapPrefetch(expression);
  const text = plainText(unwrapped);
  if (text !== null) return text;
  if (ts.isIdentifier(unwrapped)) return unwrapped.text;
  if (ts.isPropertyAccessExpression(unwrapped)) {
    let current: ts.Expression = unwrapped.expression;
    while (ts.isPropertyAccessExpression(current)) current = current.expression;
    const root = unwrapPrefetch(current);
    return ts.isIdentifier(root) ? root.text : "";
  }
  if (ts.isCallExpression(unwrapped)) return queryNameOf(unwrapped.expression);
  if (ts.isArrayLiteralExpression(unwrapped)) {
    const first = unwrapped.elements[0];
    return first === undefined ? "" : queryNameOf(first);
  }
  return "";
}

function isFunctionBoundary(parent: ts.Node, child: ts.Node): boolean {
  return (
    (ts.isArrowFunction(parent) || ts.isFunctionExpression(parent) || ts.isFunctionDeclaration(parent)) &&
    parent.body === child
  );
}

// Whether a .catch(...) call chains over the node from a receiver position,
// or a try block holds it, without crossing a function boundary on the way.
function hasCatchGuard(node: ts.Node): boolean {
  let child: ts.Node = node;
  let parent: ts.Node | undefined = node.parent;
  while (parent !== undefined && !ts.isSourceFile(parent)) {
    if (isFunctionBoundary(parent, child)) return false;
    if (ts.isTryStatement(parent)) return parent.tryBlock === child;
    if (ts.isCallExpression(parent) && calleePropertyName(parent.expression) === "catch") return true;
    child = parent;
    parent = parent.parent;
  }
  return false;
}

interface FilePrefetch {
  line: number;
  query: string;
  hasCatch: boolean;
}

function extractPrefetches(absPath: string, context: ReaderContext): FilePrefetch[] {
  const text = readText(absPath);
  if (text === null) return [];
  const sourceFile = parseTypeScript(absPath, text);
  if (sourceFile === null) {
    context.diagnose(absPath, "typescript");
    return [];
  }
  const found: FilePrefetch[] = [];
  walk(sourceFile, node => {
    if (!ts.isCallExpression(node) || !isPrefetchCall(node)) return;
    const key = queryKeyInitializerOf(node);
    found.push({
      line: lineOf(sourceFile, node),
      query: key === null ? "" : queryNameOf(key),
      hasCatch: hasCatchGuard(node),
    });
  });
  return found;
}

// Every route loader prefetch in a +page.ts below the routes root, in file
// and line order. A loader that fails to parse is diagnosed and contributes
// no prefetches.
export function readPrefetchCatches(routesAbs: string, context: ReaderContext): PrefetchFacts[] {
  const facts: PrefetchFacts[] = [];
  const pages = listFilesRecursive(routesAbs, [".ts"]).filter(file => baseName(file) === "+page.ts");
  for (const absPath of pages) {
    const rel = relativeTo(context.root, absPath) ?? toPosix(absPath);
    for (const item of extractPrefetches(absPath, context)) {
      facts.push({ file: rel, line: item.line, query: item.query, hasCatch: item.hasCatch });
    }
  }
  facts.sort((a, b) => (a.file < b.file ? -1 : a.file > b.file ? 1 : a.line - b.line));
  return facts;
}
