// Cached semantic resolution through one ts.createProgram per frontend root.
// The program is built only when the frontend root holds a tsconfig.json, and
// it is cached for the run keyed by that root, so repeated call sites share
// one checker. Semantic resolution is a fallback beside the syntax-only
// binding reader: a call site the binding reader cannot resolve (a local
// alias inside a function, for example) resolves here through the checker's
// symbol for its root identifier. Every failure returns null and the caller
// keeps the syntax-only result, so a missing or broken configuration never
// changes the fast path outcome.

import * as ts from "typescript";
import { baseName, canonical, isFile, joinPath } from "./files";
import { lineOf, walk } from "./parse";

// The declaration a semantic call resolution found: the generated file and
// exported name behind the callee root, or a namespace import whose first
// property names the export.
export interface SemanticCallBinding {
  declarationFile: string;
  declarationName: string;
  namespaceProperty: string | null;
}

interface SemanticProgram {
  program: ts.Program;
  checker: ts.TypeChecker;
}

const TS_FILE_PATTERN = /\.(ts|tsx|mts|cts|js|jsx|mjs|cjs)$/;

const programCache = new Map<string, SemanticProgram | null>();

// Drops every cached program. A run reads one frontend tree once, so the
// cache needs no invalidation in production; tests that rewrite a fixture
// tree between cases clear it explicitly.
export function clearSemanticPrograms(): void {
  programCache.clear();
}

// Whether semantic resolution is enabled for a frontend root: it holds a
// tsconfig.json the program can be built from.
export function hasSemanticTsconfig(rootAbs: string): boolean {
  return isFile(joinPath(rootAbs, "tsconfig.json"));
}

function buildProgram(rootAbs: string): SemanticProgram | null {
  const configPath = joinPath(rootAbs, "tsconfig.json");
  if (!isFile(configPath)) return null;
  try {
    const parsed = ts.getParsedCommandLineOfConfigFile(configPath, undefined, {
      ...ts.sys,
      onUnRecoverableConfigFileDiagnostic: () => undefined,
    });
    if (parsed === undefined) return null;
    const rootNames = parsed.fileNames.filter(file => TS_FILE_PATTERN.test(file));
    if (rootNames.length === 0) return null;
    const host = ts.createCompilerHost(parsed.options);
    const program = ts.createProgram({ rootNames, options: parsed.options, host });
    return { program, checker: program.getTypeChecker() };
  } catch {
    return null;
  }
}

// The cached semantic program of a frontend root, built on first use. A root
// without a tsconfig.json, or one whose program cannot be built, caches null
// and stays on the syntax-only path for the rest of the run.
export function getSemanticProgram(rootAbs: string): SemanticProgram | null {
  const key = canonical(rootAbs);
  const cached = programCache.get(key);
  if (cached !== undefined) return cached;
  const built = buildProgram(rootAbs);
  programCache.set(key, built);
  return built;
}

function unwrap(node: ts.Expression): ts.Expression {
  let current = node;
  while (ts.isParenthesizedExpression(current)) current = current.expression;
  return current;
}

// The root identifier and property chain below a callee, or null when the
// callee is not rooted at an identifier.
function calleeChain(callee: ts.Expression): { root: ts.Identifier; properties: string[] } | null {
  const properties: string[] = [];
  let current = unwrap(callee);
  while (ts.isPropertyAccessExpression(current)) {
    if (!ts.isIdentifier(current.name)) return null;
    properties.unshift(current.name.text);
    current = unwrap(current.expression);
  }
  if (!ts.isIdentifier(current)) return null;
  return { root: current, properties };
}

function sameProperties(left: string[], right: readonly string[]): boolean {
  return left.length === right.length && left.every((value, index) => value === right[index]);
}

