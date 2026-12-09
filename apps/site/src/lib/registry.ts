// The Block Registry the site publishes: registry/registry.json and the
// files each item names, read from the repository root at build time. The
// endpoints under pages/[version]/r/ stay thin: they pick a builder here and
// write its JSON, so the per-item shape and the index cannot disagree.
import fs from "node:fs";
import path from "node:path";
import { SITE_ORIGIN } from "./origin.ts";
import { root, version } from "./spec.ts";

/** The schema URL every per-item registry document declares. */
export const registryItemSchema = "https://shadcn-svelte.com/schema/registry-item.json";

/** The schema URL the registry index declares. */
export const registryIndexSchema = "https://shadcn-svelte.com/schema/registry.json";

/** The item name the index route owns, so no item may take it. */
export const registryIndexName = "index";

export interface RegistryFile {
  /** The source path in the repository, such as registry/blocks/DataTable.svelte. */
  path: string;
  type: string;
  /** Where an installer writes the file in a consumer project. Absent when the item states none. */
  target?: string;
}

export interface RegistryItem {
  name: string;
  type: string;
  title: string;
  description: string;
  dependencies?: string[];
  registryDependencies?: string[];
  files: RegistryFile[];
}

export interface Registry {
  name: string;
  homepage?: string;
  items: RegistryItem[];
}

export interface RegistryFileWithContent extends RegistryFile {
  content: string;
}

/** One per-item registry document, with every file content inlined. */
export interface RegistryItemJson {
  $schema: string;
  name: string;
  type: string;
  title: string;
  description: string;
  dependencies: string[];
  registryDependencies: string[];
  files: RegistryFileWithContent[];
}

/** One line of the registry index: an item and the URL of its document. */
export interface RegistryIndexEntry {
  name: string;
  type: string;
  title: string;
  description: string;
  url: string;
}

