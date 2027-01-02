// Request and response types of the frontend facts protocol, version 1. Field
// names and shapes follow the protocol exactly; see the corpus request files.

import readerPackage from "../package.json";

export const PROTOCOL_VERSION = 1;
// The reader version is the package version, so a release names one number.
export const READER_VERSION = readerPackage.version;

export interface FrontendRequest {
  name: string;
  platform: string;
  root: string;
  routes: string;
  modules: string;
  frame: string;
  testRoots: string[];
  aliases: Record<string, string>;
  apiClient: string;
}

export interface ReaderRequest {
  protocol: number;
  frontends: FrontendRequest[];
  cache: string | null;
}

export interface ModuleFacts {
  folder: string;
  file: string;
  line: number;
  marks: string[];
}

export interface CallFacts {
  operation: string;
  file: string;
  line: number;
  fromLayout: boolean;
}

export interface NavigationFacts {
  path: string;
  file: string;
  line: number;
  fromLayout: boolean;
}

export interface LinkFacts {
  pattern: string;
  file: string;
  line: number;
  fromLayout: boolean;
}

export interface RouteFacts {
  file: string;
  line: number;
  address: string;
  marks: string[];
  calls: CallFacts[];
  navigations: NavigationFacts[];
  links: LinkFacts[];
}

export interface TestFacts {
  file: string;
  line: number;
  title: string;
  proves: string[];
  flow: string | null;
  gotos: string[];
  codes: string[];
  texts: string[];
}

export interface Diagnostic {
  file: string;
  line: number;
  message: string;
}

export interface VitestTestFacts {
  file: string;
  line: number;
  title: string;
  proves: string[];
  expectations: number;
}

export interface InvalidationFacts {
  file: string;
  line: number;
  command: string;
  invalidates: string[];
}

export interface RefusalSwitchFacts {
  file: string;
  line: number;
  useCase: string;
  handledCodes: string[];
  usesSharedPresenter: boolean;
  // The file's litespec mark values, frontend facet marks included, when the
  // file carries a mark.
  marks?: string[];
  // The refusal-handler facet the file's mark names, or null when it names
  // none. A switch in such a file handles the marked use case directly.
  facet?: string | null;
}

export interface PrefetchFacts {
  file: string;
  line: number;
  query: string;
  hasCatch: boolean;
}

export interface TsConfigFlagsFacts {
  file: string;
  strict: boolean;
  noUncheckedIndexedAccess: boolean;
  noImplicitOverride: boolean;
  noFallthroughCasesInSwitch: boolean;
  verbatimModuleSyntax: boolean;
}

export interface FrontendFacts {
  name: string;
  modules: ModuleFacts[];
  routes: RouteFacts[];
  tests: TestFacts[];
  diagnostics: Diagnostic[];
  vitestTests?: VitestTestFacts[];
  invalidations?: InvalidationFacts[];
  refusalSwitches?: RefusalSwitchFacts[];
  prefetchCatches?: PrefetchFacts[];
  tsconfigFlags?: TsConfigFlagsFacts | null;
}

export interface ReaderResponse {
  protocol: number;
  reader: string;
  typescript: string;
  svelte: string;
  frontends: FrontendFacts[];
}

// Shared run state for one frontend. diagnose records a parse diagnostic for a
// file once; repeated attempts at the same file stay silent.
export interface ReaderContext {
  root: string;
  cacheDir: string | null;
  factsCache?: Map<string, unknown>;
  importCache?: Map<string, string | null>;
  diagnose(absPath: string, kind: "typescript" | "svelte"): void;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null;
}

function asString(value: unknown): string | null {
  return typeof value === "string" ? value : null;
}

function asStringArray(value: unknown): string[] {
  if (!Array.isArray(value)) return [];
  return value.filter((entry): entry is string => typeof entry === "string");
}

function asStringMap(value: unknown): Record<string, string> {
  if (!isRecord(value)) return {};
  const result: Record<string, string> = {};
  for (const key of Object.keys(value)) {
    if (typeof value[key] === "string") result[key] = value[key] as string;
  }
  return result;
}

function readFrontend(value: unknown): FrontendRequest {
  const item = isRecord(value) ? value : {};
  return {
    name: asString(item["name"]) ?? "",
    platform: asString(item["platform"]) ?? "",
    root: asString(item["root"]) ?? "",
    routes: asString(item["routes"]) ?? "",
    modules: asString(item["modules"]) ?? "",
    frame: asString(item["frame"]) ?? "",
    testRoots: asStringArray(item["testRoots"]),
    aliases: asStringMap(item["aliases"]),
    apiClient: asString(item["apiClient"]) ?? "",
  };
}

// Parses and validates a request document. Unknown fields are ignored; a wrong
// protocol version or a missing frontend list fails the run, since no complete
// response can be produced for them.
export function parseRequest(text: string): ReaderRequest {
  const document: unknown = JSON.parse(text);
  if (!isRecord(document)) throw new Error("invalid request: expected a JSON object");
  if (document["protocol"] !== PROTOCOL_VERSION) {
    throw new Error(`unsupported protocol ${String(document["protocol"])}`);
  }
  if (!Array.isArray(document["frontends"])) throw new Error("invalid request: frontends must be an array");
  return {
    protocol: PROTOCOL_VERSION,
    frontends: document["frontends"].map(readFrontend),
    cache: asString(document["cache"]),
  };
}
