// The UI Registry catalog the site publishes: registry/registry.json
// grouped into browsing categories, with the prop and export surface of
// each block extracted from its source files at build time and its source
// files highlighted for the per-block pages. The index page and the
// per-block pages read this module, so names, order, dependencies and
// source content cannot disagree between them.
import { createMarkdownProcessor, type MarkdownRenderer } from "@astrojs/markdown-remark";
import path from "node:path";
import { SITE_ORIGIN } from "./origin.ts";
import { loadRegistry, readRegistryFile, registryItemUrl, type RegistryFileWithContent } from "./registry.ts";
import { pageByFile, pageUrl, root, version } from "./spec.ts";

/** One prop of a Svelte block, or one exported declaration of a block file. */
export interface BlockApiEntry {
  name: string;
  kind: "prop" | "function" | "type" | "const";
  /** The declared TypeScript type, on one line. Empty when the source states none. */
  type: string;
  /** True when a caller must supply the value: no optional mark and no default. */
  required: boolean;
  /** The destructuring default as written, with a bindable default marked as bindable. */
  defaultValue?: string;
  /** The comment above the declaration, or empty when the source states none. */
  description: string;
  /** The file name the entry was read from, such as DataTable.svelte. */
  sourceFile: string;
}

/** One source file of a block, with its content read from the repository. */
export interface BlockCatalogFile {
  path: string;
  fileName: string;
  /** Where an installer writes the file. Empty when the item states none. */
  target: string;
  type: string;
  content: string;
}

/** One standard page a block page links to. */
export interface BlockStandardLink {
  title: string;
  href: string;
  note: string;
}

/** The neighbouring block in catalog order, for previous and next links. */
export interface BlockNeighbor {
  name: string;
  title: string;
  pageUrl: string;
}

/** The Pattern Decision Guide guidance for one block: the guide URL, the choice note, and sibling alternatives. */
export interface BlockWhenToUse {
  patternsUrl: string;
  note: string;
  alternatives: BlockNeighbor[];
}

/** One registry block with its category, URLs, dependencies, files and API surface. */
export interface BlockCatalogEntry {
  name: string;
  title: string;
  description: string;
  type: string;
  categoryId: string;
  categoryLabel: string;
  pageUrl: string;
  jsonUrl: string;
  absoluteJsonUrl: string;
  previewUrl: string;
  /** True for blocks that fill the viewport frame instead of a content column. */
  viewportShaped: boolean;
  npmDependencies: string[];
  /** Other LiteSpec blocks this block depends on, with the page of each one. */
  internalDependencies: BlockNeighbor[];
  /** Upstream shadcn-svelte primitives this block depends on. */
  primitiveDependencies: string[];
  files: BlockCatalogFile[];
  api: BlockApiEntry[];
  standards: BlockStandardLink[];
  /** The When to Use and Alternatives guidance for this block. */
  whenToUse: BlockWhenToUse;
  prev: BlockNeighbor | undefined;
  next: BlockNeighbor | undefined;
}

/** One browsing category of the UI Registry, holding its blocks in order. */
export interface BlockCategory {
  id: string;
  label: string;
  items: BlockCatalogEntry[];
}

/** The full catalog: categories in browsing order, every block, and lookup by name. */
export interface BlockCatalog {
  categories: BlockCategory[];
  items: BlockCatalogEntry[];
  byName: Map<string, BlockCatalogEntry>;
}

/** One source file of a block with its highlighted HTML for the Code tab. */
export interface RenderedBlockFile {
  path: string;
  fileName: string;
  target: string;
  type: string;
  language: string;
  /** The raw source text, for the Copy button of the Code tab. */
  source: string;
  /** The Shiki-highlighted pre element for the source text. */
  html: string;
}

interface BlockCategoryDefinition {
  id: string;
  label: string;
  slugs: string[];
}

