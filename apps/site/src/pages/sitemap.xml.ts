// The sitemap: every HTML page of the release, including compiled rule pages
// and UI Registry block pages, with last change dates from git.
import type { APIRoute } from "astro";
import { registryBlockUrl, registryCatalogUrl } from "../lib/areas";
import { loadRegistry } from "../lib/registry";
import { rules } from "../lib/rules";
import { htmlPath, pages, pageUrl, rulesUrl, ruleUrl, version } from "../lib/spec";
import { absoluteUrl, buildDate, lastModified } from "../lib/seo";

export const GET: APIRoute = () => {
  const fallback = buildDate();
  const rulesModified = lastModified("docs/reference/rules.json") ?? fallback;
  const entries: { path: string; modified: string }[] = [
    { path: "/", modified: lastModified("apps/site/src/pages/index.astro") ?? fallback },
    { path: `/${version}/select/`, modified: lastModified("apps/site/src/components/SelectForm.astro") ?? fallback },
    { path: rulesUrl(), modified: rulesModified },
    ...rules.map((rule) => ({
      path: ruleUrl(rule.id),
      modified: rulesModified,
    })),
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