// The declaration behind one identifier through the checker: an alias follows
// to the symbol it names, and a namespace import resolves to its module file
// with the first property as the export name. A local variable alias such as
// `const loadAll = listExpenses` inside a function follows its initializer
// chain to the imported symbol behind it, with the chain properties ahead of
// the call properties.
function bindingOf(checker: ts.TypeChecker, identifier: ts.Identifier, properties: string[]): SemanticCallBinding | null {
  try {
    let symbol = checker.getSymbolAtLocation(identifier);
    if (symbol === undefined) return null;
    let root = identifier;
    let effective = [...properties];
    for (let hop = 0; hop < 8; hop++) {
      const resolved = (symbol.flags & ts.SymbolFlags.Alias) !== 0 ? checker.getAliasedSymbol(symbol) : symbol;
      const declarations = resolved.getDeclarations() ?? [];
      let followed = false;
      for (const declaration of declarations) {
        if (ts.isSourceFile(declaration)) {
          const first = effective[0];
          return {
            declarationFile: declaration.fileName,
            declarationName: "",
            namespaceProperty: first ?? null,
          };
        }
        if (ts.isVariableDeclaration(declaration) && declaration.initializer !== undefined) {
          const chain = calleeChain(declaration.initializer);
          if (chain !== null && chain.root !== root) {
            const next = checker.getSymbolAtLocation(chain.root);
            if (next === undefined) return null;
            effective = [...chain.properties, ...effective];
            symbol = next;
            root = chain.root;
            followed = true;
            break;
          }
        }
        const declared = (declaration as ts.NamedDeclaration).name;
        const name = declared !== undefined && ts.isIdentifier(declared) ? declared.text : null;
        if (name !== null && name !== "") {
          return { declarationFile: declaration.getSourceFile().fileName, declarationName: name, namespaceProperty: null };
        }
      }
      if (!followed) return null;
    }
    return null;
  } catch {
    return null;
  }
}

// One call of a file resolved through the checker, with the property chain
// below its root identifier.
export interface SemanticCallSite {
  line: number;
  properties: string[];
  binding: SemanticCallBinding;
}

// Every call of one file whose root resolves through the checker to a
// declaration in a generated client file. The syntax-only collector
// suppresses a site whose root a local declaration shadows, so a local
// alias inside a function produces no site there; this sweep is what
// recovers those sites in semantic mode. Callers dedupe against their
// syntax-only sites by file, line and operation.
export function semanticCallSitesOf(absPath: string, rootAbs: string): SemanticCallSite[] {
  if (baseName(absPath).endsWith(".svelte")) return [];
  const semantic = getSemanticProgram(rootAbs);
  if (semantic === null) return [];
  try {
    let sourceFile = semantic.program.getSourceFile(absPath);
    if (sourceFile === undefined) {
      const wanted = canonical(absPath);
      sourceFile = semantic.program.getSourceFiles().find(file => canonical(file.fileName) === wanted);
    }
    if (sourceFile === undefined) return [];
    const sites: SemanticCallSite[] = [];
    walk(sourceFile, node => {
      if (!ts.isCallExpression(node)) return;
      const chain = calleeChain(node.expression);
      if (chain === null) return;
      const binding = bindingOf(semantic.checker, chain.root, chain.properties);
      if (binding === null) return;
      if (!/\.gen\.ts$/.test(baseName(binding.declarationFile))) return;
      sites.push({ line: lineOf(sourceFile, node), properties: chain.properties, binding });
    });
    return sites;
  } catch {
    return [];
  }
}

// The semantic binding of the call at one line of one file: the call whose
// root identifier matches, preferring one whose property chain also matches.
// Only a declaration in a generated client file counts, since that is the one
// spelling the operation map reports; anything else resolves to null here
// and the caller keeps its syntax-only result.
export function semanticCallBinding(
  absPath: string,
  line: number,
  root: string,
  properties: readonly string[],
  rootAbs: string,
): SemanticCallBinding | null {
  if (baseName(absPath).endsWith(".svelte")) return null;
  const semantic = getSemanticProgram(rootAbs);
  if (semantic === null) return null;
  try {
    let sourceFile = semantic.program.getSourceFile(absPath);
    if (sourceFile === undefined) {
      const wanted = canonical(absPath);
      sourceFile = semantic.program.getSourceFiles().find(file => canonical(file.fileName) === wanted);
    }
    if (sourceFile === undefined) return null;
    const matches: ts.CallExpression[] = [];
    walk(sourceFile, node => {
      if (!ts.isCallExpression(node)) return;
      if (lineOf(sourceFile, node) !== line) return;
      const chain = calleeChain(node.expression);
      if (chain === null || chain.root.text !== root) return;
      matches.push(node);
    });
    const chosen = matches.find(node => {
      const chain = calleeChain(node.expression);
      return chain !== null && sameProperties(chain.properties, properties);
    }) ?? matches[0];
    if (chosen === undefined) return null;
    const chain = calleeChain(chosen.expression);
    if (chain === null) return null;
    const binding = bindingOf(semantic.checker, chain.root, chain.properties);
    if (binding === null) return null;
    if (!/\.gen\.ts$/.test(baseName(binding.declarationFile))) return null;
    return binding;
  } catch {
    return null;
  }
}