// The browsing categories of the UI Registry, in the order the index
// page presents them. Every item of registry/registry.json stands in
// exactly one category; loadBlockCatalog fails when one does not, so a
// new block can never disappear from the catalog without a category.
const categoryDefinitions: BlockCategoryDefinition[] = [
  { id: "application-shells", label: "Application Shells", slugs: ["litespec-shell-sidebar", "litespec-shell-topbar", "litespec-public-shell"] },
  {
    id: "page-layouts",
    label: "Page Layouts",
    slugs: [
      "litespec-page-frame",
      "litespec-list-page",
      "litespec-home-page",
      "litespec-detail-page",
      "litespec-form-page",
      "litespec-wizard-page",
      "litespec-settings-page",
      "litespec-workbench-page",
      "litespec-report-page",
      "litespec-auth-page",
      "litespec-outcome-page",
      "litespec-landing-page",
      "litespec-underline-tabs",
    ],
  },
  {
    id: "layout-primitives",
    label: "Layout Primitives",
    slugs: ["litespec-stack", "litespec-cluster", "litespec-grid", "litespec-split", "litespec-section"],
  },
  {
    id: "data-display",
    label: "Data Display",
    slugs: ["litespec-data-table", "litespec-chart-card", "litespec-metric-strip", "litespec-breakdown-list", "litespec-queue-list", "litespec-empty-state", "litespec-status-badge", "litespec-fact-list", "litespec-money", "litespec-timeline", "litespec-document-viewer", "litespec-capacity-meter", "litespec-calendar-view", "litespec-report-tree", "litespec-time-series-chart", "litespec-funnel-chart", "litespec-sparkline", "litespec-ticket-view"],
  },
  { id: "filters-and-pagination", label: "Filters and Pagination", slugs: ["litespec-table-toolbar"] },
  {
    id: "input-controls",
    label: "Input Controls",
    slugs: ["litespec-combobox", "litespec-multi-select-combobox", "litespec-date-range-picker", "litespec-date-input", "litespec-form-fields", "litespec-money-input", "litespec-line-items-editor", "litespec-file-upload", "litespec-period-picker", "litespec-time-input", "litespec-date-time-input", "litespec-condition-builder", "litespec-permission-matrix", "litespec-check-in-panel"],
  },
  {
    id: "overlays-and-commands",
    label: "Overlays and Commands",
    slugs: ["litespec-confirm-dialog", "litespec-companion-sheet", "litespec-command-palette", "litespec-detail-drawer"],
  },
  {
    id: "workflow-and-feedback",
    label: "Workflow and Feedback",
    slugs: ["litespec-wizard-stepper", "litespec-readiness-checklist", "litespec-attention-chips", "litespec-action-banner-strip", "litespec-error-summary", "litespec-unsaved-changes-guard", "litespec-review-and-confirm", "litespec-reconciliation-matcher", "litespec-import-mapper", "litespec-hold-timer", "litespec-sync-status"],
  },
  {
    id: "headless-library",
    label: "Headless Library",
    slugs: [
      "litespec-table-helpers",
      "litespec-chart-helpers",
      "litespec-template-helpers",
      "litespec-value-format",
      "litespec-combobox-helpers",
      "litespec-date-input-helpers",
      "litespec-layout-flow-helpers",
      "litespec-home-page-helpers",
      "litespec-fact-list-helpers",
      "litespec-layout-helpers",
      "litespec-layout-list-detail-helpers",
      "litespec-overlay-helpers",
      "litespec-shell-helpers",
      "litespec-table-toolbar-helpers",
      "litespec-workflow-helpers",
      "litespec-money-input-helpers",
      "litespec-line-items-helpers",
      "litespec-timeline-helpers",
      "litespec-file-upload-helpers",
      "litespec-document-viewer-helpers",
      "litespec-review-and-confirm-helpers",
      "litespec-permission-matrix-helpers",
      "litespec-capacity-helpers",
      "litespec-period-helpers",
      "litespec-calendar-view-helpers",
      "litespec-condition-helpers",
      "litespec-report-tree-helpers",
      "litespec-import-helpers",
      "litespec-reconciliation-helpers",
      "litespec-chart-recipe-helpers",
      "litespec-date-time-helpers",
      "litespec-report-page-helpers",
      "litespec-hold-timer-helpers",
      "litespec-theme-contrast-helpers",
      "litespec-check-in-helpers",
    ],
  },
];

// The slugs the registry preview gives a fixed viewport frame. This list
// mirrors apps/registry/src/routes/preview/[slug]/+page.svelte.
const viewportShapedSlugs = new Set([
  "litespec-shell-sidebar",
  "litespec-shell-topbar",
  "litespec-auth-page",
  "litespec-companion-sheet",
  "litespec-detail-drawer",
  "litespec-command-palette",
]);

// The standard pages each category links to from a block page. The first
// page of every list is the Svelte UI Package page, which names every
// block and its job.
const UI_PACKAGE_PAGE = "docs/packs/svelte/ui-package.md";
const UI_IA_PAGE = "docs/core/ui-ia.md";
const COMPONENTS_PAGE = "docs/packs/svelte/components.md";
const DATA_PAGE = "docs/packs/svelte/data.md";
const UI_VERIFICATION_PAGE = "docs/core/ui-verification.md";
// The Pattern Decision Guide page, served at /<version>/core/ui-patterns/.
const UI_PATTERNS_PAGE = "docs/core/ui-patterns.md";

const standardNotes: Record<string, string> = {
  [UI_PACKAGE_PAGE]: "Registry block placement and the job each block does.",
  [UI_IA_PAGE]: "Navigation and screen structure rules for pages that use blocks.",
  [COMPONENTS_PAGE]: "Related Svelte component rules.",
  [DATA_PAGE]: "Related rules for data and state in Svelte screens.",
  [UI_VERIFICATION_PAGE]: "Verification rules for rendered screens and blocks.",
};

const categoryStandardPages: Record<string, string[]> = {
  "application-shells": [UI_PACKAGE_PAGE, UI_IA_PAGE],
  "page-layouts": [UI_PACKAGE_PAGE, UI_IA_PAGE],
  "layout-primitives": [UI_PACKAGE_PAGE, UI_IA_PAGE],
  "data-display": [UI_PACKAGE_PAGE, DATA_PAGE, COMPONENTS_PAGE],
  "filters-and-pagination": [UI_PACKAGE_PAGE, DATA_PAGE, COMPONENTS_PAGE],
  "input-controls": [UI_PACKAGE_PAGE, COMPONENTS_PAGE],
  "overlays-and-commands": [UI_PACKAGE_PAGE, COMPONENTS_PAGE],
  "workflow-and-feedback": [UI_PACKAGE_PAGE, COMPONENTS_PAGE],
  "headless-library": [UI_PACKAGE_PAGE, DATA_PAGE],
};

