// Syntax-only parsing for TypeScript sources and Svelte components, plus the
// cached per-file fact extraction the route, module and call readers share.
// Svelte script blocks are fed to the TypeScript parser with their line offset
// kept. Facts hold lines only, never file paths, so cache entries stay valid
// for identical content in any file.

import { parse as parseSvelteComponent } from "svelte/compiler";
import * as ts from "typescript";
import { withCache } from "./cache";
import { readText } from "./files";
import { ReaderContext } from "./protocol";

const parseSvelte = parseSvelteComponent as unknown as (source: string, options: { modern: boolean }) => unknown;

export interface MarkSite {
  values: string[];
  line: number;
}

export interface CallSite {
  // The last name of the chain: the callee identifier, or the property name
  // of a property access.
  name: string;
  line: number;
  // The root identifier of the chain and every property below it, so the
  // caller can tell `listExpenses()` (root listExpenses, no properties) from
  // `api.listExpenses()` (root api, property listExpenses).
  root: string;
  properties: string[];
  // True when the chain is passed as a value inside a call argument, such as
  // `queryFn: listExpenses`, instead of being invoked itself.
  reference: boolean;
}

// One imported symbol: the module specifier it comes from and the name the
// source module exports it as ("*" for a namespace import, "default" for a
// default import).
export interface ImportBinding {
  specifier: string;
  exportedName: string;
}

// One named re-export: the specifier it comes from and the name the source
// module exports it as ("*" for a namespace re-export).
export interface ReexportBinding {
  specifier: string;
  sourceName: string;
}

// A top-level local name assigned straight from another chain, such as
// `const loadAll = listExpenses`: the root identifier and the properties
// below it.
export interface LocalAlias {
  root: string;
  properties: string[];
}

export interface NavigationSite {
  path: string;
  line: number;
}

export interface LinkSite {
  pattern: string;
  line: number;
}

export interface FileFacts {
  marks: MarkSite[];
  // The frontend facet marks of the file: a use-case or screen identifier
  // with its facet, such as use-case/<id>#query or screen/<id>#cell.
  facetMarks: FacetMark[];
  calls: CallSite[];
  imports: string[];
  // The names each import specifier brings in, or ["*"] for a namespace or side-effect import.
  namedImports: Record<string, string[]>;
  // Each named re-export by its exported name and the specifier it comes from,
  // in any file that has one, beside whatever else the file declares. A name
  // the file also declares locally is left out, so it stays local.
  reexports: Record<string, string>;
  // Every imported symbol by its local name, so a call site can be resolved
  // to the file and exported name it binds to instead of matching by name.
  bindings: Record<string, ImportBinding>;
  // Every top-level local name assigned straight from an imported chain.
  localAliases: Record<string, LocalAlias>;
  // Every named re-export by its exported name, in any file, plus the
  // specifiers of `export * from` declarations, so a binding through a
  // barrel file can be followed to its source file.
  reexportBindings: Record<string, ReexportBinding>;
  reexportStars: string[];
  // Each exported name carried by a local export list and the local name
  // behind it, so `import { a } from "..."; export { a as b }` resolves too,
  // plus each directly exported variable name mapped to itself, so
  // `export const alias = a` resolves through its local alias too.
  localExports: Record<string, string>;
  functions: string[];
  // The exported constants whose value runs no code: a query key, a fixed list. Importing only
  // these reaches no call of the file.
  callFreeConstants: string[];
  route: string | null;
  navigations: NavigationSite[];
  links: LinkSite[];
}

export type FileKind = "ts" | "svelte";

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null;
}

export function walk(node: ts.Node, visit: (node: ts.Node) => void): void {
  visit(node);
  ts.forEachChild(node, child => walk(child, visit));
}

export function lineOf(sourceFile: ts.SourceFile, node: ts.Node): number {
  return ts.getLineAndCharacterOfPosition(sourceFile, node.getStart(sourceFile)).line + 1;
}

export function plainText(node: ts.Node): string | null {
  if (ts.isStringLiteral(node) || ts.isNoSubstitutionTemplateLiteral(node)) return node.text;
  return null;
}

function unwrapExpression(node: ts.Expression): ts.Expression {
  let current = node;
  while (
    ts.isAsExpression(current) ||
    ts.isSatisfiesExpression(current) ||
    ts.isParenthesizedExpression(current) ||
    ts.isNonNullExpression(current) ||
    ts.isTypeAssertionExpression(current)
  ) {
    current = current.expression;
  }
  return current;
}

function hasExportModifier(node: ts.Node): boolean {
  const modifiers = ts.canHaveModifiers(node) ? ts.getModifiers(node) : undefined;
  return modifiers !== undefined && modifiers.some(mod => mod.kind === ts.SyntaxKind.ExportKeyword);
}

function hasDefaultModifier(node: ts.Node): boolean {
  const modifiers = ts.canHaveModifiers(node) ? ts.getModifiers(node) : undefined;
  return modifiers !== undefined && modifiers.some(mod => mod.kind === ts.SyntaxKind.DefaultKeyword);
}

// Every static string the implements property of an object literal holds, from
// either a single string or an array of strings.
function implementsValues(initializer: ts.Expression): string[] {
  const unwrapped = unwrapExpression(initializer);
  if (!ts.isObjectLiteralExpression(unwrapped)) return [];
  const values: string[] = [];
  for (const prop of unwrapped.properties) {
    if (!ts.isPropertyAssignment(prop)) continue;
    const key = ts.isIdentifier(prop.name) ? prop.name.text : plainText(prop.name);
    if (key !== "implements") continue;
    const direct = plainText(prop.initializer);
    if (direct !== null) {
      values.push(direct);
      continue;
    }
    const list = unwrapExpression(prop.initializer);
    if (ts.isArrayLiteralExpression(list)) {
      for (const entry of list.elements) {
        const text = plainText(entry);
        if (text !== null) values.push(text);
      }
    }
  }
  return values;
}

// Every exported litespec constant of a file in source order: directly
// exported declarations plus local declarations named through an export list.
export function collectMarks(sourceFile: ts.SourceFile): MarkSite[] {
  const exported = new Set<string>();
  for (const statement of sourceFile.statements) {
    if (ts.isExportDeclaration(statement) && statement.moduleSpecifier === undefined) {
      const clause = statement.exportClause;
      if (clause !== undefined && ts.isNamedExports(clause)) {
        for (const element of clause.elements) {
          if (element.propertyName !== undefined && ts.isIdentifier(element.propertyName)) {
            exported.add(element.propertyName.text);
          } else if (ts.isIdentifier(element.name)) {
            exported.add(element.name.text);
          }
        }
      }
    }
  }
  const marks: MarkSite[] = [];
  for (const statement of sourceFile.statements) {
    if (!ts.isVariableStatement(statement)) continue;
    const direct = hasExportModifier(statement);
    for (const declaration of statement.declarationList.declarations) {
      if (!ts.isIdentifier(declaration.name) || declaration.name.text !== "litespec") continue;
      if (!direct && !exported.has("litespec")) continue;
      if (declaration.initializer === undefined) continue;
      marks.push({ values: implementsValues(declaration.initializer), line: lineOf(sourceFile, statement) });
    }
  }
  return marks;
}

