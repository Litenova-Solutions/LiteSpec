// Generated-client operation discovery and per-route call collection. An
// operation is a named function export of the generated client folder,
// reported as the client exports it, except for the generator's bundled
// runtime under client/ and core/. Calls are collected from the route entry
// files and from every file reached through relative and alias imports within the
// route's own folder, the frame and the use-case modules, following imports
// transitively with cycle protection. Shared packages are never followed:
// only relative, alias and workspace package imports resolve to project files. A call counts
// only when its callee, or a function it passes as an argument, binds
// through the file's imports to an export of a *.gen.ts file, following
// barrel re-exports. A same-named local function is never an operation
// call, and a wrapper that calls the bound generated symbol reports the
// operation at the wrapper's own call site. A forwarding wrapper
// (`export const alias = ...`) and a namespace re-export
// (`export * as api from "...sdk.gen"`) resolve through the same binding
// chain, and an import whose specifier resolves to no file on disk never
// matches by its text alone. Layout files contribute
// separately: each layout counts its own calls and the calls of every file
// reached through the frame and the use-case modules it imports for every
// route under it.

import * as fs from "node:fs";

// readdirSync is declared in the ambient Node signatures; realpathSync is
// read through the same module so the signatures stay minimal.
const { readdirSync, realpathSync } = fs as unknown as {
  readdirSync: (path: string) => string[];
  realpathSync: (path: string) => string;
};
import { absolute, baseName, canonical, isDirectory, isFile, isWithin, joinPath, listFilesRecursive, parentDir, readText, relativeTo, toPosix } from "./files";
import { CallSite, FileFacts, FileKind, readFacts } from "./parse";
import { CallFacts, LinkFacts, NavigationFacts, ReaderContext } from "./protocol";

export function toPascalCase(name: string): string {
  return name
    .split(/[-_]+/)
    .filter(part => part.length > 0)
    .map(part => part.charAt(0).toUpperCase() + part.slice(1))
    .join("");
}

// The called name with a trailing Async removed, so a listExpensesAsync call
// matches the listExpenses operation.
function stripAsync(name: string): string {
  return name.length > 5 && name.endsWith("Async") ? name.slice(0, -5) : name;
}

function operationKey(name: string): string {
  return toPascalCase(stripAsync(name));
}

function kindOf(absPath: string): FileKind {
  return baseName(absPath).endsWith(".svelte") ? "svelte" : "ts";
}

// Longest first, so InfiniteQueryKey is tried before QueryKey.
const QUERY_HELPER_SUFFIXES = ["InfiniteQueryKey", "InfiniteOptions", "QueryKey", "Options", "Mutation"];

// The generated client folder also holds the generator's fetch runtime: hey-api
// writes createConfig, buildUrl and createClient into *.gen.ts files under
// client/ and core/ folders. Those are helpers, not API operations, so a screen
// that builds its client with them must never be reported as calling an
// unrecorded operation. Skip every generated file below a client/ or core/
// folder; operations come from the SDK and the query plugin output only.
const GENERATOR_RUNTIME_FOLDERS = new Set(["client", "core"]);

function isGeneratorRuntimeFile(apiClientAbs: string, file: string): boolean {
  const rel = relativeTo(apiClientAbs, file);
  if (rel === null) return false;
  const folders = rel.split("/");
  folders.pop(); // the last segment is the file name, not a folder
  return folders.some(folder => GENERATOR_RUNTIME_FOLDERS.has(folder));
}

// Every operation the generated client folder exports, keyed by its
// PascalCase form and reported as the client exports it. Only the files the
// client generator writes (named *.gen.ts) hold operations, and the runtime
// folders above are skipped, so a hand-written helper beside them is never
// mistaken for one. A client file that fails to parse is diagnosed and
// contributes no operations.
export function collectOperations(apiClientAbs: string, context: ReaderContext): Map<string, string> {
  const operations = new Map<string, string>();
  for (const file of listFilesRecursive(apiClientAbs, [".ts"])) {
    if (!/\.gen\.ts$/.test(file)) continue;
    if (isGeneratorRuntimeFile(apiClientAbs, file)) continue;
    const facts = readFacts(file, "ts", context);
    if (facts === null) continue;
    for (const name of facts.functions) {
      const key = operationKey(name);
      if (key !== "" && !operations.has(key)) operations.set(key, name);
    }
  }
  // A query-library plugin of the client generator wraps each operation in
  // helpers named after it (listExpensesOptions, listExpensesQueryKey,
  // submitExpenseMutation). A call to a helper is a call to its operation, so
  // the helper reports the operation it wraps.
  for (const [key] of operations) {
    for (const suffix of QUERY_HELPER_SUFFIXES) {
      if (!key.endsWith(suffix) || key.length === suffix.length) continue;
      const wrapped = operations.get(key.slice(0, -suffix.length));
      if (wrapped !== undefined) {
        operations.set(key, wrapped);
        break;
      }
    }
  }
  return operations;
}