// Sibling alternatives for multi-option items: the other blocks a reader
// chooses between for the same job. An item with no entry has none.
const alternativeSlugsByName: Record<string, string[]> = {
  "litespec-date-input": ["litespec-date-range-picker"],
  "litespec-date-range-picker": ["litespec-date-input"],
  "litespec-combobox": ["litespec-multi-select-combobox"],
  "litespec-multi-select-combobox": ["litespec-combobox"],
  "litespec-detail-drawer": ["litespec-detail-page"],
  "litespec-detail-page": ["litespec-detail-drawer"],
  "litespec-money": ["litespec-money-input"],
  "litespec-money-input": ["litespec-money"],
  "litespec-time-input": ["litespec-date-time-input"],
  "litespec-date-time-input": ["litespec-date-input", "litespec-time-input"],
  "litespec-period-picker": ["litespec-date-range-picker"],
  "litespec-time-series-chart": ["litespec-chart-card"],
};

// The one-line choice note of an item where the Pattern Decision Guide
// names a choice. An item with no entry takes the default note.
const whenToUseNotes: Record<string, string> = {
  "litespec-date-input": "Type one date or pick it from the calendar. For a start and end date use litespec-date-range-picker.",
  "litespec-date-range-picker": "Pick a start and end date. For one date use litespec-date-input.",
  "litespec-combobox": "Select one value from a searchable list. For several values use litespec-multi-select-combobox.",
  "litespec-multi-select-combobox": "Select several values from a searchable list. For one value use litespec-combobox.",
  "litespec-metric-strip": "Show a row of summary values. Choose the strip form for a dashboard header, or the cards variant when each metric needs its own card.",
  "litespec-detail-drawer": "Show detail beside the current list without leaving it. For a full-page detail view use litespec-detail-page.",
  "litespec-detail-page": "Show detail as its own page. For detail beside the current list use litespec-detail-drawer.",
  "litespec-confirm-dialog": "Use the standard confirmation for a standard action, or name-to-confirm when the user must type a name to confirm a destructive action.",
  "litespec-settings-page": "Lay out settings as grouped sections with a section rail. See the Pattern Decision Guide for when a settings page fits instead of a detail page.",
};

const DEFAULT_WHEN_TO_USE_NOTE = "See When to Use and Alternatives in the Pattern Decision Guide for the job this item fits and the alternatives to consider.";

/** The Pattern Decision Guide URL: the guide page when the index holds it, else its site path. */
function uiPatternsUrl(): string {
  const page = pageByFile(UI_PATTERNS_PAGE);
  return page ? pageUrl(page) : `/${version}/core/ui-patterns/`;
}

// ---- Source scanning helpers ----
// The extraction below reads .svelte and .ts source as text. These helpers
// walk the text while skipping strings, template literals and comments, so
// brackets, separators and keywords inside them never mislead the scanners.

function skipQuoted(content: string, start: number): number {
  const quote = content[start];
  let index = start + 1;
  while (index < content.length) {
    const char = content[index];
    if (char === "\\") {
      index += 2;
      continue;
    }
    if (quote === "`" && char === "$" && content[index + 1] === "{") {
      const close = findMatching(content, index + 1);
      if (close === -1) return content.length;
      index = close + 1;
      continue;
    }
    if (char === quote) return index + 1;
    index++;
  }
  return content.length;
}

function skipComment(content: string, start: number): number | undefined {
  if (content.startsWith("//", start)) {
    const end = content.indexOf("\n", start + 2);
    return end === -1 ? content.length : end;
  }
  if (content.startsWith("/*", start)) {
    const end = content.indexOf("*/", start + 2);
    return end === -1 ? content.length : end + 2;
  }
  return undefined;
}

/** The index of the bracket closing the one at openIndex, or -1 when none does. */
function findMatching(content: string, openIndex: number): number {
  const open = content[openIndex];
  const close = open === "{" ? "}" : open === "(" ? ")" : open === "[" ? "]" : undefined;
  if (close === undefined) return -1;
  let depth = 0;
  let index = openIndex;
  while (index < content.length) {
    const char = content[index];
    if (char === '"' || char === "'" || char === "`") {
      index = skipQuoted(content, index);
      continue;
    }
    const afterComment = skipComment(content, index);
    if (afterComment !== undefined) {
      index = afterComment;
      continue;
    }
    if (char === open) depth++;
    else if (char === close) {
      depth--;
      if (depth === 0) return index;
    }
    index++;
  }
  return -1;
}

/** The index of the angle bracket closing the one at openIndex. Arrow types do not close it. */
function findMatchingAngle(content: string, openIndex: number): number {
  let depth = 0;
  let index = openIndex;
  while (index < content.length) {
    const char = content[index];
    if (char === '"' || char === "'" || char === "`") {
      index = skipQuoted(content, index);
      continue;
    }
    const afterComment = skipComment(content, index);
    if (afterComment !== undefined) {
      index = afterComment;
      continue;
    }
    if (char === "<") depth++;
    else if (char === ">" && content[index - 1] !== "=") {
      depth--;
      if (depth === 0) return index;
    }
    index++;
  }
  return -1;
}

