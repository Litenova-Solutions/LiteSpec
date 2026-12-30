// Shared plain-text builders for the agent-facing endpoints of litespec.dev:
// raw Markdown pages, llms.txt indexes, selection indexes, and layer bundles.
import path from "node:path";
import { AGENT_PROTOCOL_PLACEHOLDERS, siteDefaultValues } from "./agent-protocol.ts";
import { groups, registryCatalogUrl, rulesExplorerUrl } from "./areas.ts";
import { SITE_ORIGIN } from "./origin.ts";
import { registryIndexUrl } from "./registry.ts";
import { rulesCatalog } from "./rules.ts";
import {
  appliedPages,
  backendStacks,
  extensionStack,
  frontendStacks,
  layerUrl,
  layers,
  manifest,
  pageByFile,
  pages,
  rawUrl,
  rulesJsonUrl,
  selectionIndexUrl,
  selectionKey,
  selectionLayers,
  selections,
  version,
  type Layer,
  type Page,
  type Selection,
} from "./spec.ts";

/** Join the origin with a site path from the URL helpers in spec.ts. */
export function absoluteUrl(sitePath: string): string {
  return `${SITE_ORIGIN}${sitePath}`;
}

/** Collapse Markdown to one line for llms.txt descriptions. */
export function oneLine(value: string): string {
  return value.replace(/\s+/g, " ").trim();
}

function firstSentence(value: string): string {
  const match = value.match(/^(.+?[.!?])(\s|$)/);
  return match ? match[1] : value;
}

/** The one-line description of a page with relative links rewritten to raw URLs. */
export function describe(page: Page): string {
  const first = firstSentence(oneLine(page.intent));
  if (first) return rewriteLine(first, page, path.posix.dirname(page.file));
  if (page.style === "glossary") return "One heading per term, in alphabetical order.";
  return `The ${page.title} page of the LiteSpec ${version} release.`;
}

const EXTERNAL_TARGET = /^(?:[a-zA-Z][a-zA-Z0-9+.-]*:|\/\/)/;

function resolveTarget(target: string, page: Page, dir: string): string {
  if (target.startsWith("<") && target.endsWith(">")) {
    const inner = target.slice(1, -1);
    const resolved = resolveTarget(inner, page, dir);
    return resolved === inner ? target : `<${resolved}>`;
  }
  if (EXTERNAL_TARGET.test(target) || target.startsWith("/")) return target;
  const hashIndex = target.indexOf("#");
  const pathPart = hashIndex < 0 ? target : target.slice(0, hashIndex);
  const hash = hashIndex < 0 ? "" : target.slice(hashIndex);
  if (pathPart === "") return `${absoluteUrl(rawUrl(page))}${hash}`;
  if (!pathPart.endsWith(".md")) return target;
  const resolved = path.posix.normalize(path.posix.join(dir, pathPart));
  if (!resolved.startsWith("docs/")) return target;
  const found = pageByFile(resolved);
  if (!found) return target;
  return `${absoluteUrl(rawUrl(found))}${hash}`;
}

