# Release Manifest Reference

`litespec.manifest.yaml` at the root of the LiteSpec repository defines the shipped release version, available stacks, shapes, extensions, runtime versions, package pins, and UI baseline. It is validated against `schemas/litespec-manifest.schema.yaml`.

## Top-Level Sections

| Key | Purpose |
|:---|:---|
| `schemaVersion` | Exact manifest contract version (`6`). |
| `version` | Published LiteSpec release (`7.0.0`). |
| `name` | Tool identifier (`litespec`). |
| `agentsEntry` | Entry agent context file (`AGENTS.md`). |
| `stacks` | Available stacks (`dotnet` at `docs/architecture`, `svelte` at `docs/packs/svelte`) with `kind` (`backend` or `frontend`). |
| `shapes` | Available project shapes (`server`, `client-only`, `records-only`) and backend architecture pages for `client-only` projects. |
| `extensions` | Shipped extensions (`delivery`, `ai-mcp`, `realtime`, `public-surfaces`), their docs path, `activationScope`, and owned `registryItems`. |
| `stack` | Baseline runtime versions (`.NET 11`, `PostgreSQL 18`, Node, pnpm). |
| `packages.nuget` | Supported NuGet package pins (`LitePersist.*`, `LiteBus.*`, `LiteVerify.*`, `LiteSpec.Analyzers`, ASP.NET Core 11, OpenTelemetry, Testcontainers). |
| `packages.npm` | Supported npm package pins (Svelte 5, SvelteKit, Tailwind CSS v4, shadcn-svelte, TanStack Query, Zod, HeyAPI, Playwright, Vitest). |
| `uiBaseline` | Upstream UI foundation (`shadcn-svelte`, `tailwindcss-v4`, `bits-ui`, CSS variables enabled, neutral theme). |

## Version Pin Semantics

- Exact pin (`7.0.0`): requires exact string equality.
- Major wildcard (`11.x`): requires matching major version and stable release (no prerelease suffix).
- Minor floor (`8.3+`): requires matching major version with minor greater than or equal to the floor.
- Minor wildcard (`0.x`): matches any stable `0.*` release.
