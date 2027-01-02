# Templates

`templates/` holds the runnable Storefront starter, consumer seed templates, project presets, agent skills, and page seeds used by `litespec init`, `litespec sync`, and `litespec-maintain validate`.

## What It Holds

| Folder | Purpose |
|:---|:---|
| `bootstrap/dotnet-svelte/` | Single canonical starter workspace modeled on Storefront `Ordering` (.NET 11, PostgreSQL 18, LitePersist, LiteBus 8.3+, LiteVerify, Minimal APIs, Svelte 5, Tailwind CSS v4, Playwright). |
| `consumer/` | Starting templates for `.litespec/project.yaml`, `AGENTS.md` (`project-agents.md`), record types, and glossary files, indexed by [consumer/README.md](consumer/README.md). |
| `presets/` | Project shape presets (`dotnet-svelte.yaml` and `records.yaml`) merged by `litespec init`. |
| `skill/` | Agent skills synced into `.agents/skills/` (`litespec`, `litespec-domain-design`, `litespec-application-design`, `litespec-webapi-design`, `litespec-verification-design`, `litespec-svelte-design`) plus the repo-internal `rewrite-docs` skill. |
| `standard/` | Seed templates checked by `litespec-maintain validate`. |

## Quick Start

Initialize a Storefront workspace in a clean folder from the repository root:

```bash
dotnet run --project apps/cli/src/LiteSpec.Cli -- init --preset dotnet-svelte --size small --bootstrap --name Storefront --root /tmp/storefront
```

`litespec init` merges the preset over `consumer/project.yaml`, stamps `reviewedLiteSpecVersion` from `litespec.manifest.yaml`, copies `bootstrap/dotnet-svelte/` when `--bootstrap` is passed, replaces `__PROJECT__` placeholders, and runs `litespec sync`. An existing `.litespec/project.yaml` is never overwritten.

## How to Change Templates Safely

- Keep every record template in `consumer/` valid against [record.schema.yaml](../schemas/record.schema.yaml), with author-supplied fields written as `<placeholder>` values, and keep [consumer/README.md](consumer/README.md) in exact one-to-one parity with shipped files.
- Keep `bootstrap/dotnet-svelte/` building with zero warnings under `LiteSpec.Analyzers`, passing `Storefront.Ordering.Verification` on LiteVerify, and exiting 0 on `litespec sync --check` and `litespec check`.
- Keep all package pins in `bootstrap/dotnet-svelte/` aligned with `litespec.manifest.yaml`.
- Run `litespec-maintain validate` and `LiteSpec.Maintain.Verification` after any template or starter edit.

## Limits

- `litespec init` never overwrites an existing `.litespec/project.yaml`.
- `<placeholder>` values mark required author input; `litespec check` rejects committed records that still hold placeholders.