// The facets a frontend slice file carries on a use-case mark: the query,
// mutation, form and refusal-handler parts of the slice.
export const USE_CASE_FACETS = ["query", "mutation", "form", "refusal-handler"] as const;

// The facets a frontend component carries on a screen mark: the route, cell,
// permission-gate and prefetch parts of the screen.
export const SCREEN_FACETS = ["route", "cell", "permission-gate", "prefetch"] as const;

export interface FacetMark {
  id: string;
  facet: string;
  line: number;
}

const FACET_WORD = /^[a-z][a-z0-9-]*$/;

// The bare identifier and facet of one mark value: the text after the last
// number sign when it follows the facet grammar, else the whole value with
// no facet.
export function splitFacetMark(value: string): { id: string; facet: string | null } {
  const at = value.lastIndexOf("#");
  if (at <= 0) return { id: value, facet: null };
  const facet = value.slice(at + 1);
  if (!FACET_WORD.test(facet)) return { id: value, facet: null };
  return { id: value.slice(0, at), facet };
}

// Whether one mark value is a frontend facet mark: a use-case identifier
// under a use-case facet, or a screen identifier under a screen facet.
export function isFrontendFacetMark(value: string): boolean {
  const { id, facet } = splitFacetMark(value);
  if (facet === null) return false;
  if (id.startsWith("use-case/")) return (USE_CASE_FACETS as readonly string[]).includes(facet);
  if (id.startsWith("screen/")) return (SCREEN_FACETS as readonly string[]).includes(facet);
  return false;
}

// Every frontend facet mark of a file in source order, each with its bare
// record identifier, its facet and the line its mark site stands on.
export function collectFrontendFacetMarks(marks: MarkSite[]): FacetMark[] {
  const facets: FacetMark[] = [];
  for (const site of marks) {
    for (const value of site.values) {
      if (!isFrontendFacetMark(value)) continue;
      const { id, facet } = splitFacetMark(value);
      if (facet !== null) facets.push({ id, facet, line: site.line });
    }
  }
  return facets;
}

// The root identifier and property chain below it of an expression such as
// `api.listExpenses` or `api["listExpenses"]`, or null when the expression
// is not rooted at an identifier or a link of the chain is dynamic.
function chainRoot(node: ts.Expression): { root: ts.Identifier; properties: string[] } | null {
  const properties: string[] = [];
  let current = unwrapExpression(node);
  while (ts.isPropertyAccessExpression(current) || ts.isElementAccessExpression(current)) {
    if (ts.isPropertyAccessExpression(current)) {
      if (!ts.isIdentifier(current.name)) return null;
      properties.unshift(current.name.text);
      current = unwrapExpression(current.expression);
    } else {
      const text = plainText(unwrapExpression(current.argumentExpression));
      if (text === null) return null;
      properties.unshift(text);
      current = unwrapExpression(current.expression);
    }
  }
  return ts.isIdentifier(current) ? { root: current, properties } : null;
}

// Every name a binding name declares, following destructuring patterns.
function bindingNamesOf(name: ts.BindingName, into: Set<string>): void {
  if (ts.isIdentifier(name)) {
    into.add(name.text);
    return;
  }
  for (const element of name.elements) {
    if (ts.isOmittedExpression(element)) continue;
    bindingNamesOf(element.name, into);
  }
}

// Every name declared in a function body without crossing into a nested
// function: its parameters and its own declarations shadow an imported name
// of the same spelling inside it.
function declaredNamesIn(body: ts.Node): Set<string> {
  const names = new Set<string>();
  const visit = (node: ts.Node): void => {
    if (ts.isFunctionDeclaration(node) && node.name !== undefined) names.add(node.name.text);
    if (ts.isFunctionLike(node)) return;
    if (ts.isVariableDeclaration(node)) bindingNamesOf(node.name, names);
    if (ts.isClassDeclaration(node) && node.name !== undefined) names.add(node.name.text);
    if (ts.isCatchClause(node) && node.variableDeclaration !== undefined) bindingNamesOf(node.variableDeclaration.name, names);
    ts.forEachChild(node, visit);
  };
  ts.forEachChild(body, visit);
  return names;
}

// Whether an identifier sits in a value position: not a declaration name, a
// property name, a label, an import or export name, or a type name. A
// shorthand property name is also its value, so it counts.
function isValueIdentifier(node: ts.Identifier): boolean {
  const parent = node.parent;
  if (parent === undefined || parent === null) return true;
  const named = parent as { name?: unknown; typeName?: unknown; exprName?: unknown; label?: unknown; propertyName?: unknown };
  if (named.propertyName === node) return false;
  if (named.typeName === node || named.exprName === node) return false;
  if (named.label === node) return false;
  if (named.name === node) return ts.isShorthandPropertyAssignment(parent);
  if (ts.isQualifiedName(parent)) return false;
  return true;
}

interface CallVisit {
  inArguments: boolean;
  suppressChain: boolean;
  shadowed: ReadonlySet<string>;
}

// Every call of a source in source order: a direct call by its root
// identifier and property chain, and every identifier or chain passed as a
// value inside a call argument as a reference site. A chain whose root a
// parameter or local declaration shadows is left out, since it does not
// reach the imported symbol of the same name.
export function collectCalls(sourceFile: ts.SourceFile, lineOffset: number): CallSite[] {
  const calls: CallSite[] = [];
  const push = (node: ts.Node, root: string, properties: string[], reference: boolean): void => {
    const last = properties.length > 0 ? properties[properties.length - 1] : root;
    calls.push({ name: last ?? root, line: lineOf(sourceFile, node) + lineOffset, root, properties, reference });
  };
  const visit = (node: ts.Node, context: CallVisit): void => {
    if (ts.isCallExpression(node)) {
      const chain = chainRoot(node.expression);
      if (chain !== null && !context.shadowed.has(chain.root.text)) {
        push(node, chain.root.text, chain.properties, false);
      }
    } else if ((ts.isPropertyAccessExpression(node) || ts.isElementAccessExpression(node)) && context.inArguments && !context.suppressChain) {
      const chain = chainRoot(node);
      if (chain !== null && !context.shadowed.has(chain.root.text)) {
        push(node, chain.root.text, chain.properties, true);
      }
    } else if (ts.isIdentifier(node) && context.inArguments && !context.suppressChain && isValueIdentifier(node) && !context.shadowed.has(node.text)) {
      push(node, node.text, [], true);
    }
    let childContext = context;
    if (ts.isFunctionLike(node)) {
      const shadowed = new Set(context.shadowed);
      for (const parameter of node.parameters) bindingNamesOf(parameter.name, shadowed);
      if (node.name !== undefined && ts.isIdentifier(node.name)) shadowed.add(node.name.text);
      const body = (node as { body?: ts.Node }).body;
      if (body !== undefined) for (const name of declaredNamesIn(body)) shadowed.add(name);
      childContext = { ...context, shadowed };
    }
    ts.forEachChild(node, child => {
      let next = childContext;
      if (ts.isCallExpression(node)) {
        if (child === node.expression) next = { ...childContext, inArguments: false, suppressChain: true };
        else next = { ...childContext, inArguments: true, suppressChain: false };
      } else if (ts.isPropertyAccessExpression(node) || ts.isElementAccessExpression(node)) {
        if (child === node.expression) next = { ...childContext, suppressChain: true };
      }
      visit(child, next);
    });
  };
  const rootContext: CallVisit = { inArguments: false, suppressChain: false, shadowed: new Set<string>() };
  ts.forEachChild(sourceFile, child => visit(child, rootContext));
  return calls;
}

