// Renders one documentation page from Markdown to HTML for litespec.dev:
// Shiki syntax highlighting (dual light/dark themes), relative docs link rewriting,
// inline SVG diagrams, trail diagrams, accessible scrollable tables, inline linking
// of LSxxxx rule IDs to /<version>/rules/<id>/, and inline linking of UI Registry slugs.
import { createMarkdownProcessor, type MarkdownRenderer } from "@astrojs/markdown-remark";
import path from "node:path";
import { escape } from "./html";
import { pageByFile, pageUrl, ruleUrl, slug, version, type Page } from "./spec";
import { loadRegistry } from "./registry";
import { ruleById } from "./rules";
import { decorateCodeBlocks } from "./code-blocks";
import { inlineDiagrams } from "./diagrams";
import { parseTrail, renderTrail } from "./trail";

let processor: MarkdownRenderer | null = null;

async function renderer(): Promise<MarkdownRenderer> {
  if (!processor) {
    processor = await createMarkdownProcessor({
      syntaxHighlight: { type: "shiki", excludeLangs: ["trail"] },
      shikiConfig: { themes: { light: "github-light-default", dark: "github-dark-default" }, defaultColor: false, wrap: false },
      smartypants: false,
    });
  }
  return processor;
}

export interface TocEntry {
  depth: 2 | 3;
  text: string;
  id: string;
}

export interface RenderedPage {
  html: string;
  intro: string;
  toc: TocEntry[];
  meta: { label: string; value: string }[];
}

function stripTags(value: string): string {
  return value.replace(/<[^>]*>/g, "");
}

function unescape(value: string): string {
  return value
    .replace(/&#x27;/g, "'")
    .replace(/&#39;/g, "'")
    .replace(/&quot;/g, '"')
    .replace(/&gt;/g, ">")
    .replace(/&lt;/g, "<")
    .replace(/&amp;/g, "&");
}

function styleTables(html: string): string {
  return html.replace(/<table>([\s\S]*?)<\/table>/g, (_match, inner: string) => {
    const scoped = inner
      .replace(/<thead>[\s\S]*?<\/thead>/, (head) => head.replace(/<th(\s[^>]*)?>/g, (_m, attrs: string = "") => `<th scope="col"${attrs}>`))
      .replace(/<tbody>[\s\S]*?<\/tbody>/, (body) => body.replace(/<th(\s[^>]*)?>/g, (_m, attrs: string = "") => `<th scope="row"${attrs}>`));
    const columns = [...inner.matchAll(/<th[^>]*>([\s\S]*?)<\/th>/g)].map((m) => m[1].replace(/<[^>]+>/g, "").trim()).filter((name) => name !== "");
    const label = columns.length > 0 ? `Table with columns ${columns.join(", ")}` : "Table";
    return `<div class="table-wrap" role="region" tabindex="0" aria-label="${label}"><table>${scoped}</table></div>`;
  });
}

function rewriteLinks(html: string, page: Page): string {
  return html.replace(/<a href="([^"]*)">/g, (match, raw: string) => {
    const href = unescape(raw);
    if (href.startsWith("#") || /^(https?:|mailto:)/.test(href) || href === "") return match;
    const hash = href.indexOf("#");
    const target = hash < 0 ? href : href.slice(0, hash);
    const anchor = hash < 0 ? "" : href.slice(hash);
    if (!target.endsWith(".md")) return match;
    const resolved = path.posix.normalize(path.posix.join(path.posix.dirname(page.file), target));
    const found = pageByFile(resolved);
    if (!found) return match;
    return `<a href="${escape(pageUrl(found) + anchor)}">`;
  });
}

let registryItemNames: Set<string> | null = null;

function loadRegistryItemNames(): Set<string> {
  if (registryItemNames === null) {
    try {
      registryItemNames = new Set(loadRegistry().items.map((item) => item.name));
    } catch {
      registryItemNames = new Set();
    }
  }
  return registryItemNames;
}

/** Links inline code slugs naming UI Registry blocks or executable LSxxxx rules to their dedicated pages. */
function linkInlineTokens(html: string): string {
  const names = loadRegistryItemNames();
  return html
    .split(/(<pre\b[^>]*>[\s\S]*?<\/pre>|<a\b[^>]*>[\s\S]*?<\/a>)/g)
    .map((part, index) => {
      if (index % 2 === 1) return part;
      let out = part.replace(/<code>(LS\d{4})<\/code>/g, (match, id: string) =>
        ruleById(id) ? `<a href="${ruleUrl(id)}"><code>${id}</code></a>` : match,
      );
      if (names.size > 0) {
        out = out.replace(/<code>(litespec-[a-z0-9-]+)<\/code>/g, (match, slugName: string) =>
          names.has(slugName) ? `<a href="/${version}/ui-registry/${slugName}/"><code>${slugName}</code></a>` : match,
        );
      }
      return out;
    })
    .join("");
}

