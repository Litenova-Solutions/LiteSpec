# Sync

## Name

`litespec sync` formats the record files, renders the derived artifacts, writes the sealed generated files the records determine for the selected stacks, writes the thin `AGENTS.md` block with `.agents/rules/` and the harness hooks, and, with `--scaffold <id>`, writes the starter hand-owned files of one record.

## Synopsis

```bash
litespec sync [--root <consumer>] [--check] [--clients] [--help]
litespec sync --scaffold <id> [--root <consumer>] [--diff] [--no-tests]
```

## Description

The command reads the built project model and derives every target by convention from `project.name`, the selected stacks, the closed persistence pair under `stackConfig.dotnet.persistence`, the selected extensions, and the declared frontends, as [Project File](../reference/project-file.md#convention-derived-sync-targets) states. The project file holds no target list and no per-target style choices, so two consumers that select the same stacks and persistence pair derive the same targets.

The command first rewrites every record file under the record roots, and the glossary file, into canonical form. With `--check` it writes nothing and lists each file that would change. It then renders the derived artifacts: the fenced generated regions in explanation files and documents, `litespec-records.ts` in each Svelte frontend frame, and the sealed generated files listed below. When a record file does not parse, the command writes nothing, names each invalid file, and exits 2, so a synced file is never quietly short.

The generated regions, each fenced by `<!-- generated:<name> -->` and `<!-- /generated:<name> -->`, are `alert-inventory`, `runbook-index`, and `operations-log` in explanation files and documents; `source-links` at the end of each research and constraint explanation that declares sources; `decision-index` in the README of a decisions folder; and `waiver-index` in the README of the product `governance/waivers/` folder. Rendering touches no text outside the fences.

The command then writes the agent files. The root `AGENTS.md` holds one single `<!-- generated:litespec -->` block, strictly under 60 lines and about 2 KB: the release version, the persistence and extensions line, the four MCP tools and the three core commands `sync`, `check`, and `verify`, and a pointer to the eight-slot Hand-Written Taxonomy. Every line outside that region is left byte for byte as it was. When `AGENTS.md` holds no region, the command inserts it after the first heading, or at the end when no heading exists; when the file is missing, it writes it from the project title. A consumer `AGENTS.md` over 120 total lines raises the blocking `agent-context-oversized` finding in `litespec check`.

Each selected stack gets path-scoped rule files only under `.agents/rules/`, one file per stack area with one line per unchecked judgment provision of that area, plus the shared `spec-writing.md` and `ui-routes.md` files. The dotnet stack gets three layer rule files instead of one area file: `dotnet-domain`, `dotnet-application`, and `dotnet-infrastructure`, each under 40 lines with its layer paths. No rule tree is written under `.claude/rules/`, `.cursor/rules/`, or `.github/instructions/`.

The command copies the litespec skill and, for the dotnet stack, the `litespec-domain-design` and `litespec-application-design` skills, and, for the svelte stack, the `litespec-svelte-design` skill, into `.agents/skills/`. It merges the hook block into `.claude/settings.json`: a `PostToolUse` entry on `Edit|Write` running `litespec hook post-edit` and a `Stop` entry running `litespec hook pre-stop`, keeping every existing entry it did not write. Stale generated files of the retired duplicate rule trees are deleted; a file without the sync marker is never deleted.

The generated code targets are:

- Module-level targets write one or more `*.generated.cs` files into each module `Generated` folder: `refusal-codes`, `permissions`, `event-decisions`, `closed-sets`, `module-wiring`, `outbox-wiring`, `telemetry-wiring`, `persistence-registry`, and `aggregate-transitions`, including `RefusalCodes.generated.cs`, `Permissions.generated.cs`, `EventDecisions.generated.cs`, `ClosedSets.generated.cs`, `{Module}ModuleWiring.generated.cs`, `{Module}Module.generated.cs`, `OutboxWiring.generated.cs`, `TelemetryWiring.generated.cs`, `PersistenceRegistry.generated.cs`, and `AggregateTransitions.generated.cs`.
- Domain targets write sealed `*.generated.cs` files beside the hand-written domain code: `typed-ids`, `aggregate-states`, `domain-events`, `domain-exceptions`, `contract-events`, `rule-tables`, and `aggregate-transition-guards`.
- Application targets write one sealed `*.generated.cs` file set per command or query use case in its slice folder: `use-case-messages`, `pipeline-definitions`, `validators`, `parsers`, `context-loaders`, `command-handlers`, `query-handlers`, and `settings-accessors`, including `{UseCase}Context.generated.cs` and `{UseCase}ContextLoader.generated.cs`.
- Persistence targets follow the closed persistence pair the project file selects, so a Marten project derives `marten-repositories` and `marten-configurations` and an EF Core project (`sqlite` with `efcore` or `postgresql` with `efcore`) derives `efcore-repositories` and `efcore-configurations`, and both derive `read-models`, `read-model-projectors`, `cross-module-readers`, and `stored-contracts`, the last writing `StoredContractCatalog.generated.cs`. Any other provider and ORM pair fails schema validation, and sync fails loudly instead of deriving targets for an unclosed pair.
- Transport and adapter targets write `webapi-transport`, `external-systems`, `notifications`, `reaction-dispatch`, `process-dispatch`, and `recurring-jobs` files, and `mcp-tools` tool files per MCP-exposed use case only when the `ai-mcp` extension is selected.
- `cast` writes the typed cast data the records determine from `.litespec/cast.yaml`: `CastData.generated.cs` for a .NET stack and `cast.generated.ts` for a Svelte stack. Test support targets write `calculation-examples`, `scenario-harness`, `scenario-tests`, and `withheld-tests` files, including `ScenarioHarness.generated.cs` and `WithheldTests.generated.cs` from the held-back proof cases under `.litespec/proof/withheld/`.
- Svelte targets write `use-case-hooks.generated.ts` per frontend, `screen-data-slices` files per screen, `screen-forms` files per qualifying form, wizard, and settings screen, `screen-shells` files per frontend once, and `browser-scenario-harness` `scenarios.generated.ts`. Slices and forms are generated by default whenever the frontend target exists and the screen qualifies, and a shell is emitted only for a CRUD screen whose required template facts are complete.

For each frontend the command also writes the shared TypeScript tables: `refusals.ts`, `permissions.ts`, and `capabilities.generated.ts`, and each browser frontend frame also holds `navigation.generated.ts` and `screen-contracts.generated.ts`, with one typed contract object per screen binding its id, route, archetype, template, shell, transport, and search parameters. The `template` line of a screen contract holds the component name of the default page template of the screen archetype, read from the UI Registry in the release `registry/registry.json`. A screen that declares no archetype gets `PageFrame`, and the command stops with an error when no item serves the archetype. A screen whose contract cannot render is reported with its file and reason while every other file is still written, and the command exits 1.

A target with no record holding its kind writes no files, and a TypeScript table with no entries writes no file. Rendering is deterministic: modules, files, and entries order by identifier, so two runs write byte-identical files. Every generated file opens with a header line saying `litespec sync` wrote it from the records and naming the command to rerun, and orphan generated files from an earlier run are deleted on the next run.

Generated files are sealed: sync owns every `*.generated.*` file and a consumer never hand-edits one. A hand-written non-partial file that suppresses a generated file sync can render fails check with `sync-suppressed` at level S, and a hand-written partial companion beside a generated file outside the four sanctioned partial hook slots fails check with `generated-partial-unauthorized` at level S. The four sanctioned slots are the aggregate root behavior hook (`partial void {Act}Body`), the custom cross-field validation hook (`partial void ValidateCrossFieldRules`), the custom non-declarative handler hook (`partial Task ExecuteAsync`, only when the use case states `customHandler: true`), and the custom module adapter wiring hook (`partial void ConfigureCustomAdapters`).

With `--check` the command writes nothing, lists each file it would write, rewrite, or delete, and exits 1 when any would change. With `--clients` the command also runs each configured client package OpenAPI export script and client regeneration step after writing the sync files, and `--clients` cannot combine with `--check` because regeneration writes files.

### Scaffold One Record with Sync Scaffold

With `--scaffold <id>`, the command writes the starter hand-owned files of one record instead of the generated files above. Existing files are never overwritten: they are skipped and listed, and the folder for each written file is created when it does not exist. `--scaffold` cannot combine with `--check` or `--clients`, and `--diff` and `--no-tests` require `--scaffold <id>`.

For a use case id such as `use-case/books.post-entry`, the command writes normal single-file non-partial C# files named from the record id: `PostEntryCommand` in `Application/UseCases/{Aggregates}/PostEntry/Inputs/`, with its result in `Outputs/` and its pipeline definitions in `Definitions/`. A module-level use case takes the `Module` segment in `Application/UseCases/Module/{UseCase}/`.

It writes the command or query message, its handler, a validator for a command with structural input rules, the result, and one definition file each for authorization, audit, tenancy, and idempotency, filled from the record; a concern the record does not state still gets its definition file, with an explicit exemption or none declaration. A message with more than six fields takes init properties instead of a wide positional record. When a web entry point reaches the use case, it also writes the endpoint with its request and response models.

Unless `--no-tests` is passed, it also writes `{UseCase}ScenarioTests.cs` and, when a web entry point reaches the use case, `{UseCase}HttpTests.cs`, each holding `ScenarioRunner` steps, `AwesomeAssertions` assertions, `<proves>` marks, and one PascalCase scenario-slug method for every declared scenario. The handler bodies are minimal: a command handler loads the aggregate, calls the act named after the use case verb, and stages it, and the command prints the aggregate act it expects.

With `reaction/<module>.<name>` or `job/<module>.<name>`, the command writes the test file of that reaction or job under the matching test project folder, unless `--no-tests` is passed. With `process/<module>.<name>`, it writes the orchestrator of one process under the driving module `Application/Processes/` folder, driving the record steps through the saga contract and sending the completion command last, plus its process test file unless `--no-tests` is passed. The driving module needs a declared module project; without one, or when a step, the completion, the trigger, or the correlation key names nothing the records hold, the command names the gap and writes nothing.

With `screen/<id>`, or a bare id that names a screen record, the command writes the page template the screen archetype maps to, filled from the screen record, at `src/routes/<route>/+page.svelte`. The template is the `template` the screen contract names: `ListPage` for `list`, `FormPage` for `form`, and `PageFrame` for `custom` or for a screen with no archetype. The command prints the template name as `Template: <name>` and refuses a screen whose route it cannot draw, naming the gap and writing nothing. The data the page draws stays as typed empty constants, so the route holds no sample data. A Claimwick expense list therefore starts with `ListPage`, its six columns and its `Submit Expense` command, and an empty row list.

With `--diff`, the scaffold form writes nothing and prints each file it would create with its full content, one `---` header line per file. When a record file does not parse, the scaffold form writes nothing, names each invalid file, and exits 2. When the id lists no use case, reaction, job, process, or screen, the command writes nothing and exits 1.

## Arguments

| Argument | Required | Effect |
|:---|:---|:---|
| `<id>` value of `--scaffold` | only with `--scaffold` | The use case, reaction, job, process, or screen record to scaffold the starter files of. |

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--check` | off | Writes nothing, lists each file that would change, and exits 1 when any would. Cannot combine with `--clients` or `--scaffold`. |
| `--clients` | off | Runs each configured OpenAPI export and client regeneration step after writing sync files. |
| `--scaffold <id>` | off | Writes the starter hand-owned files of one record id instead of the generated files, skipping existing files. |
| `--diff` | off | With `--scaffold`, writes nothing and prints each file it would create with its full content. |
| `--no-tests` | off | With `--scaffold`, skips generating test files for a use case, reaction, job, or process. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The files are written, `--check` found every file current, or `--scaffold --diff` printed the files it would create. A second scaffold run skips every file and exits 0. |
| `1` | A file would change with `--check`, the records cannot be read, a file cannot be written, a derived target is invalid while the valid targets are still written, a screen contract cannot render, a `--clients` step fails, or a scaffold id names no record or a screen that cannot be drawn. |
| `2` | The options are invalid or combined wrongly, the root holds no project file, or a record file does not parse. |

## Examples

Write every convention-derived generated file for a consumer:

```bash
litespec sync --root ../consumer
```

List the files that would change, without writing:

```bash
litespec sync --root ../consumer --check
```

Write the files and regenerate each configured frontend client:

```bash
litespec sync --root ../consumer --clients
```

Scaffold one use case from its record, and print the files a scaffold would create without writing:

```bash
litespec sync --scaffold use-case/lending.borrow-copy --root ../consumer
litespec sync --scaffold use-case/lending.borrow-copy --root ../consumer --diff
```

Scaffold the starting route of one screen:

```bash
litespec sync --scaffold screen/claimwick-app.expense-decision --root ../consumer
```

## Underneath

The command opens the consumer through the consumer root walk, builds the project model, formats the record files, derives every applicable target by convention, and renders every target, every frontend client table, every generated region, and every agent file in memory before writing. `litespec check` renders the same plan and reports each missing, differing, or suppressed file as a `sync-drift` or `sync-suppressed` finding, so the check fails exactly when `sync` would write or when a hand-written file suppresses a generated file. Nothing beneath this command is separately runnable.