// Whether a declaration brings in types only: `import type`, `export type`, or an
// import whose every named binding is marked `type`. Such a declaration carries no
// runtime code, so no call is reached through it.
function isTypeOnly(statement: ts.ImportDeclaration | ts.ExportDeclaration): boolean {
  if (ts.isExportDeclaration(statement)) return statement.isTypeOnly;
  const clause = statement.importClause;
  if (clause === undefined) return false;
  if (clause.isTypeOnly) return true;
  if (clause.name !== undefined) return false;
  const bindings = clause.namedBindings;
  return bindings !== undefined
    && ts.isNamedImports(bindings)
    && bindings.elements.length > 0
    && bindings.elements.every(element => element.isTypeOnly);
}

// Every module specifier of the import and re-export declarations that bring in
// runtime code, sorted with duplicates removed.
export function collectImports(sourceFile: ts.SourceFile): string[] {
  const specifiers = new Set<string>();
  for (const statement of sourceFile.statements) {
    if ((ts.isImportDeclaration(statement) || ts.isExportDeclaration(statement)) && !isTypeOnly(statement)) {
      const specifier = statement.moduleSpecifier;
      if (specifier !== undefined) {
        const text = plainText(specifier);
        if (text !== null) specifiers.add(text);
      }
    }
  }
  return [...specifiers].sort();
}

// The names each value import specifier brings in: named and default imports by
// their exported name, ["*"] for a namespace or side-effect import.
export function collectNamedImports(sourceFile: ts.SourceFile): Record<string, string[]> {
  const result: Record<string, string[]> = Object.create(null);
  for (const statement of sourceFile.statements) {
    if (!ts.isImportDeclaration(statement) || isTypeOnly(statement)) continue;
    const specifier = plainText(statement.moduleSpecifier);
    if (specifier === null) continue;
    const names = result[specifier] ?? [];
    const clause = statement.importClause;
    if (clause === undefined || (clause.namedBindings !== undefined && ts.isNamespaceImport(clause.namedBindings))) {
      names.push("*");
    } else {
      if (clause.name !== undefined) names.push("default");
      if (clause.namedBindings !== undefined && ts.isNamedImports(clause.namedBindings)) {
        for (const element of clause.namedBindings.elements) {
          if (!element.isTypeOnly) names.push((element.propertyName ?? element.name).text);
        }
      }
    }
    result[specifier] = names;
  }
  return result;
}

// Every named re-export of a file (`export { a, b as c } from "./x"`), by
// exported name, beside whatever else the file declares: an `export *`, a
// type-only re-export, an import or a local declaration never voids the
// entries of the other statements. A name the file also declares locally,
// or carries through a local export list, stays local and is left out.
export function collectReexports(sourceFile: ts.SourceFile): Record<string, string> {
  const localNames = new Set<string>();
  for (const statement of sourceFile.statements) {
    if (ts.isVariableStatement(statement)) {
      for (const declaration of statement.declarationList.declarations) bindingNamesOf(declaration.name, localNames);
    } else if (
      (ts.isFunctionDeclaration(statement) || ts.isClassDeclaration(statement) || ts.isEnumDeclaration(statement)
        || ts.isInterfaceDeclaration(statement) || ts.isTypeAliasDeclaration(statement))
      && statement.name !== undefined
    ) {
      localNames.add(statement.name.text);
    } else if (ts.isExportDeclaration(statement) && statement.moduleSpecifier === undefined && !statement.isTypeOnly) {
      const clause = statement.exportClause;
      if (clause !== undefined && ts.isNamedExports(clause)) {
        for (const element of clause.elements) {
          if (!element.isTypeOnly) localNames.add(element.name.text);
        }
      }
    }
  }
  const result: Record<string, string> = Object.create(null);
  for (const statement of sourceFile.statements) {
    if (!ts.isExportDeclaration(statement) || statement.moduleSpecifier === undefined || statement.exportClause === undefined || !ts.isNamedExports(statement.exportClause)) {
      continue;
    }
    if (statement.isTypeOnly) continue;
    const specifier = plainText(statement.moduleSpecifier);
    if (specifier === null) continue;
    for (const element of statement.exportClause.elements) {
      if (element.isTypeOnly || localNames.has(element.name.text)) continue;
      result[element.name.text] = specifier;
    }
  }
  return result;
}

// Every imported symbol by its local name: named imports by the exported
// name behind the local alias, a default import as "default", and a
// namespace import as "*". Type-only imports bind no runtime symbol and are
// left out.
export function collectImportBindings(sourceFile: ts.SourceFile): Record<string, ImportBinding> {
  const result: Record<string, ImportBinding> = Object.create(null);
  for (const statement of sourceFile.statements) {
    if (!ts.isImportDeclaration(statement) || isTypeOnly(statement)) continue;
    const specifier = plainText(statement.moduleSpecifier);
    if (specifier === null) continue;
    const clause = statement.importClause;
    if (clause === undefined) continue;
    if (clause.name !== undefined) {
      result[clause.name.text] = { specifier, exportedName: "default" };
    }
    const bindings = clause.namedBindings;
    if (bindings === undefined) continue;
    if (ts.isNamespaceImport(bindings)) {
      result[bindings.name.text] = { specifier, exportedName: "*" };
    } else if (ts.isNamedImports(bindings)) {
      for (const element of bindings.elements) {
        if (element.isTypeOnly) continue;
        result[element.name.text] = { specifier, exportedName: (element.propertyName ?? element.name).text };
      }
    }
  }
  return result;
}

// Every named re-export of any file by its exported name, plus the
// specifiers of `export * from` declarations. A barrel file may re-export
// only some of its names beside its own code, and every one of them still
// resolves to its source module.
export function collectReexportBindings(sourceFile: ts.SourceFile): { named: Record<string, ReexportBinding>; stars: string[] } {
  const named: Record<string, ReexportBinding> = Object.create(null);
  const stars: string[] = [];
  for (const statement of sourceFile.statements) {
    if (!ts.isExportDeclaration(statement) || statement.moduleSpecifier === undefined || statement.isTypeOnly) continue;
    const specifier = plainText(statement.moduleSpecifier);
    if (specifier === null) continue;
    const clause = statement.exportClause;
    if (clause === undefined) {
      stars.push(specifier);
    } else if (ts.isNamespaceExport(clause)) {
      named[clause.name.text] = { specifier, sourceName: "*" };
    } else if (ts.isNamedExports(clause)) {
      for (const element of clause.elements) {
        if (element.isTypeOnly) continue;
        named[element.name.text] = { specifier, sourceName: (element.propertyName ?? element.name).text };
      }
    }
  }
  return { named, stars };
}

