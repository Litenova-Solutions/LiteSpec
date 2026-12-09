// The sitemap: every HTML page of the release, with its last change date from git.
// Raw Markdown, llms.txt indexes, layer bundles and schemas are for agents and stay out.
// The Block Registry catalog and its per-block pages are HTML pages built from
// registry/, so they stay in; preview pages and the per-item JSON documents
// under /<version>/r/ stay out.
import type { APIRoute } from "astro";
import { registryBlockUrl, registryCatalogUrl } from "../lib/areas";
import { loadRegistry } from "../lib/registry";
import { htmlPath, pages, pageUrl, standardUrl, version } from "../lib/spec";
import { absoluteUrl, buildDate, lastModified } from "../lib/seo";

export const GET: APIRoute = () => {
  const fallback = buildDate();
  const entries: { path: string; modified: string }[] = [
    { path: "/", modified: lastModified("apps/site/src/pages/index.astro") ?? fallback },
    { path: `/${version}/select/`, modified: lastModified("apps/site/src/components/SelectForm.astro") ?? fallback },
    { path: standardUrl(), modified: lastModified("apps/site/src/pages/[version]/standard/index.astro") ?? fallback },
    { path: registryCatalogUrl(), modified: lastModified("registry/registry.json") ?? fallback },
    ...loadRegistry().items.map((item) => ({
      path: registryBlockUrl(item.name),
      modified: lastModified(item.files[0]?.path ?? "registry/registry.json") ?? fallback,
    })),
    ...pages
      .filter((page) => htmlPath(page) !== "")
      .map((page) => ({ path: pageUrl(page), modified: lastModified(page.file) ?? fallback })),
  ];
  const urls = entries
    .map((entry) =>
      [
        "  <url>",
        `    <loc>${absoluteUrl(entry.path)}</loc>`,
        `    <lastmod>${entry.modified}</lastmod>`,
        "  </url>",
      ].join("\n"),
    )
    .join("\n");
  const body = `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${urls}\n</urlset>\n`;
  return new Response(body, { headers: { "Content-Type": "application/xml; charset=utf-8" } });
};