const INLINE_LINK = /(!?\[[^\]]*\]\(\s*)([^)\s]+)((?:\s+"[^"]*"\s*|\s+'[^']*'\s*)?\))/g;

function rewriteLine(line: string, page: Page, dir: string): string {
  return line
    .split("`")
    .map((part, index) =>
      index % 2 === 1
        ? part
        : part.replace(
            INLINE_LINK,
            (_match, open: string, target: string, close: string) =>
              `${open}${resolveTarget(target, page, dir)}${close}`,
          ),
    )
    .join("`");
}

/** Raw Markdown of a page with relative docs links rewritten to absolute raw URLs. */
export function rawMarkdown(page: Page): string {
  const dir = path.posix.dirname(page.file);
  const lines = page.markdown.split("\n");
  let fenced = false;
  return lines
    .map((line) => {
      if (/^\s*```/.test(line)) {
        fenced = !fenced;
        return line;
      }
      if (fenced) return line;
      return rewriteLine(line, page, dir);
    })
    .join("\n");
}

/** Concatenate pages in order, marking each with its raw source URL. */
export function concatenatedMarkdown(entries: Page[]): string {
  const body = entries
    .map((entry) => `<!-- ${absoluteUrl(rawUrl(entry))} -->\n${rawMarkdown(entry).replace(/\s+$/, "")}`)
    .join("\n---\n");
  return `${body.replace(/\s+$/, "")}\n`;
}

/** The concatenated Markdown of one layer. */
export function layerText(layer: Layer): string {
  const entries = layer.files
    .map((file) => pageByFile(file))
    .filter((page): page is Page => page !== undefined);
  return concatenatedMarkdown(entries);
}

function finish(lines: string[]): string {
  return `${lines.join("\n").replace(/\n+$/, "")}\n`;
}

/** The /<version>/llms.txt index: every page grouped by section, plus Rules and UI Registry. */
export function versionLlmsText(): string {
  const lines = [`# LiteSpec ${version}`, ""];
  lines.push(
    `> LiteSpec ${version} is a Rule-as-Code software factory for .NET 11, PostgreSQL 18, LitePersist, LiteBus 8.3+, LiteVerify, and Svelte 5. Every page below links its raw Markdown.`,
    "",
    "Fetch a page's raw Markdown link to read it as plain text, or query the compiled executable rule catalog directly.",
    "",
    `To read only what one project applies, start from the selection index in ${absoluteUrl("/llms.txt")} that matches the project's shape and stacks.`,
    "",
  );
  const rootIndex = pageByFile("docs/README.md");
  if (rootIndex) {
    lines.push(
      "## Overview",
      "",
      `- [${rootIndex.title}](${absoluteUrl(rawUrl(rootIndex))}): ${describe(rootIndex)}`,
      "",
    );
  }
  for (const group of groups) {
    const entries = group.areas.flatMap((area) => pages.filter((page) => page.area === area));
    if (entries.length === 0) continue;
    lines.push(`## ${group.label}`, "");
    for (const page of entries) {
      lines.push(`- [${page.title}](${absoluteUrl(rawUrl(page))}): ${describe(page)}`);
    }
    lines.push("");
  }
  lines.push(
    "## Executable Rules",
    "",
    `- [Rules Explorer](${absoluteUrl(rulesExplorerUrl())}): Browse and filter all ${rulesCatalog.count} compiled rules (${rulesCatalog.roslynCount} Roslyn analyzers, ${rulesCatalog.cliCount} CLI checks, ${rulesCatalog.codeFixCount} automated CodeFixes).`,
    `- [Compiled Rules JSON](${absoluteUrl(rulesJsonUrl())}): Machine-readable rule catalog with IDs, severities, guidance, analyzer classes, and before/after examples.`,
    "",
    "## UI Registry",
    "",
    `- [UI Registry Catalog](${absoluteUrl(registryCatalogUrl())}): Interactive previews, source code, props, and install commands for every Svelte registry block.`,
    `- [UI Registry Index](${absoluteUrl(registryIndexUrl())}): Machine-readable JSON index of every registry block and helper for \`shadcn-svelte\` and \`litespec ui registry\`.`,
    "",
  );
  return finish(lines);
}

/** Human title of a selection, such as "Server with dotnet and svelte". */
export function selectionTitle(selection: Selection): string {
  const shape =
    selection.shape === "server"
      ? "Server"
      : selection.shape === "records-only"
        ? "Records-only"
        : "Client-only";
  if (selection.stacks.length === 0) return shape;
  return `${shape} with ${selection.stacks.join(" and ")}`;
}

function stackRole(id: string): string {
  if (backendStacks.includes(id)) return "backend";
  if (frontendStacks.includes(id)) return "frontend";
  return "stack";
}

/** One-sentence description of a selection. */
export function selectionLine(selection: Selection): string {
  const shape =
    selection.shape === "server"
      ? "A server project"
      : selection.shape === "records-only"
        ? "A records-only project"
        : "A client-only project";
  if (selection.stacks.length === 0) return `${shape} with no stack pack.`;
  const stacks = selection.stacks.map((id) => `the ${id} ${stackRole(id)} stack`);
  const list = stacks.length > 1 ? `${stacks.slice(0, -1).join(", ")} and ${stacks.at(-1)}` : stacks[0];
  return `${shape} using ${list}.`;
}

const SELECTION_TOOL_PAGES = [
  "docs/cli/init.md",
  "docs/cli/sync.md",
  "docs/cli/check.md",
  "docs/cli/explain.md",
  "docs/cli/verify.md",
  "docs/cli/serve.md",
  "docs/reference/project-file.md",
  "docs/reference/rules.md",
];

/** The /<version>/select/<key>/llms.txt index of one selection. */
export function selectionLlmsText(selection: Selection): string {
  const key = selectionKey(selection);
  const lines = [`# LiteSpec Selection: ${selectionTitle(selection)}`, ""];
  lines.push(
    `> ${selectionLine(selection)}`,
    "",
    `This index lists the pages the ${key} selection applies, grouped by layer. Each entry links the page's raw Markdown.`,
    "",
  );
  const applied = new Set(appliedPages(selection));
  for (const layerKey of selectionLayers(selection)) {
    const layer = layers().find((entry) => entry.key === layerKey);
    if (!layer) continue;
    const files = layer.files.filter((file) => applied.has(file));
    if (files.length === 0) continue;
    lines.push(`## [${layer.title}](${absoluteUrl(layerUrl(layer.key))})`, "");
    for (const file of files) {
      const page = pageByFile(file);
      if (!page) continue;
      lines.push(`- [${page.title}](${absoluteUrl(rawUrl(page))}): ${describe(page)}`);
    }
    lines.push("");
  }
  lines.push("## CLI and Reference", "");
  for (const file of SELECTION_TOOL_PAGES) {
    const page = pageByFile(file);
    if (!page) continue;
    lines.push(`- [${page.title}](${absoluteUrl(rawUrl(page))}): ${describe(page)}`);
  }
  lines.push(
    "",
    "## Executable Rules",
    "",
    `- [Rules Explorer](${absoluteUrl(rulesExplorerUrl())}): Search all ${rulesCatalog.count} compiled rules (${rulesCatalog.roslynCount} Roslyn, ${rulesCatalog.cliCount} CLI).`,
    `- [Compiled Rules JSON](${absoluteUrl(rulesJsonUrl())}): Fetch machine-readable metadata for every rule.`,
    "",
  );
  lines.push("## Extensions This Selection May Add", "");
  const addable = Object.entries(manifest.extensions).filter(([id]) => {
    const owner = extensionStack(id);
    return owner === null || selection.stacks.includes(owner);
  });
  for (const [id, extension] of addable) {
    const pagePath = extension.path.split("#")[0];
    const page = pageByFile(pagePath);
    lines.push(`- [${page?.title ?? id}](${absoluteUrl(layerUrl(`ext/${id}`))})`);
  }
  lines.push("");
  if (selection.stacks.includes("svelte")) {
    lines.push(
      "## UI Registry",
      "",
      `- [UI Registry Catalog](${absoluteUrl(registryCatalogUrl())}): Previews, source, props, and install commands.`,
      `- [UI Registry Index](${absoluteUrl(registryIndexUrl())}): Machine-readable JSON index.`,
      "",
      "Install a block offline with `litespec ui registry add <name>`, or fetch its JSON document from the index.",
      "",
    );
  }
  lines.push(
    "## How to Read This",
    "",
    "Fetch only the pages a task touches, or run `dotnet litespec explain <rule-id>` and `dotnet litespec serve` for warm MCP tool queries (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, `litespec_explain_rule`).",
    "",
  );
  return finish(lines);
}

/** The root /llms.txt index. */
export function rootLlmsText(agentProtocol: string): string {
  const defaults = siteDefaultValues();
  const lines = ["# LiteSpec", ""];
  lines.push(
    `> LiteSpec ${version} is a Rule-as-Code software factory for .NET 11, PostgreSQL 18 / SQLite with LitePersist, LiteBus 8.4+, LiteVerify, and Svelte 5. Every architectural rule compiles into Roslyn analyzers (LSxxxx) and cross-repository CLI checks.`,
    "",
    "## How to Use This Site",
    "",
    "1. Pick the selection index below that matches the project's shape and stacks.",
    "2. Paste the AGENTS.md block under Agent Protocol into your repository root or run `dotnet litespec init`.",
    "3. Fetch only the pages a task touches, or query rules directly via `dotnet litespec explain <rule-id>` or `rules.json`.",
    "",
    "## Release",
    "",
    `- [LiteSpec ${version} index](${absoluteUrl(`/${version}/llms.txt`)}): every documentation page with its raw Markdown URL.`,
    `- [Compiled Rules JSON](${absoluteUrl(rulesJsonUrl())}): all ${rulesCatalog.count} executable rules (${rulesCatalog.roslynCount} Roslyn analyzers, ${rulesCatalog.cliCount} CLI checks).`,
    "",
    "## Selections",
    "",
  );
  for (const selection of selections()) {
    lines.push(
      `- [${selectionTitle(selection)}](${absoluteUrl(selectionIndexUrl(selection))}): ${selectionLine(selection)}`,
    );
  }
  lines.push("", "## Layer Bundles", "");
  for (const layer of layers()) {
    lines.push(
      `- [${layer.title}](${absoluteUrl(layerUrl(layer.key))}): ${layer.files.length} pages, concatenated in reading order.`,
    );
  }
  lines.push(
    "",
    "## Agent Protocol",
    "",
    `Paste the block below into AGENTS.md. It matches the generated region of templates/consumer/project-agents.md filled for the default selection (size ${defaults.size}, shape ${defaults.shape}, stacks ${defaults.stacks}):`,
    "",
  );
  for (const entry of AGENT_PROTOCOL_PLACEHOLDERS) {
    lines.push(`- ${entry.placeholder}: ${entry.takes}.`);
  }
  lines.push("", agentProtocol.trim(), "");
  return finish(lines);
}