// Each exported name carried by a local export list and the local name
// behind it: `export { listExpenses as loadAll }` maps loadAll to the local
// listExpenses, which may itself be an imported binding. A directly
// exported variable maps to itself: `export const loadAll = listExpenses`
// maps loadAll to the local loadAll, whose local alias then leads to the
// imported binding behind it.
export function collectLocalExports(sourceFile: ts.SourceFile): Record<string, string> {
  const result: Record<string, string> = Object.create(null);
  for (const statement of sourceFile.statements) {
    if (ts.isVariableStatement(statement) && hasExportModifier(statement)) {
      for (const declaration of statement.declarationList.declarations) {
        if (ts.isIdentifier(declaration.name)) result[declaration.name.text] = declaration.name.text;
      }
      continue;
    }
    if (!ts.isExportDeclaration(statement) || statement.moduleSpecifier !== undefined || statement.isTypeOnly) continue;
    const clause = statement.exportClause;
    if (clause === undefined || !ts.isNamedExports(clause)) continue;
    for (const element of clause.elements) {
      if (element.isTypeOnly) continue;
      result[element.name.text] = (element.propertyName ?? element.name).text;
    }
  }
  return result;
}

// Every top-level local name assigned straight from an identifier or
// property chain, such as `const loadAll = listExpenses` or
// `const loadAll = api.listExpenses`. Assignments inside functions are not
// aliases of the module: only a top-level name can be forwarded to a
// caller as the imported symbol itself.
export function collectLocalAliases(sourceFile: ts.SourceFile): Record<string, LocalAlias> {
  const result: Record<string, LocalAlias> = Object.create(null);
  for (const statement of sourceFile.statements) {
    if (!ts.isVariableStatement(statement)) continue;
    for (const declaration of statement.declarationList.declarations) {
      if (!ts.isIdentifier(declaration.name) || declaration.initializer === undefined) continue;
      const chain = chainRoot(declaration.initializer);
      if (chain === null || chain.root.text === declaration.name.text) continue;
      result[declaration.name.text] = { root: chain.root.text, properties: chain.properties };
    }
  }
  return result;
}

function isFunctionValue(node: ts.Expression): boolean {
  const unwrapped = unwrapExpression(node);
  return ts.isArrowFunction(unwrapped) || ts.isFunctionExpression(unwrapped);
}

// Every exported constant whose value holds no call and no function: an import of
// only such names reads data, so the walk does not reach the file's calls.
export function collectCallFreeConstants(sourceFile: ts.SourceFile): string[] {
  const names: string[] = [];
  for (const statement of sourceFile.statements) {
    if (!ts.isVariableStatement(statement) || !hasExportModifier(statement)) continue;
    if ((statement.declarationList.flags & ts.NodeFlags.Const) === 0) continue;
    for (const declaration of statement.declarationList.declarations) {
      if (!ts.isIdentifier(declaration.name) || declaration.initializer === undefined) continue;
      let runsCode = false;
      walk(declaration.initializer, node => {
        if (ts.isCallExpression(node) || ts.isNewExpression(node) || ts.isTaggedTemplateExpression(node)
          || ts.isArrowFunction(node) || ts.isFunctionExpression(node) || ts.isClassExpression(node)) {
          runsCode = true;
        }
      });
      if (!runsCode) names.push(declaration.name.text);
    }
  }
  return names.sort();
}

// Every named export of a file that is a function: exported function
// declarations and exported variables holding an arrow or function expression,
// including names carried through a local export list. Default exports and
// re-exports from other files are not named exports of this file.
export function collectExportedFunctions(sourceFile: ts.SourceFile): string[] {
  const names = new Set<string>();
  const locals = new Map<string, boolean>();
  for (const statement of sourceFile.statements) {
    if (ts.isFunctionDeclaration(statement) && statement.name !== undefined && ts.isIdentifier(statement.name)) {
      const name = statement.name.text;
      locals.set(name, true);
      if (hasExportModifier(statement) && !hasDefaultModifier(statement)) names.add(name);
    } else if (ts.isVariableStatement(statement)) {
      for (const declaration of statement.declarationList.declarations) {
        if (!ts.isIdentifier(declaration.name) || declaration.initializer === undefined) continue;
        const isFunction = isFunctionValue(declaration.initializer);
        locals.set(declaration.name.text, isFunction);
        if (isFunction && hasExportModifier(statement)) names.add(declaration.name.text);
      }
    }
  }
  for (const statement of sourceFile.statements) {
    if (!ts.isExportDeclaration(statement) || statement.moduleSpecifier !== undefined) continue;
    const clause = statement.exportClause;
    if (clause === undefined || !ts.isNamedExports(clause)) continue;
    for (const element of clause.elements) {
      const local = element.propertyName !== undefined && ts.isIdentifier(element.propertyName)
        ? element.propertyName.text
        : ts.isIdentifier(element.name)
          ? element.name.text
          : null;
      const exported = ts.isIdentifier(element.name) ? element.name.text : null;
      if (local !== null && exported !== null && exported !== "default" && locals.get(local) === true) {
        names.add(exported);
      }
    }
  }
  return [...names].sort();
}

// The route id a `resolve` call from SvelteKit's paths module holds: the
// first argument when it is a string literal. A call to any other `resolve`,
// or one whose first argument is not a literal, is dynamic and records
// nothing.
function resolveArgument(node: ts.Expression, resolveNames: Set<string>): string | null {
  const unwrapped = unwrapExpression(node);
  if (!ts.isCallExpression(unwrapped)) return null;
  const target = unwrapExpression(unwrapped.expression);
  if (!ts.isIdentifier(target) || !resolveNames.has(target.text)) return null;
  const first = unwrapped.arguments[0];
  if (first === undefined) return null;
  return plainText(first);
}

// A SvelteKit route id as written in code to the navigation path the reader
// reports: the literal up to its first parameter segment, so
// `/books/invoices/[id]` navigates to `/books/invoices`. Anything off the
// root is never a navigation.
function routeIdNavigationPath(routeId: string): string | null {
  if (!routeId.startsWith("/")) return null;
  const kept: string[] = [];
  for (const segment of routeId.split("/")) {
    if (segment.startsWith("[")) break;
    kept.push(segment);
  }
  const path = kept.join("/");
  return path.startsWith("/") ? path : null;
}

// A SvelteKit route id as written in code to the link pattern the reader
// reports: every parameter segment, including `[...rest]` and
// `[[optional]]`, becomes `*`, so `/books/invoices/[id]` links
// `/books/invoices/*`. Anything off the root is never a link.
function routeIdLinkPattern(routeId: string): string | null {
  if (!routeId.startsWith("/")) return null;
  return routeId.split("/").map(segment => (segment.startsWith("[") ? "*" : segment)).join("/");
}

