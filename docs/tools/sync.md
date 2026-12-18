# Sync

## Name

`litespec sync` writes the sealed generated files the records determine for the selected stacks: the .NET module, domain, application, persistence, transport, and test files, the TypeScript client tables and screen contracts of each Svelte frontend, and the Svelte slice, form, shell, and browser harness files.

## Synopsis

```bash
litespec sync [--root <consumer>] [--check] [--clients] [--help]
```

## Description

The command reads the built project model and writes every convention-derived target by convention from `project.name`, the selected stacks, the closed persistence pair under `stackConfig.dotnet.persistence`, the selected extensions, and the declared frontends, as [Project File](../reference/project-file.md#convention-derived-sync-targets) states. The project file holds no target list and no per-target style choices, so two consumers that select the same stacks and persistence pair derive the same targets:

- Module-level targets write one or more `*.generated.cs` files into each module `Generated` folder: `refusal-codes` writes `RefusalCodes.generated.cs` with one public constant per declared refusal, `permissions` writes `Permissions.generated.cs`, `event-decisions` writes `EventDecisions.generated.cs` with the `ignored`, `consumed`, or `missing` outcome the records derive for each domain event, `closed-sets` writes `ClosedSets.generated.cs`, `module-wiring` writes `{Module}ModuleWiring.generated.cs` and the sealed `{Module}Module.generated.cs` entry type, `outbox-wiring` writes `OutboxWiring.generated.cs` and one translator file per translated domain event, `telemetry-wiring` writes `TelemetryWiring.generated.cs`, `persistence-registry` writes `PersistenceRegistry.generated.cs`, and `aggregate-transitions` writes `AggregateTransitions.generated.cs`.
- Domain targets write sealed `*.generated.cs` files beside the hand-written domain code: `typed-ids` writes one typed identifier struct per aggregate, `aggregate-states` writes the sealed state record hierarchy per stateful aggregate, `domain-events` and `domain-exceptions` write the sealed event records and refusal exceptions, `contract-events` writes the public contract event records, `rule-tables` writes the dated rule table data and lookup helpers, and `aggregate-transition-guards` writes the per-act state guards of each stateful aggregate.
- Application targets write one sealed `*.generated.cs` file set per command or query use case in its slice folder: `use-case-messages` writes the message and result records, `pipeline-definitions` writes the authorization, audit, tenancy, idempotency, and hold definitions in hold order, `validators` writes the structural input checks, `parsers` writes the parsed input record and parser, `context-loaders` writes the per-slice `{UseCase}Context` record and `{UseCase}ContextLoader` class for every use case whose reads name an aggregate outside its writes, `command-handlers` and `query-handlers` write the partial handler files, and `settings-accessors` writes one typed accessor per setting record.
- Persistence targets follow the closed persistence pair the project file selects, so a Marten project derives `marten-repositories` and `marten-configurations` and an EF Core project derives `efcore-repositories` and `efcore-configurations`, and both derive `read-models`, `read-model-projectors`, `cross-module-readers`, and `stored-contracts`, the last writing `StoredContractCatalog.generated.cs` so a renamed or missing aggregate type fails compilation.
- Transport and adapter targets write `webapi-transport` endpoint, request, response, and contract files per HTTP-reachable use case, `external-systems` port, model, adapter, and registration files per external system, `notifications` notification, deduplication key, and dispatcher files per notification, and `mcp-tools` tool files per MCP-exposed use case when the `ai-mcp` extension is selected.
- Reaction, job, and process targets write `reaction-dispatch` handlers, schedules, and job files, `process-dispatch` process state and orchestrator files, and `recurring-jobs` registration and batch source files from the reaction, job, and process records.
- `cast` writes the typed cast data the records determine from `.litespec/cast.yaml`: `CastData.generated.cs` for a .NET stack and `cast.generated.ts` for a Svelte stack.
- Test support targets write `calculation-examples` theory data per scenario holding an examples table, `scenario-harness` writes `ScenarioHarness.generated.cs` with the phase scopes and the outbox test harness contract, `scenario-tests` writes the generated scenario test classes, and `withheld-tests` writes `WithheldTests.generated.cs` from the held-back proof cases under `.litespec/proof/withheld/`.
- Svelte targets write `use-case-hooks.generated.ts` per frontend, `screen-data-slices` writes `queries.generated.ts`, `commands.generated.ts`, and `prefetch.generated.ts` per screen, `screen-forms` writes `forms.generated.svelte.ts` per qualifying form, wizard, and settings screen, `screen-shells` writes the list, detail, form, and settings shells of each frontend once, and `browser-scenario-harness` writes `scenarios.generated.ts`. Slices and forms are generated by default whenever the frontend target exists and the screen qualifies, and a shell is emitted only for a CRUD screen whose required template facts are complete.

Generated files are sealed: sync owns every `*.generated.*` file and a consumer never hand-edits one. A hand-written non-partial file that suppresses a generated file sync can render fails check with `sync-suppressed` at level S, and a hand-written partial companion beside a generated file outside the four sanctioned partial hook slots below fails check with `generated-partial-unauthorized` at level S. The four sanctioned slots are the aggregate root behavior hook (`{Root}.cs` or `{Root}.{UseCase}.cs` declaring `partial void {Act}Body`), the custom cross-field validation hook (`{UseCase}Validator.cs` declaring `partial void ValidateCrossFieldRules`), the custom non-declarative handler hook (`{UseCase}Handler.cs` declaring `partial Task ExecuteAsync`, used only when the use case states `customHandler: true`), and the custom module adapter wiring hook (`{Module}Module.cs` at the module root declaring `partial void ConfigureCustomAdapters`).

| Target Kind | Stack | Generated Files |
|:---|:---|:---|
| `refusal-codes`, `permissions`, `event-decisions`, `closed-sets`, `module-wiring`, `outbox-wiring`, `telemetry-wiring`, `persistence-registry`, `aggregate-transitions` | `dotnet` | `Generated/*.generated.cs` per module, including `RefusalCodes.generated.cs`, `Permissions.generated.cs`, `EventDecisions.generated.cs`, `ClosedSets.generated.cs`, `{Module}ModuleWiring.generated.cs`, `{Module}Module.generated.cs`, `OutboxWiring.generated.cs`, `TelemetryWiring.generated.cs`, `PersistenceRegistry.generated.cs`, and `AggregateTransitions.generated.cs` |
| `typed-ids`, `aggregate-states`, `domain-events`, `domain-exceptions`, `contract-events`, `rule-tables`, `aggregate-transition-guards` | `dotnet` | Sealed `*.generated.cs` domain files beside the hand-written domain code |
| `use-case-messages`, `pipeline-definitions`, `validators`, `parsers`, `context-loaders`, `command-handlers`, `query-handlers`, `settings-accessors` | `dotnet` | Sealed `*.generated.cs` files per use case slice folder, including `{UseCase}Context.generated.cs` and `{UseCase}ContextLoader.generated.cs` |
| `marten-repositories` and `marten-configurations`, or `efcore-repositories` and `efcore-configurations` | `dotnet` | Sealed `*.generated.cs` repository and configuration files for the selected persistence pair |
| `read-models`, `read-model-projectors`, `cross-module-readers`, `stored-contracts` | `dotnet` | Sealed `*.generated.cs` read model, projector, reader, and `StoredContractCatalog.generated.cs` files |
| `webapi-transport`, `external-systems`, `notifications`, `reaction-dispatch`, `process-dispatch`, `recurring-jobs` | `dotnet` | Sealed `*.generated.cs` transport, adapter, notification, reaction, process, and job files |
| `mcp-tools` | `dotnet` | Sealed `*.generated.cs` tool files, only when the `ai-mcp` extension is selected |
| `cast`, `calculation-examples`, `scenario-harness`, `scenario-tests`, `withheld-tests` | `dotnet` | `CastData.generated.cs`, calculation example files, `ScenarioHarness.generated.cs`, scenario test files, and `WithheldTests.generated.cs` |
| `svelte-use-case-hooks`, `screen-data-slices`, `screen-forms`, `screen-shells`, `browser-scenario-harness`, `cast` | `svelte` | `use-case-hooks.generated.ts`, per-screen slice and form files, `*ScreenShell.generated.svelte`, `scenarios.generated.ts`, and `cast.generated.ts` |

For each frontend the command also writes the shared TypeScript tables: `refusals.ts` holds every declared refusal code, its meanings map, and per-use-case refusal dictionaries, `permissions.ts` holds every declared permission id, and `capabilities.generated.ts` maps each screen route to the permissions its offered use cases need. Each browser frontend frame also holds `navigation.generated.ts`, built from its entry point navigation, and `screen-contracts.generated.ts`, with one typed contract object per screen binding its id, route, archetype, template, shell, transport, and search parameters, typed route-parameter href builders, per-offered-use-case operation ids and refusal unions, the permissions those use cases need, and the display states the screen declares.

The `template` line of a screen contract holds the component name of the default page template of the screen archetype, read from the UI Registry in the release `registry/registry.json` where each page template item names its archetype. A screen that declares no archetype gets `PageFrame`, and the command stops with an error when no item serves the archetype. The `template` line is read by the task packet, by the screen scaffold, and by the route template rule.

A list screen contract also holds its columns and its list facts, a detail screen holds its detail facts, a form or wizard screen holds its form command and fields, a settings screen holds one section per offered command, a report screen holds its report query, parameters, columns, and exports, and a workbench screen holds its read facts and one decision per offered command. A screen whose contract cannot render is reported with its file and reason while every other file is still written, and the command exits 1.

A target with no record holding its kind writes no files, and a TypeScript table with no entries writes no file. Rendering is deterministic: modules, files, and entries order by identifier, so two runs write byte-identical files. Every generated file opens with a header line saying `litespec sync` wrote it from the records and naming the command to rerun, followed by the auto-generated mark where the file kind carries one, and orphan generated files from an earlier run are deleted on the next run.

With `--check` the command writes nothing, lists each file it would write, rewrite, or delete, and exits 1 when any would change. With `--clients` the command also runs each configured client package OpenAPI export script and client regeneration step after writing the sync files, and `--clients` cannot combine with `--check` because regeneration writes files.

When a record file does not parse, the command writes nothing, names each invalid file, and exits 2, so a synced file is never quietly short.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--check` | off | Writes nothing, lists each file that would change, and exits 1 when any would. |
| `--clients` | off | Runs each configured OpenAPI export and client regeneration step after writing sync files. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The files are written, or `--check` found every file current. |
| `1` | A file would change with `--check`, the records cannot be read, a file cannot be written, a derived target is invalid while the valid targets are still written, a screen contract cannot render, or a `--clients` step fails. |
| `2` | The options are invalid, the root holds no project file, or a record file does not parse. |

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

No target declaration appears in the consumer project file: the stacks, the closed persistence pair, the selected extensions, and the frontends the project file states determine every target, so the same three commands serve every consumer shape.

## Underneath

The command opens the consumer through the same root walk `litespec model check` uses, builds the project model, derives every applicable target by convention, and renders every target, every frontend client table, and every generated contract and app file in memory. `litespec model check` renders the same plan and reports each missing, differing, or suppressed file as a `sync-drift` or `sync-suppressed` finding, so the check fails exactly when `sync` would write or when a hand-written file suppresses a generated file. Nothing beneath this command is separately runnable.