/** Splits text at every separator that stands outside brackets, strings and comments. */
function splitTopLevel(content: string, separator: string): string[] {
  const parts: string[] = [];
  let paren = 0;
  let bracket = 0;
  let brace = 0;
  let start = 0;
  let index = 0;
  while (index < content.length) {
    const char = content[index];
    if (char === '"' || char === "'" || char === "`") {
      index = skipQuoted(content, index);
      continue;
    }
    const afterComment = skipComment(content, index);
    if (afterComment !== undefined) {
      index = afterComment;
      continue;
    }
    if (char === "(") paren++;
    else if (char === ")") paren = Math.max(0, paren - 1);
    else if (char === "[") bracket++;
    else if (char === "]") bracket = Math.max(0, bracket - 1);
    else if (char === "{") brace++;
    else if (char === "}") brace = Math.max(0, brace - 1);
    else if (char === separator && paren === 0 && bracket === 0 && brace === 0) {
      parts.push(content.slice(start, index));
      start = index + 1;
    }
    index++;
  }
  parts.push(content.slice(start));
  return parts;
}

/** The text with every comment outside strings replaced by one space. */
function stripComments(content: string): string {
  let result = "";
  let index = 0;
  while (index < content.length) {
    const char = content[index];
    if (char === '"' || char === "'" || char === "`") {
      const end = skipQuoted(content, index);
      result += content.slice(index, end);
      index = end;
      continue;
    }
    const afterComment = skipComment(content, index);
    if (afterComment !== undefined) {
      result += " ";
      index = afterComment;
      continue;
    }
    result += char;
    index++;
  }
  return result;
}

/** One-line type or default text: comments removed, whitespace runs outside strings collapsed. */
function normalizeCode(content: string): string {
  let result = "";
  let index = 0;
  while (index < content.length) {
    const char = content[index];
    if (char === '"' || char === "'" || char === "`") {
      const end = skipQuoted(content, index);
      result += content.slice(index, end);
      index = end;
      continue;
    }
    const afterComment = skipComment(content, index);
    if (afterComment !== undefined) {
      if (result !== "" && !result.endsWith(" ")) result += " ";
      index = afterComment;
      continue;
    }
    if (/\s/.test(char)) {
      if (result !== "" && !result.endsWith(" ")) result += " ";
      index++;
      continue;
    }
    result += char;
    index++;
  }
  return result.trim();
}

function cleanBlockComment(raw: string): string {
  const inner = raw.replace(/^\/\*+/, "").replace(/\*\/$/, "");
  return inner
    .split("\n")
    .map((line) => line.replace(/^\s*\*\s?/, ""))
    .join(" ")
    .replace(/\s+/g, " ")
    .trim();
}