// The literal path a navigation target holds: the route id a `resolve` call
// from SvelteKit's paths module stands for, a string literal or
// no-substitution template as written, or the literal head of a template
// with substitutions. Anything else is dynamic and never a navigation.
function navigationPath(node: ts.Expression, resolveNames: Set<string>): string | null {
  const resolved = resolveArgument(node, resolveNames);
  if (resolved !== null) return routeIdNavigationPath(resolved);
  const unwrapped = unwrapExpression(node);
  if (ts.isStringLiteral(unwrapped) || ts.isNoSubstitutionTemplateLiteral(unwrapped)) return unwrapped.text;
  if (ts.isTemplateExpression(unwrapped)) return unwrapped.head.text;
  return null;
}

// Whether the target is a navigation path: a literal path from the root.
function isNavigationPath(value: string | null): value is string {
  return value !== null && value.startsWith("/");
}

// The full pattern a link target holds: the route id a `resolve` call from
// SvelteKit's paths module stands for with each parameter segment replaced
// by `*`, a string literal as written, or a template literal with each
// substitution replaced by `*`. Anything else is dynamic and never a link.
function linkPattern(node: ts.Expression, resolveNames: Set<string>): string | null {
  const resolved = resolveArgument(node, resolveNames);
  if (resolved !== null) return routeIdLinkPattern(resolved);
  const unwrapped = unwrapExpression(node);
  if (ts.isStringLiteral(unwrapped) || ts.isNoSubstitutionTemplateLiteral(unwrapped)) return unwrapped.text;
  if (ts.isTemplateExpression(unwrapped)) {
    let pattern = unwrapped.head.text;
    for (const span of unwrapped.templateSpans) {
      pattern += `*${span.literal.text}`;
    }
    return pattern;
  }
  return null;
}

// The prefix of a screen id: a link written through a generated contract names
// its target screen by id, and a path pattern always starts with a slash, so
// the two never collide in one list of link patterns.
const SCREEN_ID_PREFIX = "screen/";

// The screen id a call through the generated contract's `leadsTo` map names:
// `contract.leadsTo["screen/x"](...)`, or `leadsTo["screen/x"](...)` after the
// map is destructured. Any other callee, or a key that is not a literal screen
// id, names no screen.
function leadsToScreenOfCallee(callee: ts.Expression): string | null {
  const target = unwrapExpression(callee);
  if (!ts.isElementAccessExpression(target)) return null;
  const map = unwrapExpression(target.expression);
  const mapName = ts.isPropertyAccessExpression(map) ? map.name.text : ts.isIdentifier(map) ? map.text : null;
  if (mapName !== "leadsTo") return null;
  const key = target.argumentExpression;
  if ((ts.isStringLiteral(key) || ts.isNoSubstitutionTemplateLiteral(key)) && key.text.startsWith(SCREEN_ID_PREFIX)) return key.text;
  return null;
}

// Whether the target is a link pattern: a full path from the root.
function isLinkPattern(value: string | null): value is string {
  return value !== null && value.startsWith("/");
}

// Whether the expression names the document location: `location` or a
// member expression ending in `.location`, such as `window.location`.
function isLocationTarget(node: ts.Expression): boolean {
  const unwrapped = unwrapExpression(node);
  if (ts.isIdentifier(unwrapped)) return unwrapped.text === "location";
  if (ts.isPropertyAccessExpression(unwrapped)) return unwrapped.name.text === "location";
  return false;
}

// Every local name the file imports as `goto` from SvelteKit's navigation
// module, through a named import with or without an alias.
export function collectGotoNames(sourceFile: ts.SourceFile): Set<string> {
  const names = new Set<string>();
  for (const statement of sourceFile.statements) {
    if (!ts.isImportDeclaration(statement)) continue;
    if (!ts.isStringLiteral(statement.moduleSpecifier) || statement.moduleSpecifier.text !== "$app/navigation") continue;
    const bindings = statement.importClause?.namedBindings;
    if (bindings === undefined || !ts.isNamedImports(bindings)) continue;
    for (const element of bindings.elements) {
      const imported = element.propertyName !== undefined ? element.propertyName.text : element.name.text;
      if (imported === "goto") names.add(element.name.text);
    }
  }
  return names;
}

// Every local name the file imports as `resolve` from SvelteKit's paths
// module, through a named import with or without an alias.
export function collectResolveNames(sourceFile: ts.SourceFile): Set<string> {
  const names = new Set<string>();
  for (const statement of sourceFile.statements) {
    if (!ts.isImportDeclaration(statement)) continue;
    if (!ts.isStringLiteral(statement.moduleSpecifier) || statement.moduleSpecifier.text !== "$app/paths") continue;
    const bindings = statement.importClause?.namedBindings;
    if (bindings === undefined || !ts.isNamedImports(bindings)) continue;
    for (const element of bindings.elements) {
      const imported = element.propertyName !== undefined ? element.propertyName.text : element.name.text;
      if (imported === "resolve") names.add(element.name.text);
    }
  }
  return names;
}

// Every full-page navigation of a source in source order: an assignment to the
// location itself or to a location `href`, a `location.assign` or
// `location.replace` call, a call to a `goto` imported from SvelteKit's
// navigation module, or the route id such a call wraps in a `resolve`
// imported from SvelteKit's paths module. Only literal paths count; anything
// dynamic is never a navigation.
export function collectNavigations(sourceFile: ts.SourceFile, lineOffset: number, gotoNames: Set<string>, resolveNames: Set<string>): NavigationSite[] {
  const navigations: NavigationSite[] = [];
  const push = (target: ts.Expression | null, node: ts.Node): void => {
    if (target === null) return;
    const path = navigationPath(target, resolveNames);
    if (isNavigationPath(path)) navigations.push({ path, line: lineOf(sourceFile, node) + lineOffset });
  };
  walk(sourceFile, node => {
    if (ts.isBinaryExpression(node) && node.operatorToken.kind === ts.SyntaxKind.EqualsToken) {
      const left = unwrapExpression(node.left);
      if (isLocationTarget(left)
        || (ts.isPropertyAccessExpression(left) && left.name.text === "href" && isLocationTarget(left.expression))) {
        push(node.right, node);
      }
      return;
    }
    if (ts.isCallExpression(node)) {
      const target = unwrapExpression(node.expression);
      if (ts.isPropertyAccessExpression(target)
        && (target.name.text === "assign" || target.name.text === "replace")
        && isLocationTarget(target.expression)) {
        const first = node.arguments[0];
        push(first ?? null, node);
        return;
      }
      if (ts.isIdentifier(target) && gotoNames.has(target.text)) {
        const first = node.arguments[0];
        push(first ?? null, node);
      }
      return;
    }
  });
  return navigations;
}