// The entry a record holds under a key the source wrote, or undefined when
// the record holds none. A plain object answers inherited names such as
// valueOf or toString for a key it does not hold, so only an own entry counts.
function ownEntry<T>(record: Record<string, T> | undefined, key: string): T | undefined {
  return record !== undefined && Object.hasOwn(record, key) ? record[key] : undefined;
}

function probeCandidates(resolved: string): string | null {
  const candidates = [
    resolved,
    `${resolved}.ts`,
    `${resolved}.svelte`,
    joinPath(resolved, "index.ts"),
  ];
  if (resolved.endsWith(".js")) candidates.push(`${resolved.slice(0, -3)}.ts`);
  for (const candidate of candidates) {
    if (isFile(candidate)) return candidate;
  }
  return null;
}

// The package name and path below it of a bare package specifier: for
// "@scope/api/src/index" the package is "@scope/api" and the path below it
// is "src/index".
function splitPackageSpecifier(specifier: string): { pkg: string; sub: string } {
  const parts = specifier.split("/");
  if (specifier.startsWith("@") && parts.length > 1) {
    return { pkg: `${parts[0]}/${parts[1]}`, sub: parts.slice(2).join("/") };
  }
  return { pkg: parts[0] ?? "", sub: parts.slice(1).join("/") };
}

// The entry file of one package folder for a path below the package, or for
// the package root its declared entry: the exports "." target, then main,
// then the conventional index files.
function packageEntryFile(pkgDirAbs: string, sub: string): string | null {
  if (sub !== "") return probeCandidates(joinPath(pkgDirAbs, sub));
  const manifest = readText(joinPath(pkgDirAbs, "package.json"));
  if (manifest !== null) {
    try {
      const doc = JSON.parse(manifest) as Record<string, unknown>;
      const exportsField = doc["exports"];
      const dot = typeof exportsField === "string" ? exportsField
        : exportsField !== null && typeof exportsField === "object" ? (exportsField as Record<string, unknown>)["."]
        : undefined;
      const dotText = typeof dot === "string" ? dot
        : dot !== null && typeof dot === "object"
          ? Object.values(dot as Record<string, unknown>).find((value): value is string => typeof value === "string")
          : undefined;
      if (dotText !== undefined) return probeCandidates(joinPath(pkgDirAbs, dotText));
      const main = doc["main"];
      if (typeof main === "string") return probeCandidates(joinPath(pkgDirAbs, main));
    } catch {
      // An unreadable manifest falls through to the conventional entries.
    }
  }
  return probeCandidates(joinPath(pkgDirAbs, "src/index")) ?? probeCandidates(joinPath(pkgDirAbs, "index"));
}

