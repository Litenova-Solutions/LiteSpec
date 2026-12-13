# Sync

## Name

`litespec sync` writes the generated files the records determine: the C# data files of the `sync` targets, the TypeScript tables of the frontend clients, the typed screen contracts of each browser frontend, and the navigation file of each entry point.

## Synopsis

```bash
litespec sync [--root <consumer>] [--check]
```

## Description

The command reads the built project model and writes one file set per `sync` target in `.litespec/project.yaml`, plus the TypeScript tables of each frontend that names a client. Each target names a `kind`, a `stack`, and the `path` folder the files go in:

- `refusal-codes` writes the refusal codes the records declare. For a .NET stack each module with refusals gets one C# file named `<Module>RefusalCodes.cs` with a public static class holding one public const string per refusal, named from the refusal key in PascalCase with the code as its value and the refusal's meaning as its documentation.
- `permissions` writes the permission ids the same way: one C# file named `<Module>Permissions.cs` per module holding permissions.
- `event-decisions` writes, per module with domain events, one C# file named `<Module>EventDecisions.cs` with a static table holding each domain event the records declare with the outcome the outbox decision check derives from the records: `ignored` when the event record states `ignored: true`, `consumed` when a reaction or a translating event consumes it, and `missing` when the records state neither. A consumer's startup check compares its own decisions against this table instead of typed lists.
- `closed-sets` writes, per module or rulebook holding closed value sets, one C# file named `<Module>ClosedSets.cs` with a static class holding one nested class per set, each with one const string per allowed value. A set is a rule table or a setting stating `choices`.
- `cast` writes typed cast data synced from `.litespec/cast.yaml`: for `.NET`, `<path>/CastData.cs` wrapped in `#if DEBUG` with a `<development-shortcut>` tag; for `svelte`, `<path>/cast.ts` with typed cast constants and `partyFact` / `partyFacts` helpers. Synced cast files emit no seeds marks so hand-written seeds continue declaring which entries they exercise.

For each frontend whose project file entry names a `client`, the command also writes three TypeScript files beside the client at `<client package>/src/litespec/`:

- `refusals.ts` holds every declared refusal code as a const array with its `RefusalCode` union type.
- `permissions.ts` holds every declared permission id as a const object with its `PermissionId` type.
- `capabilities.ts` maps each screen route to the permissions the use cases the screen offers need, typed against `PermissionId`.

For each frontend whose project file entry names a `client`, the command also writes `screen-contracts.generated.ts` beside the client at `<client package>/src/litespec/`: one typed contract object per screen binding its `id`, `route`, `archetype`, and `template`, with typed route-parameter href builders for `route` and `leadsTo`, the identifiers of the use cases the screen offers, the permissions those use cases need, and the display states the screen declares.

The `template` line holds the component name of the default page template of the screen's archetype. The command reads the mapping from the UI Registry in the release's `registry/registry.json`, where each page template item names its archetype in `defaultTemplateFor` (`ListPage` for `list`, `PageFrame` for `custom`). A screen that declares no archetype gets `PageFrame`. The command stops with an error when no item serves the archetype, and `--check` reports a contract whose `template` names another component than the registry does.

The `template` line is read by the task packet (`litespec_task_packet`), by the scaffold (`litespec scaffold screen/<id>`), and by the route template rule (`@litespec/route-template`).

A list screen also gets its `columns`, the table column kind of each field of its list query, and its `list`: the choice filters the caller sets, the row identity, the detail screen a row opens, and the default page size, which is `null` when the query is not paged. A detail screen gets its `detail`: the read query, the route parameter that names the record, and the query's scalar output fields with their kinds.

A form screen gets its `form`: the command it submits and the caller inputs of that command, with the control facts each record type states. A wizard screen gets the same `form`, for its one command.

A settings screen gets its `settings`: one section for each command it offers, in record order, each with its command and fields. A route-bound field carries `fromRoute`, as `docs/core/ui-page-types.md` states. A report screen gets its `report`: the first offered query that is not a read of one record, its caller inputs as parameters, its list columns, and the commands it offers as exports. A workbench screen gets its `workbench`: the facts of its read, as a detail screen gets them, and one decision for each command it offers, with its fields. A report or workbench screen with no qualifying read gets no such block. The page templates read these blocks as `docs/core/ui-page-types.md` states.

When a use case, a permission, a refusal code, a route parameter, or an i18n key changes, `svelte-check` fails at once on the stale reference while the route files stay handcrafted `shadcn-svelte`.

The command also writes `src/lib/app/navigation.generated.ts` from the browser entry point's `navigation`: a plain TypeScript nav tree of groups, routes, labels, and detail-level visibility, with no style or density data.

A screen whose contract cannot render is reported with its file and reason while every other file is still written, and the command exits 1, so one unfinished screen does not hold back the contracts of the rest; `litespec model check` reports it as `sync-drift` on the screen record.

A C# target with no module holding its kind writes no files, and a TypeScript table with no entries writes no file. Rendering is deterministic: modules, files, and entries order by identifier, so two runs write byte-identical files.

Every file opens with a header line saying `litespec sync` wrote it from the records and naming the command to rerun, followed by `// <auto-generated/>`. The header carries no tool version. On its first run in a consumer, the command deletes the matching old `<Module><Kind>.generated.cs` file it replaces.

For a .NET stack the `path` may hold `{module}` for the record module name or `{Module}` for the same name in PascalCase, and each module writes its file into its own resolved folder. Without a placeholder each module writes into `<path>/<Module>/`. The `namespace` names the C# namespace with the same placeholders. For `kind: cast`, `path` and `namespace` name the target folder and namespace directly without module placeholders. A `svelte` stack target writes `cast.ts` when `kind` is `cast`, and writes nothing for other kinds because frontend clients own those TypeScript tables.

With `--check` the command writes nothing, lists each file it would write, rewrite, or delete, and exits 1 when any would change.

When a record file does not parse, the command writes nothing, names each invalid file, and exits 2, so a synced file is never quietly short. When a target names an unsupported kind or stack combination, the command writes nothing and names each invalid target.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--check` | off | Writes nothing, lists each file that would change, and exits 1 when any would. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The files are written, or `--check` found every file current. |
| `1` | A file would change with `--check`, a target is invalid, the records cannot be read, or a file cannot be written. |
| `2` | The arguments are wrong, the root holds no project file, or a record file does not parse. |

## Examples

Write the generated files the records determine:

```bash
litespec sync --root ../consumer
```

List the files that would change, without writing:

```bash
litespec sync --root ../consumer --check
```

## Underneath

The command opens the consumer through the same root walk `litespec model check` uses, builds the project model, and renders every configured target, every frontend client, and every generated contract and app file in memory. `litespec model check` renders the same plan and reports each missing, differing, or replaced file as a `sync-drift` finding, so the check fails exactly when `sync` would write. Nothing beneath this command is separately runnable.