// Every screen link of a source in source order: the same sites the
// navigation reader finds, with each template substitution replaced by `*`
// and each `resolve` route id parameter segment replaced by `*`, so a
// parameterised target still names its screen. An `href` entry of an object
// literal links too, as it does in markup, so a list of commands held in a
// route script links each command's target.
export function collectLinks(sourceFile: ts.SourceFile, lineOffset: number, gotoNames: Set<string>, resolveNames: Set<string>): LinkSite[] {
  const links: LinkSite[] = [];
  const push = (target: ts.Expression | null, node: ts.Node): void => {
    if (target === null) return;
    const pattern = linkPattern(target, resolveNames);
    if (isLinkPattern(pattern)) links.push({ pattern, line: lineOf(sourceFile, node) + lineOffset });
  };
  walk(sourceFile, node => {
    if (ts.isPropertyAssignment(node)
      && (ts.isIdentifier(node.name) || ts.isStringLiteral(node.name))
      && node.name.text === "href") {
      push(node.initializer, node);
      return;
    }
    if (ts.isBinaryExpression(node) && node.operatorToken.kind === ts.SyntaxKind.EqualsToken) {
      const left = unwrapExpression(node.left);
      if (isLocationTarget(left)
        || (ts.isPropertyAccessExpression(left) && left.name.text === "href" && isLocationTarget(left.expression))) {
        push(node.right, node);
      }
      return;
    }
    if (ts.isCallExpression(node)) {
      const screen = leadsToScreenOfCallee(node.expression);
      if (screen !== null) links.push({ pattern: screen, line: lineOf(sourceFile, node) + lineOffset });
      const target = unwrapExpression(node.expression);
      if (ts.isPropertyAccessExpression(target)
        && (target.name.text === "assign" || target.name.text === "replace")
        && isLocationTarget(target.expression)) {
        const first = node.arguments[0];
        push(first ?? null, node);
        return;
      }
      if (ts.isIdentifier(target) && gotoNames.has(target.text)) {
        const first = node.arguments[0];
        push(first ?? null, node);
      }
      return;
    }
  });
  return links;
}

export function parseTypeScript(fileName: string, text: string): ts.SourceFile | null {
  try {
    const sourceFile = ts.createSourceFile(fileName, text, ts.ScriptTarget.Latest, true);
    return (sourceFile as unknown as { parseDiagnostics: readonly ts.Diagnostic[] }).parseDiagnostics.length === 0 ? sourceFile : null;
  } catch {
    return null;
  }
}

export interface SvelteScript {
  content: string;
  startLine: number;
  context: "module" | "instance";
}

// The module and instance scripts of a component with their content and the
// 1-based line each content starts on, plus the markup fragment for the
// anchor and form reader. A component that fails to parse yields ok false;
// the error text is left out so diagnostics stay deterministic.
export function parseSvelteScripts(text: string): { ok: boolean; scripts: SvelteScript[]; fragment: unknown } {
  let ast: unknown;
  try {
    ast = parseSvelte(text, { modern: true });
  } catch {
    return { ok: false, scripts: [], fragment: null };
  }
  if (!isRecord(ast)) return { ok: false, scripts: [], fragment: null };
  const scripts: SvelteScript[] = [];
  for (const key of ["module", "instance"] as const) {
    const node = ast[key];
    if (!isRecord(node)) continue;
    const content = node["content"];
    if (!isRecord(content)) continue;
    const start = content["start"];
    const end = content["end"];
    if (typeof start !== "number" || typeof end !== "number") continue;
    if (!(start >= 0 && end >= start && end <= text.length)) continue;
    let startLine = 1;
    for (let i = 0; i < start; i++) {
      if (text.charCodeAt(i) === 10) startLine++;
    }
    scripts.push({ content: text.slice(start, end), startLine, context: key });
  }
  return { ok: true, scripts, fragment: ast["fragment"] ?? null };
}

// The 1-based line of an offset in the text.
function lineOfOffset(text: string, offset: number): number {
  let line = 1;
  const end = Math.min(offset, text.length);
  for (let i = 0; i < end; i++) {
    if (text.charCodeAt(i) === 10) line++;
  }
  return line;
}

// The path an expression tag holds: a string literal or the literal head of
// a template literal. Anything else is dynamic and never a navigation.
function expressionTagPath(expression: unknown): string | null {
  if (!isRecord(expression)) return null;
  const value = expression["value"];
  if (expression["type"] === "Literal" && typeof value === "string") {
    return value;
  }
  const quasis = expression["quasis"];
  if (expression["type"] === "TemplateLiteral" && Array.isArray(quasis) && quasis.length > 0) {
    const first = quasis[0];
    if (isRecord(first) && isRecord(first["value"])) {
      const cooked = first["value"]["cooked"];
      if (typeof cooked === "string") return cooked;
    }
  }
  return null;
}

// The route id a Svelte `resolve` call from SvelteKit's paths module holds:
// its first argument when it is a string literal. A call to any other
// `resolve`, or one whose first argument is not a literal, is dynamic and
// records nothing.
function svelteResolveArgument(expression: unknown, resolveNames: Set<string>): string | null {
  if (!isRecord(expression) || expression["type"] !== "CallExpression") return null;
  const callee = expression["callee"];
  if (!isRecord(callee) || callee["type"] !== "Identifier" || typeof callee["name"] !== "string" || !resolveNames.has(callee["name"])) {
    return null;
  }
  const args = expression["arguments"];
  if (!Array.isArray(args) || args.length === 0) return null;
  const first = args[0];
  if (!isRecord(first)) return null;
  if (first["type"] === "Literal" && typeof first["value"] === "string") return first["value"];
  if (first["type"] === "TemplateLiteral" && Array.isArray(first["expressions"]) && first["expressions"].length === 0 && Array.isArray(first["quasis"]) && first["quasis"].length > 0) {
    const quasi = first["quasis"][0];
    if (isRecord(quasi) && isRecord(quasi["value"]) && typeof quasi["value"]["cooked"] === "string") {
      return quasi["value"]["cooked"];
    }
  }
  return null;
}

// The leading static text of a Svelte attribute value: the route id a
// `resolve` call from SvelteKit's paths module stands for up to its first
// parameter segment, the Text data before any expression, or the literal the
// single expression holds. A lone value in braces arrives unwrapped, so it
// reads like the first entry of a list. A value starting with a dynamic
// expression is never a navigation.
function svelteAttributePath(value: unknown, resolveNames: Set<string>): string | null {
  const first = Array.isArray(value) ? value[0] : value;
  if (first === undefined || !isRecord(first)) return null;
  if (first["type"] === "Text") {
    const data = first["data"];
    return typeof data === "string" ? data : null;
  }
  if (first["type"] === "ExpressionTag") {
    const resolved = svelteResolveArgument(first["expression"], resolveNames);
    if (resolved !== null) return routeIdNavigationPath(resolved);
    return expressionTagPath(first["expression"]);
  }
  return null;
}