const headingPattern = /<h([1-6])[^>]*>([\s\S]*?)<\/h\1>/g;
const introMarker = "<!--page-intro-->";
const introEnd = "<!--/page-intro-->";

function wrapIntro(html: string): string {
  const start = html.indexOf(introMarker);
  if (start < 0) return html;
  const end = html.indexOf("<h2", start);
  const stop = end < 0 ? html.length : end;
  return html.slice(0, stop) + introEnd + html.slice(stop);
}

function splitIntro(html: string): { intro: string; body: string } {
  const start = html.indexOf(introMarker);
  const end = html.indexOf(introEnd);
  if (start < 0 || end < start) return { intro: "", body: html };
  return { intro: html.slice(start + introMarker.length, end).trim(), body: html.slice(0, start) + html.slice(end + introEnd.length) };
}

function splitMeta(body: string): { meta: { label: string; value: string }[]; rest: string } {
  const meta: { label: string; value: string }[] = [];
  let rest = body;
  for (;;) {
    const paragraph = /^\s*<p>(<strong>(?:Stack|Concern):<\/strong>[\s\S]*?)<\/p>/.exec(rest);
    if (!paragraph) return { meta, rest };
    for (const pair of paragraph[1].matchAll(/<strong>(Stack|Concern):<\/strong>([\s\S]*?)(?=<strong>(?:Stack|Concern):<\/strong>|$)/g)) {
      meta.push({ label: pair[1], value: pair[2].trim() });
    }
    rest = rest.slice(paragraph[0].length);
  }
}

function collectTrails(markdown: string): string[] {
  const blocks: string[] = [];
  let inFence: string | null = null;
  let fenceText: string[] = [];
  for (const line of markdown.split("\n")) {
    const fence = /^(\s*```)(.*)$/.exec(line);
    if (fence) {
      if (inFence === null) {
        inFence = fence[2].trim();
        fenceText = [];
      } else {
        if (inFence === "trail") blocks.push(fenceText.join("\n"));
        inFence = null;
      }
      continue;
    }
    if (inFence !== null) fenceText.push(line);
  }
  return blocks;
}

function renderTrails(html: string, page: Page): string {
  const blocks = collectTrails(page.markdown);
  if (blocks.length === 0) return html;
  let index = 0;
  return html.replace(/<pre><code class="language-trail">[\s\S]*?<\/code><\/pre>/g, (match) => {
    const text = blocks[index++];
    if (text === undefined) return match;
    const { trail, errors } = parseTrail(text);
    return errors.length > 0 ? match : renderTrail(trail);
  });
}

export async function renderPage(page: Page): Promise<RenderedPage> {
  const { code } = await (await renderer()).render(page.markdown);
  const used = new Map<string, number>();
  const toc: TocEntry[] = [];

  const unique = (id: string): string => {
    const seen = used.get(id) ?? 0;
    used.set(id, seen + 1);
    return seen === 0 ? id : `${id}-${seen + 1}`;
  };

  let firstH1 = true;
  let html = code.replace(headingPattern, (_match, depth: string, inner: string) => {
    const text = unescape(stripTags(inner)).replace(/\s+\{#[^}]+\}\s*$/, "").trim();
    const id = unique(slug(text));
    const level = Number(depth);
    if (level === 1 && firstH1) {
      firstH1 = false;
      return introMarker;
    }
    const display = text.replace(/`/g, "").replace(/\s+/g, " ");
    if (level === 2) toc.push({ depth: 2, text: display, id });
    if (level === 3) toc.push({ depth: 3, text: display, id });
    return `<h${level} id="${escape(id)}">${inner}<a class="anchor" href="#${escape(id)}" aria-label="Link to this section" data-pagefind-ignore>#</a></h${level}>`;
  });

  html = wrapIntro(html);
  html = rewriteLinks(html, page);
  html = inlineDiagrams(html, page);
  html = renderTrails(html, page);
  html = styleTables(html);
  html = decorateCodeBlocks(html);
  html = linkInlineTokens(html);
  const { intro, body } = splitIntro(html);
  const lead = splitMeta(intro);
  const { meta, rest } = splitMeta(body);
  return { html: rest, intro: lead.rest.trim(), toc, meta: [...lead.meta, ...meta] };
}

/** Highlight a code snippet (C#, YAML, bash) using the shared dual-theme Shiki renderer. */
export async function renderCodeSnippet(code: string, lang = "csharp"): Promise<string> {
  const fence = code.includes("```") ? "~~~~" : "```";
  const md = `${fence}${lang}\n${code.replace(/\n$/, "")}\n${fence}\n`;
  const { code: html } = await (await renderer()).render(md);
  return decorateCodeBlocks(html);
}

export async function renderFragment(page: Page, markdown: string): Promise<string> {
  if (markdown === "") return "";
  const { code } = await (await renderer()).render(markdown);
  const withoutParagraph = code.replace(/^\s*<p>([\s\S]*?)<\/p>\s*$/g, "$1").trim();
  return linkInlineTokens(rewriteLinks(withoutParagraph, page));
}