/** The registry index document: every item and its URL under one version. */
export interface RegistryIndexJson {
  $schema: string;
  name: string;
  homepage?: string;
  items: RegistryIndexEntry[];
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function requireString(value: unknown, where: string): string {
  if (typeof value !== "string" || value.trim() === "") {
    throw new Error(`registry/registry.json: ${where} must be a non-empty string.`);
  }
  return value;
}

function optionalStringList(value: unknown, where: string): string[] | undefined {
  if (value === undefined) return undefined;
  if (!Array.isArray(value) || value.some((entry) => typeof entry !== "string" || entry.trim() === "")) {
    throw new Error(`registry/registry.json: ${where} must be a list of non-empty strings.`);
  }
  return value;
}

/** An item name becomes one URL segment, so it holds no slash, dot segment or whitespace. */
function requireItemName(value: unknown, where: string): string {
  const name = requireString(value, where);
  if (
    name.toLowerCase() === registryIndexName ||
    name.includes("/") ||
    name.includes("\\") ||
    name.includes("..") ||
    /\s/.test(name)
  ) {
    throw new Error(`registry/registry.json: ${where} "${name}" cannot name a registry item URL.`);
  }
  return name;
}

function parseFile(value: unknown, where: string): RegistryFile {
  if (!isRecord(value)) throw new Error(`registry/registry.json: ${where} must be an object.`);
  const filePath = requireString(value.path, `${where}.path`);
  if (path.posix.isAbsolute(filePath) || /^[a-zA-Z]:[\\/]/.test(filePath)) {
    throw new Error(`registry/registry.json: ${where}.path "${filePath}" must be relative.`);
  }
  const file: RegistryFile = { path: filePath, type: requireString(value.type, `${where}.type`) };
  if (value.target !== undefined) file.target = requireString(value.target, `${where}.target`);
  return file;
}

function parseItem(value: unknown, where: string): RegistryItem {
  if (!isRecord(value)) throw new Error(`registry/registry.json: ${where} must be an object.`);
  if (!Array.isArray(value.files)) throw new Error(`registry/registry.json: ${where}.files must be a list.`);
  const item: RegistryItem = {
    name: requireItemName(value.name, `${where}.name`),
    type: requireString(value.type, `${where}.type`),
    title: requireString(value.title, `${where}.title`),
    description: requireString(value.description, `${where}.description`),
    files: value.files.map((file, index) => parseFile(file, `${where}.files[${index}]`)),
  };
  const dependencies = optionalStringList(value.dependencies, `${where}.dependencies`);
  if (dependencies !== undefined) item.dependencies = dependencies;
  const registryDependencies = optionalStringList(value.registryDependencies, `${where}.registryDependencies`);
  if (registryDependencies !== undefined) item.registryDependencies = registryDependencies;
  return item;
}

/**
 * The parsed registry/registry.json. Every item name is unique, because two
 * items with one name would publish two documents at one URL.
 */
export function parseRegistry(value: unknown): Registry {
  if (!isRecord(value)) throw new Error("registry/registry.json: the registry must be an object.");
  if (!Array.isArray(value.items)) throw new Error("registry/registry.json: items must be a list.");
  const registry: Registry = {
    name: requireString(value.name, "name"),
    items: value.items.map((item, index) => parseItem(item, `items[${index}]`)),
  };
  if (value.homepage !== undefined) registry.homepage = requireString(value.homepage, "homepage");
  const seen = new Set<string>();
  for (const item of registry.items) {
    if (seen.has(item.name)) throw new Error(`registry/registry.json: duplicate item name "${item.name}".`);
    seen.add(item.name);
  }
  return registry;
}

/** The absolute path of one registry file under the repository root. */
export function resolveRegistryFile(filePath: string, rootDir: string = root): string {
  const base = path.resolve(rootDir);
  const resolved = path.resolve(base, filePath);
  if (resolved !== base && !resolved.startsWith(`${base}${path.sep}`)) {
    throw new Error(`registry file "${filePath}" escapes the repository root.`);
  }
  return resolved;
}

/** The text of one registry file, read from the repository root. */
export function readRegistryFile(filePath: string, rootDir: string = root): string {
  return fs.readFileSync(resolveRegistryFile(filePath, rootDir), "utf8");
}

/** The registry/registry.json of the repository root, parsed and checked. */
export function loadRegistry(rootDir: string = root): Registry {
  const file = path.join(rootDir, "registry", "registry.json");
  let raw: string;
  try {
    raw = fs.readFileSync(file, "utf8");
  } catch {
    throw new Error(`The registry file is missing at ${file}.`);
  }
  try {
    return parseRegistry(JSON.parse(raw) as unknown);
  } catch (error) {
    throw error instanceof SyntaxError ? new Error(`registry/registry.json is not valid JSON: ${error.message}`) : error;
  }
}

/** The item with a name, or undefined when the registry holds none. */
export function registryItemByName(registry: Registry, name: string): RegistryItem | undefined {
  return registry.items.find((item) => item.name === name);
}

/** The site URL of one item document: /7.0.0/r/litespec-data-table.json */
export function registryItemUrl(name: string, forVersion: string = version): string {
  return `/${forVersion}/r/${name}.json`;
}

/** The site URL of the registry index: /7.0.0/r/index.json */
export function registryIndexUrl(forVersion: string = version): string {
  return `/${forVersion}/r/${registryIndexName}.json`;
}

/**
 * One registry dependency as an installer resolves it: a dependency that
 * names a Block Registry item becomes the absolute URL of its document for
 * the release, and any other dependency stays unchanged so upstream
 * registry block names and already-qualified URLs pass through as written.
 */
export function resolveRegistryDependency(
  dep: string,
  internalNames: ReadonlySet<string>,
  forVersion: string = version,
): string {
  return internalNames.has(dep) ? `${SITE_ORIGIN}${registryItemUrl(dep, forVersion)}` : dep;
}

/**
 * One item as its published document: the item fields with both dependency
 * lists stated (empty when the item names none) and every file content
 * inlined through the reader.
 */
export function buildRegistryItem(
  item: RegistryItem,
  readContent: (filePath: string) => string,
  options?: { internalNames?: ReadonlySet<string>; forVersion?: string },
): RegistryItemJson {
  const internalNames = options?.internalNames;
  return {
    $schema: registryItemSchema,
    name: item.name,
    type: item.type,
    title: item.title,
    description: item.description,
    dependencies: item.dependencies ?? [],
    registryDependencies: internalNames
      ? (item.registryDependencies ?? []).map((dep) =>
          resolveRegistryDependency(dep, internalNames, options?.forVersion ?? version),
        )
      : (item.registryDependencies ?? []),
    files: item.files.map((file) => ({
      path: file.path,
      type: file.type,
      ...(file.target !== undefined ? { target: file.target } : {}),
      content: readContent(file.path),
    })),
  };
}

/** The published document of one named item from the repository root, or undefined for an unknown name. */
export function loadRegistryItem(
  name: string,
  rootDir: string = root,
  forVersion: string = version,
): RegistryItemJson | undefined {
  const registry = loadRegistry(rootDir);
  const item = registryItemByName(registry, name);
  if (!item) return undefined;
  const internalNames = new Set(registry.items.map((entry) => entry.name));
  return buildRegistryItem(item, (filePath) => readRegistryFile(filePath, rootDir), { internalNames, forVersion });
}

/** The registry index: every item in registry order with the URL of its document. */
export function buildRegistryIndex(registry: Registry, forVersion: string = version): RegistryIndexJson {
  return {
    $schema: registryIndexSchema,
    name: registry.name,
    ...(registry.homepage !== undefined ? { homepage: registry.homepage } : {}),
    items: registry.items.map((item) => ({
      name: item.name,
      type: item.type,
      title: item.title,
      description: item.description,
      url: registryItemUrl(item.name, forVersion),
    })),
  };
}

/** The registry index document of the repository root for one release version. */
export function loadRegistryIndex(rootDir: string = root, forVersion: string = version): RegistryIndexJson {
  return buildRegistryIndex(loadRegistry(rootDir), forVersion);
}