// The full pattern a Svelte expression holds: the route id a `resolve` call
// from SvelteKit's paths module stands for with each parameter segment
// replaced by `*`, a string literal as written, or a template literal with
// each substitution replaced by `*`. Anything else is dynamic and never a
// link.
function svelteExpressionPattern(expression: unknown, resolveNames: Set<string>): string | null {
  if (!isRecord(expression)) return null;
  const resolved = svelteResolveArgument(expression, resolveNames);
  if (resolved !== null) return routeIdLinkPattern(resolved);
  if (expression["type"] === "Literal" && typeof expression["value"] === "string") {
    return expression["value"];
  }
  const quasis = expression["quasis"];
  if (expression["type"] === "TemplateLiteral" && Array.isArray(quasis)) {
    const parts: string[] = [];
    for (const quasi of quasis) {
      if (isRecord(quasi) && isRecord(quasi["value"])) {
        const cooked = quasi["value"]["cooked"];
        if (typeof cooked === "string") {
          parts.push(cooked);
          continue;
        }
        const raw = quasi["value"]["raw"];
        if (typeof raw === "string") {
          parts.push(raw);
          continue;
        }
      }
      parts.push("");
    }
    return parts.join("*");
  }
  return null;
}

// The full pattern a Svelte attribute value holds: Text parts as written
// with each expression replaced by `*`, the route id a `resolve` call from
// SvelteKit's paths module stands for, or the literal a lone expression
// holds. A lone dynamic expression is never a link.
function svelteAttributeLinkPattern(value: unknown, resolveNames: Set<string>): string | null {
  if (Array.isArray(value)) {
    let pattern = "";
    let hasContent = false;
    for (const entry of value) {
      if (!isRecord(entry)) continue;
      if (entry["type"] === "Text" && typeof entry["data"] === "string") {
        pattern += entry["data"];
        hasContent = true;
      } else if (entry["type"] === "ExpressionTag") {
        const held = svelteExpressionPattern(entry["expression"], resolveNames);
        pattern += held !== null ? held : "*";
        hasContent = true;
      }
    }
    return hasContent ? pattern : null;
  }
  if (!isRecord(value)) return null;
  if (value["type"] === "ExpressionTag") return svelteExpressionPattern(value["expression"], resolveNames);
  return null;
}

// Every `href` property of an object literal inside a Svelte expression:
// each `{ href: "/path" }` or `{ href: `/path/${value}` }` at any depth,
// such as a page type `primary` or `commands` entry. Only literal patterns
// from the root count.
function collectSvelteObjectHrefPatterns(expression: unknown, found: { pattern: string; start: number }[], resolveNames: Set<string>): void {
  if (Array.isArray(expression)) {
    for (const entry of expression) collectSvelteObjectHrefPatterns(entry, found, resolveNames);
    return;
  }
  if (!isRecord(expression)) return;
  if (expression["type"] === "Property") {
    const key = expression["key"];
    const keyName = isRecord(key)
      ? key["type"] === "Identifier" && typeof key["name"] === "string"
        ? key["name"]
        : key["type"] === "Literal" && typeof key["value"] === "string"
          ? key["value"]
          : null
      : null;
    const value = expression["value"];
    if (keyName === "href") {
      const pattern = svelteExpressionPattern(value, resolveNames);
      if (typeof pattern === "string" && pattern.startsWith("/")) {
        const start = expression["start"];
        found.push({ pattern, start: typeof start === "number" ? start : 0 });
      }
    }
    collectSvelteObjectHrefPatterns(value, found, resolveNames);
    return;
  }
  for (const key of Object.keys(expression)) {
    if (key === "parent" || key === "metadata" || key === "loc" || key === "start" || key === "end") continue;
    collectSvelteObjectHrefPatterns(expression[key], found, resolveNames);
  }
}

// Every markup navigation of a Svelte fragment in document order: a literal
// `href` on an anchor or a `Button` component, or `action` on a form. Only
// literal paths, template literals with a literal path prefix, or the route
// id a `resolve` call from SvelteKit's paths module stands for up to its
// first parameter segment count; anything dynamic is never a navigation. The
// walk visits every nested node once, whatever block holds it.
export function collectSvelteMarkupNavigations(fragment: unknown, text: string, resolveNames: Set<string>): NavigationSite[] {
  const navigations: NavigationSite[] = [];
  const seen = new Set<object>();
  const visit = (node: unknown): void => {
    if (Array.isArray(node)) {
      for (const entry of node) visit(entry);
      return;
    }
    if (!isRecord(node) || seen.has(node)) return;
    seen.add(node);
    const isLink = node["type"] === "RegularElement" && (node["name"] === "a" || node["name"] === "form");
    const isButton = node["type"] === "Component" && node["name"] === "Button";
    if (isLink || isButton) {
      const wanted = node["name"] === "form" ? "action" : "href";
      const attributes = node["attributes"];
      if (Array.isArray(attributes)) {
        for (const attribute of attributes) {
          if (!isRecord(attribute) || attribute["type"] !== "Attribute" || attribute["name"] !== wanted) continue;
          const path = svelteAttributePath(attribute["value"], resolveNames);
          if (isNavigationPath(path)) {
            const start = attribute["start"];
            navigations.push({ path, line: typeof start === "number" ? lineOfOffset(text, start) : 1 });
          }
        }
      }
    }
    for (const key of Object.keys(node)) {
      if (key === "parent" || key === "metadata") continue;
      visit(node[key]);
    }
  };
  visit(fragment);
  return navigations;
}

// The screen id a Svelte call expression names through the generated
// contract's `leadsTo` map, read as the TypeScript side reads it.
function svelteLeadsToScreen(node: Record<string, unknown>): string | null {
  if (node["type"] !== "CallExpression") return null;
  const callee = node["callee"];
  if (!isRecord(callee) || callee["type"] !== "MemberExpression" || callee["computed"] !== true) return null;
  const map = callee["object"];
  const mapName = isRecord(map)
    ? map["type"] === "Identifier" && typeof map["name"] === "string"
      ? map["name"]
      : map["type"] === "MemberExpression" && map["computed"] !== true && isRecord(map["property"]) && typeof map["property"]["name"] === "string"
        ? map["property"]["name"]
        : null
    : null;
  if (mapName !== "leadsTo") return null;
  const key = callee["property"];
  if (isRecord(key) && key["type"] === "Literal" && typeof key["value"] === "string" && key["value"].startsWith(SCREEN_ID_PREFIX)) return key["value"];
  return null;
}

