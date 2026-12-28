// The documentation groups and top-level sections of litespec.dev:
// Start, Architecture, Rules, CLI & Agent, and UI Registry.
import type { IconName } from "./icons.ts";
import { pages, rulesUrl, version, type Page } from "./spec.ts";

export interface Group {
  key: string;
  label: string;
  icon: IconName;
  /** The first folders under docs/ this group holds, such as architecture. */
  areas: string[];
}

export const groups: Group[] = [
  { key: "start", label: "Start", icon: "start", areas: ["start"] },
  { key: "architecture", label: "Architecture", icon: "core", areas: ["architecture", "packs"] },
  { key: "cli", label: "CLI & Agent", icon: "terminal", areas: ["cli", "reference", "maintain"] },
];

export const rulesLabel = "Rules";
export const registryLabel = "UI Registry";

/** The URL of the Rules Explorer: /7.0.0/rules/ */
export function rulesExplorerUrl(): string {
  return rulesUrl();
}

/** The URL of the UI Registry catalog: /7.0.0/ui-registry/ */
export function registryCatalogUrl(): string {
  return `/${version}/ui-registry/`;
}

/** The URL of one UI Registry block page: /7.0.0/ui-registry/litespec-data-table/ */
export function registryBlockUrl(name: string): string {
  return `/${version}/ui-registry/${name}/`;
}

export function groupOf(area: string): Group {
  return groups.find((group) => group.areas.includes(area)) ?? { key: area, label: areaLabel(area), icon: "file", areas: [area] };
}

const AREA_LABELS: Record<string, string> = {
  start: "Start",
  architecture: "Architecture",
  packs: "Svelte Stack Pack",
  cli: "CLI Commands",
  reference: "Reference",
  maintain: "Maintainer Tool",
};

/** The display label of one docs area. */
export function areaLabel(area: string): string {
  return AREA_LABELS[area] ?? area.charAt(0).toUpperCase() + area.slice(1);
}

const byFile = new Map(pages.map((page) => [page.file, page]));

/** A folder's overview page: its README, stack page, or sibling page. */
export function folderOverview(dir: string): Page | undefined {
  return byFile.get(`${dir}/README.md`) ?? byFile.get(`${dir}/stack.md`) ?? byFile.get(`${dir}.md`);
}

/** A group's overview page: the README of the first of its areas that has one. */
export function groupOverview(group: Group): Page | undefined {
  for (const area of group.areas) {
    const readme = byFile.get(`docs/${area}/README.md`);
    if (readme) return readme;
  }
  return undefined;
}

/** The label of a folder below a group: a stack folder takes its stack's name. */
export function folderLabel(dir: string): { label: string; stack: boolean } {
  const stack = byFile.get(`${dir}/stack.md`);
  if (stack) return { label: stack.title.replace(/ Stack$/, ""), stack: true };
  const name = dir.slice(dir.lastIndexOf("/") + 1);
  if (name === "ext") return { label: "Extensions", stack: false };
  return { label: name.charAt(0).toUpperCase() + name.slice(1), stack: false };
}

/** A page's display name where it appears without its group around it. */
export function pageName(page: Page): string {
  if (page.style !== "index" || !page.file.endsWith("/README.md")) return page.title;
  const dir = page.file.slice(0, -"/README.md".length);
  const isArea = dir.split("/").length === 2;
  const label = isArea ? areaLabel(page.area) : folderLabel(dir).label;
  return `${label} ${page.title}`;
}
