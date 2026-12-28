# LiteSpec Agent Protocol

Read this file before changing the LiteSpec repository. It maps the workspace, states the non-negotiable factory rules, and lists the exact verification commands.

## Repository Map

| Path | Holds |
|:---|:---|
| `docs/` | Start guides, architecture guides, CLI docs, Svelte pack (`docs/packs/svelte/`), and generated `rules.json`, `rules.md`, `pages.json` |
| `schemas/` | YAML schemas for manifest, project file, records, glossary, and check output |
| `litespec.manifest.yaml` | Shipped release version, stacks, shapes, extensions, and package pins |
| `apps/model/` | `LiteSpec.Model`, `LiteSpec.Model.Roslyn`, `LiteSpec.CommandLine`, `LiteSpec.Standards`, and `LiteSpec.Model.Verification` |
| `apps/analyzers/` | `LiteSpec.Analyzers`, `LiteSpec.Analyzers.CodeFixes`, and `LiteSpec.Analyzers.Verification` |
| `apps/workspace/`, `apps/codegen/`, `apps/checks/`, `apps/mcp/`, `apps/cli/` | Modular NativeAOT `litespec` CLI, warm model server, daemon, and `LiteSpec.Cli.Verification` |
| `apps/maintain/` | `litespec-maintain` (`rules`, `validate`, `publish-local`) and `LiteSpec.Maintain.Verification` |
| `apps/eslint-plugin/` | `@litespec/eslint-plugin` for Svelte 5 and TanStack Query |
| `apps/registry/`, `registry/` | Copy-in Svelte UI Registry blocks, manifest, and Preview app |
| `apps/site/` | Astro documentation site and Rules Explorer (`litespec.dev`) |
| `templates/` | Runnable starter (`templates/bootstrap/dotnet-svelte/`), consumer templates, presets, and agent skills |

## Factory Rules

1. **Rule-as-Code single source:** Canonical rules live in C# (`LSxxxx` Roslyn analyzers and kebab-case CLI finding codes) and generate `RoslynRuleCatalog.generated.cs`, `.globalconfig`, `docs/reference/rules.json`, `docs/reference/rules.md`, and `docs/reference/pages.json` via `litespec-maintain rules`.
2. **One official stack:** `.NET 11`, `PostgreSQL 18`, `LitePersist`, `LiteBus 8.3+`, `LiteVerify`, vertical-slice Minimal APIs, and `Svelte 5` with `Tailwind CSS v4`, `shadcn-svelte`, and `UI Registry`.
3. **Concept-first .NET modules:** Domain uses `States/`, `Events/`, `Exceptions/`, and PascalCase concept folders (no `ValueObjects/`, `Values/`, or `Entities/`); Application uses flat `Application/<Aggregate>/<UseCase>/`; module options live in root `Options/` (`public sealed`, `SectionName`, `.ValidateOnStart()`); LitePersist maps and repositories co-locate in `Infrastructure/Persistence/<Aggregate>/`; WebApi uses flat `WebApi/<Aggregate>/<UseCase>/` slices.
4. **Zero proprietary consumer names:** Use `Storefront` (or the library example) everywhere in LiteSpec.
5. **Single-pass plain ASCII prose:** Follow [WRITING.md](WRITING.md): keyboard ASCII only, Title Case headings, present tense, one line per paragraph (at most 120 words).

## Command and MCP Surface

- **CLI (`10` commands):** `init`, `record` (`new|rename|query|edges|rules`), `sync`, `check`, `explain`, `verify`, `ui` (`registry list|show|add|diff|upgrade`), `serve`, `daemon` (`start|status|stop`), and `hook` (`post-edit|pre-stop`).
- **MCP (`5` tools, 40,000-character cap):** `litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, and `litespec_explain_rule`.
- **Maintainer (`3` commands):** `rules`, `validate`, and `publish-local`.

## Authoring and Verification Workflow

```bash
dotnet build LiteSpec.slnx -v minimal
dotnet run --no-build --project apps/maintain/src/LiteSpec.Maintain -- rules --check
dotnet run --no-build --project apps/maintain/src/LiteSpec.Maintain -- validate
dotnet run --no-build --project apps/model/tests/LiteSpec.Model.Verification
dotnet run --no-build --project apps/analyzers/tests/LiteSpec.Analyzers.Verification
dotnet run --no-build --project apps/cli/tests/LiteSpec.Cli.Verification
dotnet run --no-build --project apps/maintain/tests/LiteSpec.Maintain.Verification
```

For web changes, also run `pnpm --dir apps/site test && pnpm --dir apps/site build`, `pnpm --dir apps/eslint-plugin test`, or `pnpm --dir apps/registry test:unit`.

## Authoritative References

- [WRITING.md](WRITING.md)
- [CONTRIBUTING.md](CONTRIBUTING.md)
- [Documentation Index](docs/README.md)
- [Executable Rules](docs/reference/rules.md)
- [Maintainer Guide](docs/maintain/README.md)

<!-- fuse:begin -->
## Fuse

This repository uses [Fuse](https://fuse.codes) to check .NET changes. Use `fuse check [paths...]`, `fuse build`, and `fuse test` for incremental verification during edits.
<!-- fuse:end -->