// Every screen link of a Svelte fragment in document order: each markup
// navigation above with its full pattern, every `href` property of an
// object literal inside a component attribute expression, and every call
// through the generated contract's `leadsTo` map anywhere in the markup,
// which links by screen id.
export function collectSvelteMarkupLinks(fragment: unknown, text: string, resolveNames: Set<string>): LinkSite[] {
  const links: LinkSite[] = [];
  const seen = new Set<object>();
  const visit = (node: unknown): void => {
    if (Array.isArray(node)) {
      for (const entry of node) visit(entry);
      return;
    }
    if (!isRecord(node) || seen.has(node)) return;
    seen.add(node);
    const screen = svelteLeadsToScreen(node);
    if (screen !== null) {
      const start = node["start"];
      links.push({ pattern: screen, line: typeof start === "number" ? lineOfOffset(text, start) : 1 });
    }
    const isLink = node["type"] === "RegularElement" && (node["name"] === "a" || node["name"] === "form");
    const isButton = node["type"] === "Component" && node["name"] === "Button";
    if (isLink || isButton) {
      const wanted = node["name"] === "form" ? "action" : "href";
      const attributes = node["attributes"];
      if (Array.isArray(attributes)) {
        for (const attribute of attributes) {
          if (!isRecord(attribute) || attribute["type"] !== "Attribute" || attribute["name"] !== wanted) continue;
          const pattern = svelteAttributeLinkPattern(attribute["value"], resolveNames);
          if (isLinkPattern(pattern)) {
            const start = attribute["start"];
            links.push({ pattern, line: typeof start === "number" ? lineOfOffset(text, start) : 1 });
          }
        }
      }
    }
    if (node["type"] === "Component") {
      const attributes = node["attributes"];
      if (Array.isArray(attributes)) {
        for (const attribute of attributes) {
          if (!isRecord(attribute) || attribute["type"] !== "Attribute") continue;
          const value = attribute["value"];
          const expressions: unknown[] = [];
          if (Array.isArray(value)) {
            for (const entry of value) {
              if (isRecord(entry) && entry["type"] === "ExpressionTag") expressions.push(entry["expression"]);
            }
          } else if (isRecord(value) && value["type"] === "ExpressionTag") {
            expressions.push(value["expression"]);
          }
          for (const expression of expressions) {
            const found: { pattern: string; start: number }[] = [];
            collectSvelteObjectHrefPatterns(expression, found, resolveNames);
            for (const site of found) {
              links.push({ pattern: site.pattern, line: lineOfOffset(text, site.start) });
            }
          }
        }
      }
    }
    for (const key of Object.keys(node)) {
      if (key === "parent" || key === "metadata") continue;
      visit(node[key]);
    }
  };
  visit(fragment);
  return links;
}

function extractTypeScript(text: string, fileName: string): FileFacts | null {
  const sourceFile = parseTypeScript(fileName, text);
  if (sourceFile === null) return null;
  const gotoNames = collectGotoNames(sourceFile);
  const resolveNames = collectResolveNames(sourceFile);
  const reexportBindings = collectReexportBindings(sourceFile);
  const marks = collectMarks(sourceFile);
  return {
    marks,
    facetMarks: collectFrontendFacetMarks(marks),
    calls: collectCalls(sourceFile, 0),
    imports: collectImports(sourceFile),
    namedImports: collectNamedImports(sourceFile),
    reexports: collectReexports(sourceFile),
    bindings: collectImportBindings(sourceFile),
    localAliases: collectLocalAliases(sourceFile),
    reexportBindings: reexportBindings.named,
    reexportStars: reexportBindings.stars,
    localExports: collectLocalExports(sourceFile),
    functions: collectExportedFunctions(sourceFile),
    callFreeConstants: collectCallFreeConstants(sourceFile),
    route: null,
    navigations: collectNavigations(sourceFile, 0, gotoNames, resolveNames),
    links: collectLinks(sourceFile, 0, gotoNames, resolveNames),
  };
}

function extractSvelte(text: string): FileFacts | null {
  const parsed = parseSvelteScripts(text);
  if (!parsed.ok) return null;
  const marks: MarkSite[] = [];
  const calls: CallSite[] = [];
  const navigations: NavigationSite[] = [];
  const links: LinkSite[] = [];
  const imports = new Set<string>();
  const namedImports: Record<string, string[]> = Object.create(null);
  const sources: { sourceFile: ts.SourceFile; script: SvelteScript }[] = [];
  for (const script of parsed.scripts) {
    const sourceFile = parseTypeScript("script.ts", script.content);
    if (sourceFile === null) return null;
    sources.push({ sourceFile, script });
  }
  const gotoNames = new Set<string>();
  const resolveNames = new Set<string>();
  const bindings: Record<string, ImportBinding> = Object.create(null);
  const localAliases: Record<string, LocalAlias> = Object.create(null);
  for (const { sourceFile } of sources) {
    for (const name of collectGotoNames(sourceFile)) gotoNames.add(name);
    for (const name of collectResolveNames(sourceFile)) resolveNames.add(name);
    for (const [local, binding] of Object.entries(collectImportBindings(sourceFile))) bindings[local] = binding;
    for (const [local, alias] of Object.entries(collectLocalAliases(sourceFile))) localAliases[local] = alias;
  }
  for (const { sourceFile, script } of sources) {
    if (script.context === "module") {
      for (const site of collectMarks(sourceFile)) {
        marks.push({ values: site.values, line: site.line + script.startLine - 1 });
      }
    }
    for (const site of collectCalls(sourceFile, script.startLine - 1)) calls.push(site);
    for (const site of collectNavigations(sourceFile, script.startLine - 1, gotoNames, resolveNames)) navigations.push(site);
    for (const site of collectLinks(sourceFile, script.startLine - 1, gotoNames, resolveNames)) links.push(site);
    for (const specifier of collectImports(sourceFile)) imports.add(specifier);
    for (const [specifier, names] of Object.entries(collectNamedImports(sourceFile))) {
      namedImports[specifier] = [...(namedImports[specifier] ?? []), ...names];
    }
  }
  for (const site of collectSvelteMarkupNavigations(parsed.fragment, text, resolveNames)) navigations.push(site);
  for (const site of collectSvelteMarkupLinks(parsed.fragment, text, resolveNames)) links.push(site);
  calls.sort((a, b) => a.line - b.line);
  navigations.sort((a, b) => a.line - b.line);
  links.sort((a, b) => a.line - b.line);
  return { marks, facetMarks: collectFrontendFacetMarks(marks), calls, imports: [...imports].sort(), namedImports, reexports: {}, bindings, localAliases, reexportBindings: {}, reexportStars: [], localExports: {}, functions: [], callFreeConstants: [], route: null, navigations, links };
}

// The line of the first mark site of a file, or 1 when the file carries none.
export function firstMarkLine(marks: MarkSite[]): number {
  return marks.length > 0 && marks[0] !== undefined ? marks[0].line : 1;
}

// Every implements value of every mark site in source order.
export function markValues(marks: MarkSite[]): string[] {
  const values: string[] = [];
  for (const site of marks) {
    for (const value of site.values) values.push(value);
  }
  return values;
}

// The cached facts of one file, or null when the file cannot be read or parsed.
// An unparseable file is diagnosed once through the context.
export function readFacts(absPath: string, kind: FileKind, context: ReaderContext): FileFacts | null {
  const memoKey = `${kind}\n${absPath}`;
  if (context.factsCache?.has(memoKey)) {
    return (context.factsCache.get(memoKey) as FileFacts | null) ?? null;
  }
  const text = readText(absPath);
  if (text === null) {
    context.factsCache?.set(memoKey, null);
    return null;
  }
  // The namespace versions the fact shape, so entries written by a reader
  // whose facts lack the binding fields are never served to this one.
  const facts = withCache<FileFacts | null>(context.cacheDir, `${kind}-facts-v4`, text, () =>
    kind === "svelte" ? extractSvelte(text) : extractTypeScript(text, absPath),
  );
  context.factsCache?.set(memoKey, facts);
  if (facts === null) context.diagnose(absPath, kind === "svelte" ? "svelte" : "typescript");
  return facts;
}
