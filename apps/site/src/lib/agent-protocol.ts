// The consumer agent protocol block the site renders from
// templates/consumer/project-agents.md, matching litespec init and litespec sync.
import fs from "node:fs";
import path from "node:path";
import { backendStacks, frontendStacks, root, version } from "./spec.ts";

/** The opening fence of the generated region, on its own line. */
export const AGENT_PROTOCOL_OPEN = "<!-- generated:litespec -->";

/** The closing fence of the generated region, on its own line. */
export const AGENT_PROTOCOL_CLOSE = "<!-- /generated:litespec -->";

/** Exact authoring guidance line mirrored from AgentProtocol.cs. */
export const HANDOVER_READY_GENERATED_CODE =
  "Follow the synced design skills under `.agents/skills/` (`litespec-domain-design`, `litespec-application-design`, `litespec-webapi-design`, `litespec-verification-design`, `litespec-svelte-design`) and the project's canonical reference module; build-time Roslyn analyzers, `litespec check`, and `LiteVerify` enforce architectural and specification parity.";

export interface AgentProtocolValues {
  packageVersion: string;
  size: string;
  shape: string;
  stacks: string;
  persistenceExtensions: string;
  command: string;
  handoverReadyGeneratedCode: string;
}

export const AGENT_PROTOCOL_PLACEHOLDERS: { placeholder: string; field: keyof AgentProtocolValues; takes: string }[] = [
  { placeholder: "__LITESPEC_PACKAGE_VERSION__", field: "packageVersion", takes: "the package version the project follows, such as 7.0.0" },
  { placeholder: "__SIZE__", field: "size", takes: "small or large" },
  { placeholder: "__SHAPE__", field: "shape", takes: "server, client-only, or records-only" },
  { placeholder: "__STACKS__", field: "stacks", takes: "the selected stack keys, comma and space separated, or none" },
  { placeholder: "__PERSISTENCE_EXTENSIONS__", field: "persistenceExtensions", takes: "postgresql with litepersist (for dotnet) and the selected extension keys" },
  { placeholder: "__LITESPEC_COMMAND__", field: "command", takes: "dotnet litespec or litespec" },
  { placeholder: "__HANDOVER_READY_GENERATED_CODE__", field: "handoverReadyGeneratedCode", takes: "the standard skill and verification guidance line" },
];

/** The generated region of the consumer protocol template, fences included. */
export function loadAgentProtocolRegion(): string {
  const file = path.join(root, "templates/consumer/project-agents.md");
  const text = fs.readFileSync(file, "utf8").replace(/\r\n/g, "\n");
  const open = text.indexOf(AGENT_PROTOCOL_OPEN);
  const close = text.indexOf(AGENT_PROTOCOL_CLOSE);
  if (open < 0 || close < 0 || close < open) {
    throw new Error(`templates/consumer/project-agents.md holds no ${AGENT_PROTOCOL_OPEN} region.`);
  }
  return text.slice(open, close + AGENT_PROTOCOL_CLOSE.length);
}

/** Formats persistence and extensions identically to AgentProtocol.PersistenceExtensions in C#. */
export function formatPersistenceExtensions(stacks: string[], extensions: string[]): string {
  const extText = extensions.length === 0 ? "none" : extensions.join(", ");
  if (stacks.includes("dotnet")) {
    return `postgresql with litepersist; extensions ${extText}`;
  }
  return `extensions ${extText}`;
}

/** Fill every placeholder of the region with its value, verbatim. */
export function renderAgentProtocol(region: string, values: AgentProtocolValues): string {
  let out = region;
  for (const entry of AGENT_PROTOCOL_PLACEHOLDERS) {
    out = out.split(entry.placeholder).join(values[entry.field]);
  }
  return out;
}

export const SITE_DEFAULT_SIZE = "small";
export const SITE_DEFAULT_SHAPE = "server";
export const SITE_DEFAULT_COMMAND = "dotnet litespec";

export function siteDefaultStacks(): string[] {
  const backend = backendStacks[0] ?? "";
  const frontend = frontendStacks.includes("svelte") ? "svelte" : (frontendStacks[0] ?? "");
  return frontend ? [backend, frontend] : [backend];
}

export function formatSelectionKey(shape: string, stacks: string[]): string {
  return stacks.length === 0 ? shape : `${shape}.${stacks.join(".")}`;
}

export function selectionValues(input: {
  size: string;
  shape: string;
  stacks: string[];
  extensions: string[];
}): AgentProtocolValues {
  return {
    packageVersion: version,
    size: input.size,
    shape: input.shape,
    stacks: input.stacks.length === 0 ? "none" : input.stacks.join(", "),
    persistenceExtensions: formatPersistenceExtensions(input.stacks, input.extensions),
    command: SITE_DEFAULT_COMMAND,
    handoverReadyGeneratedCode: HANDOVER_READY_GENERATED_CODE,
  };
}

export function siteDefaultValues(): AgentProtocolValues {
  const stacks = siteDefaultStacks();
  return selectionValues({
    size: SITE_DEFAULT_SIZE,
    shape: SITE_DEFAULT_SHAPE,
    stacks,
    extensions: [],
  });
}