// The container folders a workspace root declares its packages under: the
// conventional packages and apps folders plus every folder the root
// package.json workspaces list or the pnpm workspace file names.
function workspaceContainers(rootAbs: string): string[] {
  const containers = new Set<string>(["packages", "apps"]);
  const addGlob = (glob: string): void => {
    const prefix = glob.replace(/\/\*.*$/, "").replace(/^['"]|['"]$/g, "");
    if (prefix !== "" && !prefix.includes("*")) containers.add(prefix);
  };
  const manifest = readText(joinPath(rootAbs, "package.json"));
  if (manifest !== null) {
    try {
      const doc = JSON.parse(manifest) as Record<string, unknown>;
      const workspaces = doc["workspaces"];
      const globs = Array.isArray(workspaces) ? workspaces
        : workspaces !== null && typeof workspaces === "object" ? (workspaces as Record<string, unknown>)["packages"]
        : undefined;
      if (Array.isArray(globs)) for (const glob of globs) if (typeof glob === "string") addGlob(glob);
    } catch { /* no declared containers beyond the conventional ones */ }
  }
  const workspaceFile = readText(joinPath(rootAbs, "pnpm-workspace.yaml"));
  if (workspaceFile !== null) {
    let inPackages = false;
    for (const line of workspaceFile.split("\n")) {
      if (/^packages:/.test(line)) { inPackages = true; continue; }
      if (inPackages) {
        const item = /^\s+-\s+(.+?)\s*$/.exec(line);
        if (item !== null && item[1] !== undefined) addGlob(item[1]);
        else if (/^\S/.test(line)) inPackages = false;
      }
    }
  }
  return [...containers];
}

const barePackageCache = new Map<string, string | null>();

// The entry file a bare package specifier resolves to from one folder: a
// workspace package found by walking up to a workspace root, through its
// node_modules link when that link points at the workspace folder itself
// and through the container folders the root declares otherwise. An
// installed dependency outside the workspace never resolves here, so a
// bare import of one reads as unresolved. Results are memoised per run.
function resolveBarePackage(specifier: string, importerDirAbs: string): string | null {
  const { pkg, sub } = splitPackageSpecifier(specifier);
  if (pkg === "" || pkg.startsWith("#")) return null;
  const cacheKey = `${pkg}\n${sub}\n${importerDirAbs}`;
  const cached = barePackageCache.get(cacheKey);
  if (cached !== undefined) return cached;
  let found: string | null = null;
  let current = importerDirAbs;
  for (let depth = 0; depth < 16 && found === null; depth++) {
    const linked = joinPath(current, "node_modules", pkg);
    if (isDirectory(linked)) {
      try {
        const real = toPosix(realpathSync(linked));
        if (!real.split("/").includes("node_modules")) found = packageEntryFile(real, sub);
      } catch { /* an unreadable link is no workspace package */ }
    }
    if (found === null) {
      for (const container of workspaceContainers(current)) {
        const containerAbs = joinPath(current, container);
        if (!isDirectory(containerAbs)) continue;
        let entries: string[] = [];
        try { entries = readdirSync(containerAbs); } catch { continue; }
        for (const entry of entries) {
          const dirAbs = joinPath(containerAbs, entry);
          if (!isDirectory(dirAbs)) continue;
          const manifest = readText(joinPath(dirAbs, "package.json"));
          if (manifest === null) continue;
          try {
            const doc = JSON.parse(manifest) as Record<string, unknown>;
            if (doc["name"] === pkg) { found = packageEntryFile(dirAbs, sub); break; }
          } catch { /* a folder whose manifest does not parse names no package */ }
        }
        if (found !== null) break;
      }
    }
    const parent = parentDir(current);
    if (parent === current) break;
    current = parent;
  }
  barePackageCache.set(cacheKey, found);
  return found;
}

// Resolves a relative, alias or workspace package import to an absolute
// file path, or null when the specifier is bare or has no file on disk.
export function resolveImport(specifier: string, importerDirAbs: string, aliases: Record<string, string>): string | null {
  if (typeof specifier !== "string") return null;
  let resolved: string | null = null;
  if (specifier.startsWith("./") || specifier.startsWith("../") || specifier === "." || specifier === "..") {
    resolved = absolute(joinPath(importerDirAbs, specifier));
  } else {
    let bestKey = "";
    for (const key of Object.keys(aliases)) {
      if ((specifier === key || specifier.startsWith(`${key}/`)) && key.length > bestKey.length) bestKey = key;
    }
    if (bestKey !== "") {
      const target = ownEntry(aliases, bestKey);
      if (target !== undefined && target !== "") resolved = absolute(target + specifier.slice(bestKey.length));
    } else {
      const bare = resolveBarePackage(specifier, importerDirAbs);
      if (bare !== null) return bare;
    }
  }
  if (resolved === null) return null;
  return probeCandidates(resolved);
}

// Per-frontend memoised wrapper around resolveImport so repeated walks across
// routes do not re-stat shared imports.
function resolveImportCached(specifier: string, importerDirAbs: string, aliases: Record<string, string>, context: ReaderContext): string | null {
  const cache = context.importCache;
  if (cache === undefined) return resolveImport(specifier, importerDirAbs, aliases);
  const key = `${importerDirAbs}\n${specifier}`;
  if (cache.has(key)) return cache.get(key) ?? null;
  const target = resolveImport(specifier, importerDirAbs, aliases);
  cache.set(key, target);
  return target;
}

export interface RouteEntry {
  absPath: string;
  dirAbs: string;
}

export interface CallScope {
  routeDirAbs: string;
  modulesAbs: string;
  frameAbs: string;
  operations: Map<string, string>;
  aliases: Record<string, string>;
}

export interface LayoutScope {
  frameAbs: string;
  modulesAbs: string;
  operations: Map<string, string>;
  aliases: Record<string, string>;
}

// The shared source root a route reaches besides its own folder: the parent
// holding the use-case modules, the frame, and the inline component and
// domain folders a standard SvelteKit app keeps beside them
// (components/ui, components/blocks, domain). A route reaches the frame
// helpers and blocks it renders and the use-case modules those read, so every
// project-local import below this root is followed. Shared packages stay out:
// only relative, alias and workspace package imports resolve to project files, so a bare
// specifier never reaches this root.
export function sharedRootOf(modulesAbs: string, frameAbs: string): string {
  if (canonical(parentDir(modulesAbs)) === canonical(parentDir(frameAbs))) return parentDir(modulesAbs);
  return parentDir(frameAbs);
}

interface VisitedFile {
  absPath: string;
  dirAbs: string;
  facts: FileFacts;
}

// Every file reached from the route entries, following imports within the
// route folder and the shared source root: a route reaches its modules, the
// frame helpers and inline blocks it renders, and the domain pieces those
// read, and a module may compose another use case's module, which the screen
// then offers too. Shared packages are never followed. Files are visited once.
function walkRouteFiles(entries: RouteEntry[], scope: CallScope, context: ReaderContext): VisitedFile[] {
  const found: VisitedFile[] = [];
  const sharedAbs = sharedRootOf(scope.modulesAbs, scope.frameAbs);
  const inScope = (absPath: string): boolean =>
    isWithin(scope.routeDirAbs, absPath) || isWithin(sharedAbs, absPath);

  const visited = new Set<string>();
  const queue: VisitedFile[] = [];
  for (const entry of entries) {
    if (visited.has(canonical(entry.absPath))) continue;
    visited.add(canonical(entry.absPath));
    const facts = readFacts(entry.absPath, kindOf(entry.absPath), context);
    if (facts !== null) queue.push({ absPath: entry.absPath, dirAbs: entry.dirAbs, facts });
  }
  while (queue.length > 0) {
    const current = queue.shift();
    if (current === undefined) break;
    found.push(current);
    for (const specifier of current.facts.imports) {
      const target = resolveImportCached(specifier, current.dirAbs, scope.aliases, context);
      if (target === null || !inScope(target)) continue;
      const facts = readFacts(target, kindOf(target), context);
      if (facts === null) continue;
      const names = ownEntry(current.facts.namedImports, specifier);
      // A module entry file only re-exports: follow just the files the imported names come from,
      // so importing one slice through the entry does not reach every slice of the module.
      if (Object.keys(facts.reexports ?? {}).length > 0 && names !== undefined && !names.includes("*")) {
        for (const name of names) {
          const from = ownEntry(facts.reexports, name);
          const sliceTarget = from === undefined ? null : resolveImportCached(from, parentDir(target), scope.aliases, context);
          if (sliceTarget === null || visited.has(canonical(sliceTarget)) || !inScope(sliceTarget)) continue;
          const sliceFacts = readFacts(sliceTarget, kindOf(sliceTarget), context);
          if (sliceFacts === null || readsOnlyConstants([name], sliceFacts)) continue;
          visited.add(canonical(sliceTarget));
          queue.push({ absPath: sliceTarget, dirAbs: parentDir(sliceTarget), facts: sliceFacts });
        }
        continue;
      }
      if (names !== undefined && readsOnlyConstants(names, facts)) continue;
      if (visited.has(canonical(target))) continue;
      visited.add(canonical(target));
      queue.push({ absPath: target, dirAbs: parentDir(target), facts });
    }
  }
  return found;
}

// Whether an import brings in only constants that run no code, such as a query key a
// command invalidates: reading one reaches none of the calls of the file declaring it.
function readsOnlyConstants(names: string[], facts: FileFacts): boolean {
  const constants = facts.callFreeConstants ?? [];
  return names.length > 0 && !names.includes("*") && names.every(name => constants.includes(name));
}

// Every file reached from the layout entries: the layout files themselves and
// every file reached through the shared source root, as far as calls are
// followed for routes: a layout reaches the frame helpers and shell blocks it
// renders and the use-case modules those read. Route folders and shared
// packages are never followed from a layout. Files are visited once.
function walkLayoutFiles(entries: RouteEntry[], scope: LayoutScope, context: ReaderContext): VisitedFile[] {
  const found: VisitedFile[] = [];
  const sharedAbs = sharedRootOf(scope.modulesAbs, scope.frameAbs);
  const inScope = (absPath: string): boolean => isWithin(sharedAbs, absPath);
  const visited = new Set<string>();
  const queue: VisitedFile[] = [];
  for (const entry of entries) {
    if (visited.has(canonical(entry.absPath))) continue;
    visited.add(canonical(entry.absPath));
    const facts = readFacts(entry.absPath, kindOf(entry.absPath), context);
    if (facts !== null) queue.push({ absPath: entry.absPath, dirAbs: entry.dirAbs, facts });
  }
  while (queue.length > 0) {
    const current = queue.shift();
    if (current === undefined) break;
    found.push(current);
    for (const specifier of current.facts.imports) {
      const target = resolveImportCached(specifier, current.dirAbs, scope.aliases, context);
      if (target === null || visited.has(canonical(target)) || !inScope(target)) continue;
      const facts = readFacts(target, kindOf(target), context);
      const names = ownEntry(current.facts.namedImports, specifier);
      if (facts === null || (names !== undefined && readsOnlyConstants(names, facts))) continue;
      visited.add(canonical(target));
      queue.push({ absPath: target, dirAbs: parentDir(target), facts });
    }
  }
  return found;
}

interface BindingLookup {
  operations: Map<string, string>;
  aliases: Record<string, string>;
  context: ReaderContext;
}

// Whether a specifier is an exact bare package name with no path below
// it, such as "@scope/api" or "api": the one bare form that names a
// package rather than a file inside one.
function isExactPackageSpecifier(specifier: string): boolean {
  if (specifier.startsWith("./") || specifier.startsWith("../") || specifier.startsWith("/") || specifier.startsWith("#")) return false;
  return splitPackageSpecifier(specifier).sub === "";
}

// The operation an exact bare package import binds to when no file for it
// resolves on disk: the collected generated client is this frontend's API
// client, so the imported name binds by its exported name there. A stale
// or subpath specifier never matches by its text alone.
function unresolvedPackageOperation(specifier: string, exportedName: string, trailing: string[], operations: Map<string, string>): string | undefined {
  if (!isExactPackageSpecifier(specifier)) return undefined;
  if (exportedName === "*" || exportedName === "default") {
    const first = trailing[0];
    return trailing.length === 1 && first !== undefined ? operations.get(operationKey(first)) : undefined;
  }
  if (trailing.length > 0) return undefined;
  return operations.get(operationKey(exportedName));
}

// The operation an exported name of one target file resolves to,
// followed by any property accesses on that export (`trailing`): the
// operation it names when the file is a generated client file, following
// named re-exports, namespace re-exports (`export * as api from ...`),
// local export lists and directly exported forwarding constants
// (`export const alias = listExpenses` or `= api.listExpenses`) backed by
// an imported binding, and `export * from` barrels until a generated file
// is reached. A namespace export takes the first trailing property as
// the operation name; any other export takes no trailing property. An
// import whose specifier resolves to no file on disk resolves to
// nothing, except an exact bare package name, which binds to the
// collected generated client by its exported name: a stale or subpath
// specifier never matches by its text alone. Any other
// file declares a wrapper of its own, so the name resolves to nothing
// here; the wrapper's own call of the generated symbol is collected from
// the wrapper file itself. The seen set breaks re-export cycles.
function exportedOperationOf(fileAbs: string, exportedName: string, trailing: string[], lookup: BindingLookup, seen: Set<string>): string | undefined {
  const key = `${canonical(fileAbs)}\n${exportedName}\n${trailing.join(".")}`;
  if (seen.has(key)) return undefined;
  seen.add(key);
  if (/\.gen\.ts$/.test(baseName(fileAbs))) {
    if (exportedName === "*" || exportedName === "default") {
      const first = trailing[0];
      return trailing.length === 1 && first !== undefined ? lookup.operations.get(operationKey(first)) : undefined;
    }
    if (trailing.length > 0) return undefined;
    return lookup.operations.get(operationKey(exportedName));
  }
  const facts = readFacts(fileAbs, kindOf(fileAbs), lookup.context);
  if (facts === null) return undefined;
  const dirAbs = parentDir(fileAbs);
  if (exportedName === "*" || exportedName === "default") {
    const first = trailing[0];
    return first === undefined ? undefined : exportedOperationOf(fileAbs, first, trailing.slice(1), lookup, seen);
  }
  const reexported = ownEntry(facts.reexportBindings, exportedName);
  if (reexported !== undefined) {
    const target = resolveImportCached(reexported.specifier, dirAbs, lookup.aliases, lookup.context);
    if (target === null) return unresolvedPackageOperation(reexported.specifier, reexported.sourceName, trailing, lookup.operations);
    return exportedOperationOf(target, reexported.sourceName, trailing, lookup, seen);
  }
  const pureReexport = ownEntry(facts.reexports, exportedName);
  if (pureReexport !== undefined) {
    const target = resolveImportCached(pureReexport, dirAbs, lookup.aliases, lookup.context);
    if (target === null) return unresolvedPackageOperation(pureReexport, exportedName, trailing, lookup.operations);
    return exportedOperationOf(target, exportedName, trailing, lookup, seen);
  }
  const local = ownEntry(facts.localExports, exportedName);
  if (local !== undefined) {
    let localName = local;
    let effective = trailing;
    const localAliases = facts.localAliases ?? {};
    for (let hops = 0; hops < 16; hops++) {
      const alias = ownEntry(localAliases, localName);
      if (alias === undefined) break;
      effective = [...alias.properties, ...effective];
      localName = alias.root;
    }
    const binding = ownEntry(facts.bindings, localName);
    if (binding === undefined) return undefined;
    const target = resolveImportCached(binding.specifier, dirAbs, lookup.aliases, lookup.context);
    if (target === null) return unresolvedPackageOperation(binding.specifier, binding.exportedName, effective, lookup.operations);
    return exportedOperationOf(target, binding.exportedName, effective, lookup, seen);
  }
  for (const specifier of facts.reexportStars ?? []) {
    const target = resolveImportCached(specifier, dirAbs, lookup.aliases, lookup.context);
    if (target === null) continue;
    const operation = exportedOperationOf(target, exportedName, trailing, lookup, seen);
    if (operation !== undefined) return operation;
  }
  return undefined;
}

// The operation one call site of one file resolves to through that file's
// import bindings: the root identifier follows top-level local aliases to
// the imported symbol behind it, and the properties below the root are
// trailing accesses on the imported symbol, which the target file
// resolves (a namespace takes its first property as the operation name).
// A site with no recorded root, or whose root binds to no import, binds
// to no generated export and resolves to nothing: a same-named local
// function is never an operation call. An import whose specifier
// resolves to no file on disk likewise resolves to nothing, except an
// exact bare package name, which binds by its exported name as above.
function siteOperation(site: CallSite, facts: FileFacts, dirAbs: string, lookup: BindingLookup): string | undefined {
  const recordedRoot = site.root as string | undefined;
  if (recordedRoot === undefined) return undefined;
  const bindings = facts.bindings ?? {};
  const localAliases = facts.localAliases ?? {};
  let root = recordedRoot;
  let properties = site.properties ?? [];
  let binding = ownEntry(bindings, root);
  let hops = 0;
  while (binding === undefined && hops < 16) {
    const alias = ownEntry(localAliases, root);
    if (alias === undefined) break;
    properties = [...alias.properties, ...properties];
    root = alias.root;
    binding = ownEntry(bindings, root);
    hops++;
  }
  if (binding === undefined) return undefined;
  const target = resolveImportCached(binding.specifier, dirAbs, lookup.aliases, lookup.context);
  if (target === null) return unresolvedPackageOperation(binding.specifier, binding.exportedName, properties, lookup.operations);
  return exportedOperationOf(target, binding.exportedName, properties, lookup, new Set<string>());
}

// Every operation call reached from the given files, in file and line
// order, each resolved through its own file's import bindings.
function matchedCalls(files: VisitedFile[], scope: { operations: Map<string, string>; aliases: Record<string, string> }, context: ReaderContext, fromLayout: boolean): CallFacts[] {
  const lookup: BindingLookup = { operations: scope.operations, aliases: scope.aliases, context };
  const calls: CallFacts[] = [];
  for (const current of files) {
    const rel = relativeTo(context.root, current.absPath) ?? toPosix(current.absPath);
    for (const site of current.facts.calls) {
      const operation = siteOperation(site, current.facts, current.dirAbs, lookup);
      if (operation !== undefined && operation !== "") {
        calls.push({ operation, file: rel, line: site.line, fromLayout });
      }
    }
  }
  calls.sort((a, b) => (a.file < b.file ? -1 : a.file > b.file ? 1 : a.line - b.line));
  return calls;
}

// Every operation call reached from the layout entries, in file and line
// order. A call names its operation through the generated client map and is
// marked as reached through a layout.
export function collectLayoutCalls(entries: RouteEntry[], scope: LayoutScope, context: ReaderContext): CallFacts[] {
  return matchedCalls(walkLayoutFiles(entries, scope, context), scope, context, true);
}

// Every screen link reached from the layout entries, in file and line
// order. The CLI matches each pattern against the screen records and counts
// the linked screens' offers as reached. Each link is marked as reached
// through a layout.
export function collectLayoutLinks(entries: RouteEntry[], scope: LayoutScope, context: ReaderContext): LinkFacts[] {
  const links: LinkFacts[] = [];
  for (const current of walkLayoutFiles(entries, scope, context)) {
    const rel = relativeTo(context.root, current.absPath) ?? toPosix(current.absPath);
    for (const site of current.facts.links) {
      links.push({ pattern: site.pattern, file: rel, line: site.line, fromLayout: true });
    }
  }
  links.sort((a, b) => (a.file < b.file ? -1 : a.file > b.file ? 1 : a.line - b.line));
  return links;
}

// Every full-page navigation reached from the layout entries, in file and
// line order. The CLI matches each path against the discovered endpoint
// routes and counts a match as a call of that endpoint's operation. Each
// navigation is marked as reached through a layout.
export function collectLayoutNavigations(entries: RouteEntry[], scope: LayoutScope, context: ReaderContext): NavigationFacts[] {
  const navigations: NavigationFacts[] = [];
  for (const current of walkLayoutFiles(entries, scope, context)) {
    const rel = relativeTo(context.root, current.absPath) ?? toPosix(current.absPath);
    for (const site of current.facts.navigations) {
      navigations.push({ path: site.path, file: rel, line: site.line, fromLayout: true });
    }
  }
  navigations.sort((a, b) => (a.file < b.file ? -1 : a.file > b.file ? 1 : a.line - b.line));
  return navigations;
}

// Every operation call reached from the route entries, in file and line
// order. A call names its operation through the generated client map and is
// marked as reached through the route's own files.
export function collectRouteCalls(entries: RouteEntry[], scope: CallScope, context: ReaderContext): CallFacts[] {
  return matchedCalls(walkRouteFiles(entries, scope, context), scope, context, false);
}

// Every screen link reached from the route entries, in file and line
// order. The CLI matches each pattern against the screen records and counts
// the linked screens' offers as reached. Each link is marked as reached
// through the route's own files.
export function collectRouteLinks(entries: RouteEntry[], scope: CallScope, context: ReaderContext): LinkFacts[] {
  const links: LinkFacts[] = [];
  for (const current of walkRouteFiles(entries, scope, context)) {
    const rel = relativeTo(context.root, current.absPath) ?? toPosix(current.absPath);
    for (const site of current.facts.links) {
      links.push({ pattern: site.pattern, file: rel, line: site.line, fromLayout: false });
    }
  }
  links.sort((a, b) => (a.file < b.file ? -1 : a.file > b.file ? 1 : a.line - b.line));
  return links;
}

// Every full-page navigation reached from the route entries, in file and
// line order. The CLI matches each path against the discovered endpoint
// routes and counts a match as a call of that endpoint's operation. Each
// navigation is marked as reached through the route's own files.
export function collectRouteNavigations(entries: RouteEntry[], scope: CallScope, context: ReaderContext): NavigationFacts[] {
  const navigations: NavigationFacts[] = [];
  for (const current of walkRouteFiles(entries, scope, context)) {
    const rel = relativeTo(context.root, current.absPath) ?? toPosix(current.absPath);
    for (const site of current.facts.navigations) {
      navigations.push({ path: site.path, file: rel, line: site.line, fromLayout: false });
    }
  }
  navigations.sort((a, b) => (a.file < b.file ? -1 : a.file > b.file ? 1 : a.line - b.line));
  return navigations;
}
