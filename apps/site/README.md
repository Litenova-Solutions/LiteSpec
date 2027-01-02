# litespec.dev

`apps/site/` is the static Astro site published at `https://litespec.dev`. It serves human-readable HTML documentation, the interactive Rules Explorer backed by compiled `docs/reference/rules.json`, and plain-text agent endpoints (`/llms.txt`, selection indexes, raw `.md` pages, and per-rule Markdown).

## Quick Start

Run every command from the repository root:

```bash
pnpm install
pnpm --dir apps/site test
pnpm run build:site
pnpm --dir apps/site preview
```

`pnpm run build:site` runs `scripts/build-site.mjs`, which builds the Astro static site into `apps/site/dist/`, writes `_redirects`, and builds the Pagefind search index.

## Navigation and Architecture

The site uses four top-level sections plus `Use with Agents`:

1. **Start** (`docs/start/`): Overview, Install, Quickstart, and Golden Slice.
2. **Architecture** (`docs/architecture/` and `docs/packs/svelte/`): Layers and Records, Intent, Behavior, Domain, Application, Persistence, WebApi, Verification, Analyzers, Svelte Frontend, Extensions, and Svelte Stack Pack.
3. **Rules** (`/<version>/rules/`): Interactive Rules Explorer (`rules.json`) with live search, engine filter (`Roslyn` / `CLI`), category filter, severity filter, CodeFix toggle, and dedicated HTML + `.md` reference pages for every compiled rule (`/<version>/rules/<id>/` and `/<version>/rules/<id>.md`).
4. **CLI & Agent** (`docs/cli/`, `docs/reference/`, `docs/maintain/`): Nine CLI commands, five MCP tools, reference formats, and maintainer commands.

## Key Modules

| Path | What It Owns |
|:---|:---|
| `src/lib/spec.ts` | Loads `litespec.manifest.yaml`, `docs/reference/pages.json`, Markdown files under `docs/`, selections, layers, and versioned URL helpers. |
| `src/lib/rules.ts` | Loads compiled `docs/reference/rules.json`, filters rules by `docPage`, computes neighbors, and renders plain-ASCII per-rule Markdown. |
| `src/lib/areas.ts` and `src/lib/nav.ts` | Defines the top-level groups, deterministic reading order, sidebar tree, breadcrumbs, and Previous / Next pager. |
| `src/lib/render-markdown.ts` | Markdown-to-HTML pipeline with Shiki light/dark highlighting, auto-linked `LSxxxx` rule codes, and `renderCodeSnippet`. |
| `src/lib/agent-protocol.ts` and `src/lib/agent-text.ts` | Renders the `<!-- generated:litespec -->` `AGENTS.md` block from `templates/consumer/project-agents.md` and builds `/llms.txt`, `/<version>/llms.txt`, and selection indexes. |
| `src/styles/site.css` | Palette, light and dark semantic tokens, page rail frame, header, footer, and primitives. No raw color values appear outside `site.css`. |

## Testing and Deployment

`pnpm --dir apps/site test` runs `node --test "src/**/*.test.ts"` covering `spec`, `rules`, `nav`, `agent-text`, `seo`, `trail`, and `pins`.

Cloudflare Workers serves `apps/site/dist/` as static assets (`wrangler.jsonc`), applying `public/_headers` (`noindex` on raw Markdown, `rules.json`, and `llms.txt`) and generated `_redirects` (`/latest` and `/<version>/` to `/<version>/start/overview/`).
