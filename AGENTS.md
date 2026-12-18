# LiteSpec Agent Protocol

Read this file before you change the LiteSpec repository or a consumer application. The pages it links own every rule; this file only maps the repository and names the commands.

## What This Repository Is

LiteSpec is a closed-world agentic software factory: standards, schemas, a CLI, Roslyn analyzers, an ESLint plugin, a UI Registry, and starter templates. Humans own business research, Intent records, product decisions, and factory standards. Parallel AI agents produce Behavior, Implementation, and Proof artifacts from those decisions. `docs/core/principles.md` is authoritative. Where this file and a linked page disagree, the linked page wins.

## Repository Map

| Path | Holds |
|:---|:---|
| `docs/` | Standards pages and the provision index source |
| `schemas/` | Record and project schemas |
| `litespec.manifest.yaml` | Stacks, shapes, extensions, pinned versions |
| `apps/model/` | Shared rule library |
| `apps/analyzers/` | Roslyn analyzers |
| `apps/cli/` | The `litespec` CLI and book |
| `apps/maintain/` | `litespec-maintain` validator and provision index |
| `apps/eslint-plugin/` | ESLint plugin |
| `apps/registry/` | UI Registry Preview |
| `registry/` | UI Registry items and manifest |
| `templates/bootstrap/` | Starter templates |
| `templates/skill/` | Project skill templates |

## Factory Law

1. One contract across docs, schemas, templates, CLI, and analyzers. Change every instance in one change.
2. Closed whitelists, fail loud, resolved Roslyn and syntax-tree semantics. No substring scans, no silent skip.
3. Zero proprietary consumer names or domain vocabulary in LiteSpec. Examples: Claimwick or the library product only.
4. Sealed generated code stays outside the eight hand-written slots. Nobody hand-edits a `*.generated.*` file.
5. Plain keyboard ASCII and literal prose per `WRITING.md`. Title Case headings, one line per paragraph.

## Eight Hand-Written Slots

Four explicit partial hooks, then four pure hand-written slots. Every other generated type is sealed and non-partial.

| Slot | Name | Where |
|:---|:---|:---|
| 1 | Aggregate Root Behavior | `Domain/{Aggregates}/{Root}.cs` partial hook |
| 2 | Custom Cross-Field Validation | `{UseCase}Validator.cs` partial hook |
| 3 | Custom Non-Declarative Handler | `{UseCase}Handler.cs` when `customHandler: true` |
| 4 | Custom Module Adapter Wiring | `{Module}Module.cs` partial hook |
| 5 | Domain Entities, Values, Policies, and Rare Domain Services | `Domain/{Aggregates}/Entities/`, `Values/`, `Policies/` |
| 6 | Complex Read-Model Projections and SQL Readers | `ReadModels/{Plural}/Projections/`, `ReadModelMappings/` |
| 7 | External Adapters, Migrations, and Schema Upcasters | `Infrastructure/{Port}/`, `Migrations/`, `Upgrades/` |
| 8 | Custom UI Domain Widgets and Non-Declarative Proofs | `apps/web/src/lib/components/product/`, test projects |

## Surface Reference

CLI commands: `init`, `record`, `sync`, `check`, `verify`, `ui`, `book`, `serve`, plus internal `hook`. Subcommands: `record new|rename|query|edges|rules`, `sync --check|--scaffold`, `check --since|--review`, `ui registry ...`. Verify flags: `--probes`, `--adversarial`, `--persistence`, `--production`, `--ui`, `--explore`. MCP tools from `litespec serve`: `litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`.

## Authoring and Verification Workflow

In this repository, run the CLI with `dotnet run --project apps/cli/src/LiteSpec.Cli -- <command>`. Before editing, run `litespec rules <path>` and read the full pages it cites. Keep work inside the task paths. Build with `dotnet build LiteSpec.slnx`. Run tests for the classes you changed, never the full suite by default. Write the provision index with `dotnet run --project apps/maintain/src/LiteSpec.Maintain -- provisions`. Validate with `dotnet run --project apps/maintain/src/LiteSpec.Maintain -- validate` and `git diff --check`. Web gates: `pnpm --dir apps/eslint-plugin test` and `pnpm --dir apps/registry test:unit` for the areas you changed. Report each command, its result, what it covered, and every check you skipped with the reason.

## Authoritative References

- [WRITING.md](WRITING.md)
- [CONTRIBUTING.md](CONTRIBUTING.md)
- [Principles](docs/core/principles.md)
- [Authoring](docs/core/authoring.md)
- [Maintaining](docs/core/maintaining.md)
- [Designing](docs/core/designing.md)
- [Provision Index](docs/reference/provisions.md)