function cleanLineComment(raw: string): string {
  return raw.replace(/^\s*\/\//, "").replace(/\s+/g, " ").trim();
}

/** The comments at the head of a text segment, joined, and the index where the segment code starts. */
function leadingComments(segment: string): { description: string; codeStart: number } {
  const comments: string[] = [];
  let index = 0;
  for (;;) {
    while (index < segment.length && /\s/.test(segment[index])) index++;
    if (segment.startsWith("/*", index)) {
      const end = skipComment(segment, index) ?? segment.length;
      comments.push(cleanBlockComment(segment.slice(index, end)));
      index = end;
      continue;
    }
    if (segment.startsWith("//", index)) {
      const end = skipComment(segment, index) ?? segment.length;
      comments.push(cleanLineComment(segment.slice(index, end)));
      index = end;
      continue;
    }
    break;
  }
  return { description: comments.filter((comment) => comment !== "").join(" "), codeStart: index };
}

function unquoteName(raw: string): string {
  if ((raw.startsWith('"') && raw.endsWith('"')) || (raw.startsWith("'") && raw.endsWith("'"))) {
    return raw.slice(1, -1);
  }
  return raw;
}

/** The first index at or after start that is not whitespace or inside a comment. */
function skipWhitespaceAndComments(content: string, start: number): number {
  let index = start;
  for (;;) {
    while (index < content.length && /\s/.test(content[index])) index++;
    const afterComment = skipComment(content, index);
    if (afterComment === undefined) return index;
    index = afterComment;
  }
}

interface ParsedMember {
  name: string;
  optional: boolean;
  type: string;
  description: string;
}

const memberNamePattern = `("[^"]*"|'[^']*'|[A-Za-z_$][A-Za-z0-9_$]*)`;

/** The members of an object type body, without the surrounding braces. */
function parseObjectMembers(body: string): ParsedMember[] {
  const members: ParsedMember[] = [];
  const colonPattern = new RegExp(`^(?:readonly\\s+)?${memberNamePattern}\\s*(\\?)?\\s*:\\s*([\\s\\S]+)$`);
  const methodPattern = new RegExp(`^(?:readonly\\s+)?${memberNamePattern}\\s*(\\?)?\\s*\\(`);
  for (const segment of splitTopLevel(body, ";")) {
    const lead = leadingComments(segment);
    const core = stripComments(segment.slice(lead.codeStart)).trim();
    if (core === "" || core.startsWith("[")) continue;
    const colon = colonPattern.exec(core);
    if (colon) {
      members.push({ name: unquoteName(colon[1]), optional: colon[2] === "?", type: normalizeCode(colon[3]), description: lead.description });
      continue;
    }
    const method = methodPattern.exec(core);
    if (method) {
      const paramsStart = core.indexOf("(");
      members.push({ name: unquoteName(method[1]), optional: method[2] === "?", type: normalizeCode(core.slice(paramsStart)), description: lead.description });
    }
  }
  return members;
}

/** The members of a named interface or object type alias declared in the same file. */
function resolveNamedTypeMembers(typeText: string, content: string): ParsedMember[] | undefined {
  const nameMatch = /^\s*([A-Za-z_$][\w$]*)/.exec(typeText);
  if (!nameMatch) return undefined;
  const name = nameMatch[1].replace(/\$/g, "\\$");
  const interfaceMatch = new RegExp(`\\binterface\\s+${name}\\b`).exec(content);
  if (interfaceMatch) {
    const open = content.indexOf("{", interfaceMatch.index + interfaceMatch[0].length);
    if (open !== -1) {
      const close = findMatching(content, open);
      if (close !== -1) return parseObjectMembers(content.slice(open + 1, close));
    }
    return undefined;
  }
  const typeMatch = new RegExp(`\\btype\\s+${name}\\b`).exec(content);
  if (typeMatch) {
    const equals = content.indexOf("=", typeMatch.index + typeMatch[0].length);
    if (equals !== -1) {
      const open = skipWhitespaceAndComments(content, equals + 1);
      if (content[open] === "{") {
        const close = findMatching(content, open);
        if (close !== -1) return parseObjectMembers(content.slice(open + 1, close));
      }
    }
  }
  return undefined;
}

/** The members an inline object type or a named type in the same file declares. */
function membersOfType(typeText: string, content: string): ParsedMember[] {
  const trimmed = typeText.trim();
  if (trimmed.startsWith("{") && trimmed.endsWith("}")) {
    return parseObjectMembers(trimmed.slice(1, -1));
  }
  return resolveNamedTypeMembers(trimmed, content) ?? [];
}

interface ParsedDestructuredProp {
  /** The prop name as callers pass it. A rename keeps the left name, such as class. */
  name: string;
  /** The default expression as written, when the destructuring states one. */
  rawDefault?: string;
  description: string;
}

/** A bindable default reads as its value with a bindable mark, such as false (bindable). */
function formatDefault(rawDefault: string): string {
  const trimmed = rawDefault.trim();
  if (trimmed.startsWith("$bindable") && !/[\w$]/.test(trimmed.charAt("$bindable".length))) {
    let index = skipWhitespaceAndComments(trimmed, "$bindable".length);
    if (trimmed[index] === "<") {
      const angleClose = findMatchingAngle(trimmed, index);
      if (angleClose !== -1) index = skipWhitespaceAndComments(trimmed, angleClose + 1);
    }
    if (trimmed[index] === "(") {
      const parenClose = findMatching(trimmed, index);
      const inner = parenClose === -1 ? trimmed.slice(index + 1) : trimmed.slice(index + 1, parenClose);
      const value = normalizeCode(inner);
      return `${value === "" ? "undefined" : value} (bindable)`;
    }
  }
  return normalizeCode(trimmed);
}

/** The entries of a $props() destructuring body, without the surrounding braces. */
function parseDestructuredProps(body: string): ParsedDestructuredProp[] {
  const props: ParsedDestructuredProp[] = [];
  const entryPattern = new RegExp(`^${memberNamePattern}(?:\\s*:\\s*${memberNamePattern})?\\s*(?:=\\s*([\\s\\S]*))?$`);
  for (const segment of splitTopLevel(body, ",")) {
    const lead = leadingComments(segment);
    const core = stripComments(segment.slice(lead.codeStart)).trim();
    if (core === "" || core.startsWith("...")) continue;
    const match = entryPattern.exec(core);
    if (!match) continue;
    const prop: ParsedDestructuredProp = { name: unquoteName(match[1]), description: lead.description };
    if (match[3] !== undefined && match[3].trim() !== "") prop.rawDefault = match[3].trim();
    props.push(prop);
  }
  return props;
}

function propEntry(
  name: string,
  type: string,
  required: boolean,
  rawDefault: string | undefined,
  description: string,
  sourceFile: string,
): BlockApiEntry {
  const entry: BlockApiEntry = { name, kind: "prop", type, required, description, sourceFile };
  if (rawDefault !== undefined) entry.defaultValue = formatDefault(rawDefault);
  return entry;
}

/** The props of one Svelte component file, from its $props() destructuring and declared type. */
function extractSvelteProps(content: string, sourceFile: string): BlockApiEntry[] {
  let destructureBody: string | undefined;
  let declaredType = "";
  const candidatePattern = /\b(?:let|const)\s*\{/g;
  let candidate: RegExpExecArray | null;
  while ((candidate = candidatePattern.exec(content)) !== null) {
    const open = content.indexOf("{", candidate.index);
    const close = findMatching(content, open);
    if (close === -1) continue;
    let pos = skipWhitespaceAndComments(content, close + 1);
    let candidateType = "";
    if (content[pos] === ":") {
      const typeStart = skipWhitespaceAndComments(content, pos + 1);
      if (content[typeStart] === "{") {
        const typeClose = findMatching(content, typeStart);
        if (typeClose === -1) continue;
        candidateType = content.slice(typeStart, typeClose + 1);
        pos = skipWhitespaceAndComments(content, typeClose + 1);
      } else {
        const rest = content.slice(typeStart);
        const named = /^[^;]*?=\s*\$props\(\s*\)/.exec(rest);
        if (!named) continue;
        destructureBody = content.slice(open + 1, close);
        declaredType = rest.slice(0, rest.indexOf("=")).trim();
        break;
      }
    }
    if (!/^=\s*\$props\(\s*\)/.test(content.slice(pos))) continue;
    destructureBody = content.slice(open + 1, close);
    declaredType = candidateType;
    break;
  }

  if (destructureBody !== undefined) {
    const destructured = parseDestructuredProps(destructureBody);
    const members = membersOfType(declaredType, content);
    const memberByName = new Map<string, ParsedMember>();
    for (const member of members) {
      if (!memberByName.has(member.name)) memberByName.set(member.name, member);
    }
    const entries = destructured.map((prop) => {
      const member = memberByName.get(prop.name);
      const required = member === undefined ? prop.rawDefault === undefined : !member.optional && prop.rawDefault === undefined;
      return propEntry(prop.name, member?.type ?? "", required, prop.rawDefault, member?.description || prop.description, sourceFile);
    });
    const destructuredNames = new Set(destructured.map((prop) => prop.name));
    for (const member of members) {
      if (!destructuredNames.has(member.name)) {
        entries.push(propEntry(member.name, member.type, !member.optional, undefined, member.description, sourceFile));
      }
    }
    return entries;
  }

  // A component that reads the whole $props() object states its props in the generic argument.
  const generic = /\$props\s*</.exec(content);
  if (generic) {
    const open = content.indexOf("<", generic.index);
    const close = findMatchingAngle(content, open);
    if (close !== -1) {
      return membersOfType(content.slice(open + 1, close), content).map((member) =>
        propEntry(member.name, member.type, !member.optional, undefined, member.description, sourceFile),
      );
    }
  }
  return [];
}

/** The comment directly above a declaration, cleaned to one line. Empty when it states none. */
function commentBefore(content: string, index: number): string {
  let stop = index;
  while (stop > 0 && /\s/.test(content[stop - 1])) stop--;
  if (content.slice(stop - 2, stop) === "*/") {
    const start = content.lastIndexOf("/*", stop - 2);
    if (start !== -1) return cleanBlockComment(content.slice(start, stop));
  }
  const lines = content.slice(0, stop).split("\n");
  const collected: string[] = [];
  for (let lineIndex = lines.length - 1; lineIndex >= 0; lineIndex--) {
    const match = /^\s*\/\/(.*)$/.exec(lines[lineIndex]);
    if (!match) break;
    collected.unshift(match[1].trim());
  }
  return collected.join(" ").replace(/\s+/g, " ").trim();
}

type HeaderStop = "body" | "semicolon" | "equals";

/** The index where a declaration header ends: at its body, its semicolon, or its initializer. */
function scanHeader(content: string, start: number, stopAt: HeaderStop): number {
  let paren = 0;
  let bracket = 0;
  let brace = 0;
  let previous = "";
  let index = start;
  while (index < content.length) {
    const char = content[index];
    if (char === '"' || char === "'" || char === "`") {
      index = skipQuoted(content, index);
      previous = '"';
      continue;
    }
    const afterComment = skipComment(content, index);
    if (afterComment !== undefined) {
      index = afterComment;
      continue;
    }
    if (char === "(") paren++;
    else if (char === ")") paren = Math.max(0, paren - 1);
    else if (char === "[") bracket++;
    else if (char === "]") bracket = Math.max(0, bracket - 1);
    else if (char === "{") {
      if (stopAt === "body" && paren === 0 && bracket === 0 && brace === 0 && !":|&?<,([".includes(previous) && previous !== "?") {
        return index;
      }
      brace++;
    } else if (char === "}") brace = Math.max(0, brace - 1);
    else if (char === ";" && paren === 0 && bracket === 0 && brace === 0) return index;
    else if (
      char === "=" &&
      stopAt === "equals" &&
      paren === 0 &&
      bracket === 0 &&
      brace === 0 &&
      content[index + 1] !== "=" &&
      content[index + 1] !== ">" &&
      !"=<>&!".includes(previous)
    ) {
      return index;
    } else if (char === "\n" && stopAt === "semicolon" && paren === 0 && bracket === 0 && brace === 0) {
      if (/^\s*export\b/.test(content.slice(index + 1))) return index;
    }
    if (!/\s/.test(char)) previous = char;
    index++;
  }
  return content.length;
}

/** The exported declarations of one TypeScript text: functions, types, classes and constants. */
function extractExportsFromText(content: string, sourceFile: string): BlockApiEntry[] {
  const entries: BlockApiEntry[] = [];
  const exportPattern =
    /^[ \t]*export[ \t]+(?:default[ \t]+)?(?:declare[ \t]+)?(?:abstract[ \t]+)?(?:async[ \t]+)?(function\*?|class|interface|type|const|let|var|enum)[ \t]+([A-Za-z_$][\w$]*)/gm;
  let match: RegExpExecArray | null;
  while ((match = exportPattern.exec(content)) !== null) {
    const start = match.index + match[0].indexOf("export");
    const keyword = match[1].replace("*", "");
    const name = match[2];
    const kind: BlockApiEntry["kind"] = keyword === "function" ? "function" : keyword === "interface" || keyword === "type" || keyword === "enum" ? "type" : "const";
    const stopAt: HeaderStop = keyword === "type" ? "semicolon" : keyword === "const" || keyword === "let" || keyword === "var" ? "equals" : "body";
    const header = content.slice(start, scanHeader(content, start, stopAt));
    const type = normalizeCode(
      header.replace(/^[ \t]*export[ \t]+/, "").replace(/^default[ \t]+/, "").replace(/^declare[ \t]+/, ""),
    );
    entries.push({ name, kind, type, required: false, description: commentBefore(content, start), sourceFile });
  }
  return entries;
}

/**
 * The script texts of a Svelte component file, module script first as
 * written. Exports stand in the module script, and a component may also
 * export a type from its instance script, so every script text is read.
 */
function scriptTexts(content: string): string[] {
  const texts: string[] = [];
  const scriptPattern = /<script\b[^>]*>([\s\S]*?)<\/script>/g;
  let match: RegExpExecArray | null;
  while ((match = scriptPattern.exec(content)) !== null) {
    texts.push(match[1]);
  }
  return texts;
}

/**
 * The API surface of a block item: the props of each Svelte file and the
 * exported declarations of each TypeScript file and Svelte script text,
 * in file order. A multi-file item states the file of every entry.
 */
export function extractBlockApi(files: RegistryFileWithContent[]): BlockApiEntry[] {
  const entries: BlockApiEntry[] = [];
  for (const file of files) {
    const sourceFile = path.posix.basename(file.path);
    if (file.path.endsWith(".svelte")) {
      entries.push(...extractSvelteProps(file.content, sourceFile));
      for (const scriptText of scriptTexts(file.content)) {
        entries.push(...extractExportsFromText(scriptText, sourceFile));
      }
    } else if (/\.(?:ts|mts|cts|js|mjs|cjs)$/.test(file.path)) {
      entries.push(...extractExportsFromText(file.content, sourceFile));
    }
  }
  return entries;
}

// ---- Highlighting ----
// Source files render through a fenced code block, so a fence inside the
// source must not close the block early. The fence here is longer than
// every tilde run that starts a line of the source.

const languageByExtension: Record<string, string> = {
  ".svelte": "svelte",
  ".ts": "ts",
  ".mts": "ts",
  ".cts": "ts",
  ".js": "js",
  ".mjs": "js",
  ".cjs": "js",
  ".tsx": "tsx",
  ".jsx": "jsx",
  ".css": "css",
  ".json": "json",
};

function languageFor(filePath: string): string {
  return languageByExtension[path.posix.extname(filePath).toLowerCase()] ?? "text";
}

function fenceFor(content: string): string {
  let longest = 0;
  for (const line of content.split("\n")) {
    const match = /^[ \t]{0,3}(~+)/.exec(line);
    if (match) longest = Math.max(longest, match[1].length);
  }
  return "~".repeat(Math.max(4, longest + 1));
}

let markdownProcessor: Promise<MarkdownRenderer> | null = null;

function sharedProcessor(): Promise<MarkdownRenderer> {
  if (!markdownProcessor) {
    // The same Shiki configuration render-markdown.ts uses for standard pages.
    markdownProcessor = createMarkdownProcessor({
      syntaxHighlight: { type: "shiki", excludeLangs: ["trail"] },
      shikiConfig: { themes: { light: "github-light-default", dark: "github-dark-default" }, defaultColor: false, wrap: false },
      smartypants: false,
    });
  }
  return markdownProcessor;
}

/** The Shiki-highlighted pre element of one source file, ready for a Code tab. */
export async function highlightSourceFile(filePath: string, content: string): Promise<string> {
  const language = languageFor(filePath);
  const fence = fenceFor(content);
  const markdown = `${fence}${language}\n${content}${content === "" || content.endsWith("\n") ? "" : "\n"}${fence}\n`;
  const { code } = await (await sharedProcessor()).render(markdown);
  return code.trim();
}

/** Every file of a block with its highlighted HTML and its raw source for the Copy button. */
export async function renderBlockFiles(entry: BlockCatalogEntry): Promise<RenderedBlockFile[]> {
  return Promise.all(
    entry.files.map(async (file) => ({
      path: file.path,
      fileName: file.fileName,
      target: file.target,
      type: file.type,
      language: languageFor(file.path),
      source: file.content,
      html: await highlightSourceFile(file.path, file.content),
    })),
  );
}

// ---- Catalog ----

function standardsFor(categoryId: string, viewportShaped: boolean): BlockStandardLink[] {
  const files = [...(categoryStandardPages[categoryId] ?? [UI_PACKAGE_PAGE])];
  if (viewportShaped && !files.includes(UI_VERIFICATION_PAGE)) files.push(UI_VERIFICATION_PAGE);
  return files.map((file) => {
    const page = pageByFile(file);
    if (!page) {
      throw new Error(
        `UI Registry: the standard page "${file}" is missing from the page index. Regenerate it with litespec-maintain provisions.`,
      );
    }
    return { title: page.title, href: pageUrl(page), note: standardNotes[file] ?? "Related standard page." };
  });
}

/**
 * The UI Registry catalog of one repository root: every item of
 * registry/registry.json in category order, with its files read from disk,
 * its API surface extracted, and its previous and next block in catalog
 * order. Throws when an item has no category or a category names an
 * unknown item, so the catalog can never silently drop a block.
 */
export function loadBlockCatalog(rootDir: string = root): BlockCatalog {
  const registry = loadRegistry(rootDir);
  const itemByName = new Map(registry.items.map((item) => [item.name, item] as const));

  const assignedTo = new Map<string, string>();
  for (const category of categoryDefinitions) {
    for (const slug of category.slugs) {
      const prior = assignedTo.get(slug);
      if (prior !== undefined) {
        throw new Error(`UI Registry: item "${slug}" is assigned to both "${prior}" and "${category.id}".`);
      }
      assignedTo.set(slug, category.id);
    }
  }
  const unassigned = registry.items.filter((item) => !assignedTo.has(item.name)).map((item) => item.name);
  if (unassigned.length > 0) {
    throw new Error(
      `UI Registry: registry item(s) ${unassigned.map((name) => `"${name}"`).join(", ")} in registry/registry.json are not assigned to a category. Add each item to exactly one category in apps/site/src/lib/ui-registry.ts.`,
    );
  }
  const unknown = [...assignedTo.keys()].filter((slug) => !itemByName.has(slug));
  if (unknown.length > 0) {
    throw new Error(
      `UI Registry: a category names unknown registry item(s) ${unknown.map((name) => `"${name}"`).join(", ")}. Remove them or add the item to registry/registry.json.`,
    );
  }

  const titleByName = new Map(registry.items.map((item) => [item.name, item.title] as const));
  const patternsUrl = uiPatternsUrl();
  const entries: BlockCatalogEntry[] = [];
  const categories: BlockCategory[] = categoryDefinitions.map((definition) => {
    const items = definition.slugs.map((slug) => {
      const item = itemByName.get(slug);
      if (!item) throw new Error(`UI Registry: item "${slug}" is missing from registry/registry.json.`);
      const filesWithContent: RegistryFileWithContent[] = item.files.map((file) => ({
        ...file,
        content: readRegistryFile(file.path, rootDir),
      }));
      const registryDependencies = item.registryDependencies ?? [];
      const jsonUrl = registryItemUrl(item.name);
      const viewportShaped = viewportShapedSlugs.has(item.name);
      const entry: BlockCatalogEntry = {
        name: item.name,
        title: item.title,
        description: item.description,
        type: item.type,
        categoryId: definition.id,
        categoryLabel: definition.label,
        pageUrl: `/${version}/ui-registry/${item.name}/`,
        jsonUrl,
        absoluteJsonUrl: `${SITE_ORIGIN}${jsonUrl}`,
        previewUrl: `/${version}/ui-registry/preview/${item.name}/`,
        viewportShaped,
        npmDependencies: item.dependencies ?? [],
        internalDependencies: registryDependencies
          .filter((dependency) => itemByName.has(dependency))
          .map((name) => ({ name, title: titleByName.get(name) ?? name, pageUrl: `/${version}/ui-registry/${name}/` })),
        primitiveDependencies: registryDependencies.filter((dependency) => !itemByName.has(dependency)),
        files: filesWithContent.map((file) => ({
          path: file.path,
          fileName: path.posix.basename(file.path),
          target: file.target ?? "",
          type: file.type,
          content: file.content,
        })),
        api: extractBlockApi(filesWithContent),
        standards: standardsFor(definition.id, viewportShaped),
        whenToUse: {
          patternsUrl,
          note: whenToUseNotes[item.name] ?? DEFAULT_WHEN_TO_USE_NOTE,
          alternatives: (alternativeSlugsByName[item.name] ?? []).map((name) => ({
            name,
            title: titleByName.get(name) ?? name,
            pageUrl: `/${version}/ui-registry/${name}/`,
          })),
        },
        prev: undefined,
        next: undefined,
      };
      entries.push(entry);
      return entry;
    });
    return { id: definition.id, label: definition.label, items };
  });

  entries.forEach((entry, index) => {
    const prev = entries[index - 1];
    const next = entries[index + 1];
    entry.prev = prev ? { name: prev.name, title: prev.title, pageUrl: prev.pageUrl } : undefined;
    entry.next = next ? { name: next.name, title: next.title, pageUrl: next.pageUrl } : undefined;
  });

  return { categories, items: entries, byName: new Map(entries.map((entry) => [entry.name, entry] as const)) };
}
