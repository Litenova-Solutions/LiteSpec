// Typed loader for docs/reference/rules.json, compiled directly from C# Roslyn
// descriptors and CLI finding codes by litespec-maintain rules.
import fs from "node:fs";
import path from "node:path";
import { pageByPath, pageUrl, root, ruleRawUrl, ruleUrl, version } from "./spec.ts";

export type RuleEngine = "roslyn" | "cli";

export interface RuleExamples {
  invalid: string;
  valid: string;
}

export interface ExecutableRule {
  id: string;
  engine: RuleEngine;
  category: string;
  severity: string;
  title: string;
  summary: string;
  guidance: string;
  hasCodeFix: boolean;
  analyzerClass?: string;
  docPage: string;
  examples?: RuleExamples;
}

export interface RulesCatalog {
  count: number;
  roslynCount: number;
  cliCount: number;
  codeFixCount: number;
  rules: ExecutableRule[];
}

export const rulesCatalog: RulesCatalog = (() => {
  const file = path.join(root, "docs/reference/rules.json");
  if (!fs.existsSync(file)) {
    throw new Error("docs/reference/rules.json is missing. Run: dotnet run --project apps/maintain/src/LiteSpec.Maintain -- rules");
  }
  return JSON.parse(fs.readFileSync(file, "utf8")) as RulesCatalog;
})();

/** Every compiled executable rule in deterministic catalog order. */
export const rules: ExecutableRule[] = rulesCatalog.rules;

/** Canonical lowercase URL slug for a rule ID (for example ls2104 or aggregate-part-drift). */
export function ruleSlug(rule: Pick<ExecutableRule, "id"> | string): string {
  return (typeof rule === "string" ? rule : rule.id).toLowerCase();
}

const bySlug = new Map(rules.map((rule) => [ruleSlug(rule), rule]));
const byExactId = new Map(rules.map((rule) => [rule.id, rule]));

/** Look up an executable rule by lowercase URL slug or exact ID. */
export function ruleBySlug(slugValue: string): ExecutableRule | undefined {
  return bySlug.get(slugValue.toLowerCase());
}

/** Look up an executable rule by exact canonical ID (such as LS2104). */
export function ruleById(id: string): ExecutableRule | undefined {
  return byExactId.get(id);
}

/** Distinct rule categories in alphabetical order. */
export function ruleCategories(): string[] {
  return [...new Set(rules.map((rule) => rule.category))].sort();
}

/** Distinct rule severities in priority order. */
export function ruleSeverities(): string[] {
  const order = ["Error", "Warning", "Info"];
  const found = new Set(rules.map((rule) => rule.severity));
  const ordered = order.filter((sev) => found.has(sev));
  for (const sev of [...found].sort()) {
    if (!ordered.includes(sev)) ordered.push(sev);
  }
  return ordered;
}

/** All compiled rules whose owning documentation guide matches docPath (for example architecture/domain). */
export function rulesForDocPage(docPath: string): ExecutableRule[] {
  return rules.filter((rule) => rule.docPage === docPath);
}

/** Resolve the owning documentation guide URL and title for a rule. */
export function ruleDocGuide(rule: ExecutableRule): { title: string; url: string } | null {
  const page = pageByPath(rule.docPage);
  if (!page) return null;
  return { title: page.title, url: pageUrl(page) };
}

/** Neighboring rules in catalog order for Previous / Next links. */
export function ruleNeighbors(rule: ExecutableRule): { prev: ExecutableRule | null; next: ExecutableRule | null } {
  const index = rules.findIndex((candidate) => candidate.id === rule.id);
  return {
    prev: index > 0 ? rules[index - 1] : null,
    next: index >= 0 && index < rules.length - 1 ? rules[index + 1] : null,
  };
}

/** Render one executable rule as plain ASCII Markdown for /<version>/rules/<id>.md. */
export function ruleMarkdown(rule: ExecutableRule): string {
  const guide = ruleDocGuide(rule);
  const lines: string[] = [
    `# ${rule.id}: ${rule.title}`,
    "",
    `- **Engine:** ${rule.engine === "roslyn" ? "Roslyn analyzer" : "CLI check"}`,
    `- **Category:** ${rule.category}`,
    `- **Severity:** ${rule.severity}`,
    `- **Automated CodeFix:** ${rule.hasCodeFix ? "Yes" : "No"}`,
  ];
  if (rule.analyzerClass) {
    lines.push(`- **Analyzer class:** \`${rule.analyzerClass}\``);
  }
  if (guide) {
    lines.push(`- **Architecture guide:** [${guide.title}](https://litespec.dev${guide.url})`);
  }
  lines.push(
    `- **Inspect locally:** \`dotnet litespec explain ${rule.id}\``,
    `- **HTML reference:** https://litespec.dev${ruleUrl(rule.id)}`,
    `- **Raw Markdown:** https://litespec.dev${ruleRawUrl(rule.id)}`,
    "",
    "## Summary",
    "",
    rule.summary,
    "",
    "## Diagnostic Guidance",
    "",
    rule.guidance,
  );
  if (rule.examples) {
    lines.push(
      "",
      "## Examples",
      "",
      "### Invalid",
      "",
      "```csharp",
      rule.examples.invalid,
      "```",
      "",
      "### Valid",
      "",
      "```csharp",
      rule.examples.valid,
      "```",
    );
  }
  lines.push("", `Compiled from LiteSpec ${version} executable rule metadata.`);
  return `${lines.join("\n")}\n`;
}
