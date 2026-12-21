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
6. Handover-ready generated source code (`docs/core/principles.md#generate-handover-ready-enterprise-source-code`): manufacture idiomatic, high-cohesion DDD, CQRS, and LiteBus files that a human team can own offline without LiteSpec or AI. Keep one architectural concern per file (`Inputs/`, `Outputs/`, `Definitions/*`, `*Validator`, `*Parser`/`*Parsed`, separated wiring); fix YAML explicitness and renderer precision rather than collapsing or deleting generated boundaries to reduce file count.
7. Folder structure is a core, non-negotiable contract of the software factory in LiteSpec v7, not a guideline or suggestion. Drift from declared folders, including placing domain exceptions outside their folder or nesting types, is a hard failure.
8. Every `DomainException` subclass exists only as a top-level, non-partial, `sealed class` generated file in `Domain/{Aggregate}/Exceptions/{Root}{Refusal}DomainException.generated.cs`. `Exceptions/` is flat and generated-only with zero subfolders, zero hand-written exception files, and zero nested or inline `*DomainException` classes inside aggregates, builders, services, value objects, or transitions. `LS1006` and `ClosedFolderDomainChecks` enforce this contract.
9. Strict canonical naming applies in LiteSpec v7 with no short-name or `clrType` override flexibility. Naming and folder rules stay strict and rigid in v7, and flexibility overrides are deferred to later versions once strict baselines prove out.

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

<!-- fuse:begin -->
## Fuse

This repository uses [Fuse](https://fuse.codes) to check .NET changes. Its hooks run on their own; these commands are for when you need them.

Day to day

- After each edit, the post-edit hook reports the compiler errors that edit introduced. Fix them before you move on.
- `fuse check` reports the errors the working tree has that HEAD does not, across the files a changed declaration reaches.
- `fuse check <paths>` checks only the changed files under the named files, directories or patterns and what they reach. `--brief` adds a repair packet to each error.
- `fuse check` names the changed non-C# files, which the repository's other gates cover.
- `fuse test` runs the tests your changes affect. `dotnet test` is rewritten to it, and `fuse test --all` runs every test.
- `fuse test --all --project <path>` and `fuse test --all --solution <path>` run every test in one project or solution.
- `fuse test` leaves out the test projects that need a container runtime when none answers. Start Docker or Podman to run them.
- `fuse build` replaces `dotnet build`: it prints only the errors, and waits for another agent's build instead of colliding with it.
- `fuse build <same arguments> --all-errors` replays every error from the finished build. `fuse build --changed` builds only the projects that own changed files and their dependents.
- After editing a `.csproj` file or `Directory.Packages.props`, run `dotnet restore` (or `fuse build`). Fuse never restores, and reloads once `obj/project.assets.json` updates.

Navigate and refactor

- `fuse outline <paths...>` prints the declarations in files, directories or patterns. `--types` prints one line per type, `--project <name>` outlines one project.
- `fuse refs --at <path:line:col>` (or `--symbol <name>`) prints where a symbol is defined, implemented and referenced.
- `fuse refactor` previews `rename`, `move`, `adjust-namespaces`, `fix-usings` and `batch` without editing anything. Add `--apply` to write the previewed changes.
- `fuse fix [paths...]` previews deterministic auto-fixes for introduced compiler errors (missing or unused usings, interface stubs, unambiguous member typos, `async` signatures). Add `--apply` to write the verified fixes. `fuse gate --autofix` runs the same fixes for a session, then rechecks.
- `fuse brief <paths...>` prints a byte-budgeted context pack for a worker slice: owned files and projects, referenced type outlines, test fixtures, and active frozen guards.
- `fuse partition [paths...]` splits files into conflict-free parallel worker slices and execution waves, and can emit session and guard files.
- `fuse judge --combine <patch-or-worktree...>` evaluates candidates together in memory. Add `--bisect` to isolate the clean subset when the combination has errors, and `--test` to run affected tests on a clean combination before writing anything.

Several agents

- Subagents with hooks are isolated automatically: each is told only the errors its own edits cause.
- A worker without hooks registers with `fuse session begin <name> --paths <paths...> --pid <pid>`, which the launcher runs for it.
- Check a worker with `fuse gate --session <name>`, list sessions with `fuse session list`, and end a worker with `fuse session end <name>`.
- A worker without hooks sets `FUSE_SESSION=<name>` before `fuse check`, `fuse test` or `fuse mcp`, so it is told only its own errors. A check that names files credits them to it.
- An orchestrator sets `FUSE_SESSION=judge` for its checks after workers finish.
- Parallel workers verify with `fuse gate --session <name>` (add `--autofix` for unambiguous fixes and `--test` for affected tests) or `fuse check <paths>`, and use coalesced `fuse build` when a build is needed. Do not loop raw `dotnet build` commands; they collide with other workers and lose Fuse's introduced-error reporting.

Keeping it fast

- Read https://fuse.codes/docs/best-practices for keeping checks fast.
- Commit finished work so uncommitted files stay well under 500. Past 500 a check skips its kept answer.
- In tests, find the repository root with `[CallerFilePath]`, not by walking up from `AppContext.BaseDirectory`.
- Keep template and fixture projects out of the tree with `.fuseignore` or `.template.config`.
- `fuse status` shows the tree size, the sessions and memory.
- Run `fuse slim` before a heavy external build. Run `fuse stop` when the engine stops answering.
<!-- fuse:end -->
