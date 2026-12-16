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
- `persistence-registry` writes, per module, one C# file named `<Module>PersistenceRegistry.generated.cs` listing every typed id, single-value domain wrapper, and closed-set or state hierarchy with its base type, sealed case types, and stable discriminators, consumed by Marten and EF Core. It carries no mark.
- `module-wiring` writes, per module holding refusals or use cases, one C# file named `<Module>ModuleWiring.cs` with a public static class holding a refusal map pointing at the generated refusal constants, the message contracts the records declare in identifier order, and the registration helpers the module root calls.
- `cast` writes typed cast data synced from `.litespec/cast.yaml`: for `.NET`, `<path>/CastData.cs` wrapped in `#if DEBUG` with a `<development-shortcut>` tag; for `svelte`, `<path>/cast.ts` with typed cast constants and `partyFact` / `partyFacts` helpers. Synced cast files emit no seeds marks so hand-written seeds continue declaring which entries they exercise.
- `typed-ids` writes, per aggregate record, one C# file `<Aggregate>Id.generated.cs` in the target folder's `Domain/<Aggregates>/Identifiers/` folder: an internal readonly record struct over one GUID value, with a `New()` factory that mints a version 7 value, a `From(Guid)` factory that refuses the empty value, and `Parse` and `TryParse` for route and query binding.
- `aggregate-states` writes, per aggregate record that declares `states`, one C# file `<Aggregate>State.generated.cs` in `Domain/<Aggregates>/States/`: an internal abstract partial record with one const string code per state, the abstract `Code` property, and a `FromCode` switch that builds the sealed state record a code names and refuses every other code. The sealed state records stay hand-written and override `Code` with the constant of their state.
- `domain-events` writes, per domain event record, one C# file `<Aggregate><Event>DomainEvent.generated.cs` in `Domain/<Aggregates>/Events/`: an internal sealed partial record implementing `IDomainEvent`, with one positional parameter per field the record declares and the `implements` mark of the record identifier, so the generator adds the event classification to the partial type and no hand-written shell stands beside it.
- `domain-exceptions` writes, per rule that names a refusal its aggregate declares, one C# file `<Exception>DomainException.generated.cs` in the declaring aggregate's `Exceptions` folder under the resolved module folder: an internal sealed partial class deriving from the kernel `DomainException`, marked with the rule it implements, whose constructor passes the refusal meaning to the base. It declares no `Code` member, so the generator writes the `Code` override from the rule's refusal into its partial part.
- `marten-repositories` writes, per aggregate record, one C# file `Marten<Aggregate>Repository.generated.cs` in `Infrastructure/Persistence/` when the consumer declares Marten as its .NET ORM and no hand-written repository implements `I<Aggregate>Repository`: an internal sealed partial class over the scoped document session that loads by identity and refuses an unknown identity with the aggregate's not-found domain exception, and stages stores for the pipeline commit. It stages removals too when a command whose name opens with `remove`, `delete`, or `erase` writes the aggregate. The partial declaration leaves room for hand-written custom methods beside the generated file.
- `pipeline-definitions` writes, per command or query use case that declares a pipeline position, one C# file `<Message>Definitions.generated.cs` in `Application/UseCases/{Aggregates}/{Stem}/Definitions/` for an aggregate use case or `Application/UseCases/Module/{Stem}/Definitions/` for a module-level use case: one sealed definition class per declared position, in authorization, audit, tenancy, idempotency, and hold order, built from the record's access, audit, tenancy, and idempotency facts and carrying the matching `#authorization`, `#audit`, `#tenancy`, `#idempotency`, or `#hold` facet mark, so a record change regenerates the declarations instead of leaving scaffolded copies stale. A keyed idempotency definition uses LiteBus `8.2.0` with `ReplayResult = true`, and releases its claim through `ReleaseClaimWhen` where the record states the release. An authorization definition wraps the authorized policy for the system identity where the record states `runsAs: system`, and appends the recent sign-in policy where the record states `access.recentSignInWindow`. A hand-written non-generated file defining a position suppresses that position.
- `efcore-repositories` writes, per aggregate record, one C# file `EfCore<Aggregate>Repository.generated.cs` in `Infrastructure/Persistence/<Aggregates>/` under the resolved target folder when the consumer declares EF Core as its .NET ORM (`stackConfig.dotnet.persistence.orm: efcore`) and no hand-written non-generated file in the module implements `I<Aggregate>Repository`: an internal sealed partial class over the `dbContext` type the target names, loading by identity and refusing an unknown identity with the aggregate's not-found domain exception, staging stores through `Set<<Aggregate>>().Add(aggregate)`, and staging removals when a command whose name opens with `remove`, `delete`, or `erase` writes the aggregate. Without `dbContext` the class injects `<Module>DbContext` from `<namespace>.Infrastructure.Persistence`.
- `use-case-messages` writes, per command or query use case record, one C# file `<Message>.generated.cs` in the use case `Inputs` folder and one `<Result>.generated.cs` in `Outputs`, under `Application/UseCases/{Aggregates}/{Stem}/` for an aggregate use case or `Application/UseCases/Module/{Stem}/` for a module-level use case: a public sealed partial record implementing the command or query interface with the `<implements>` mark of the use case record identifier. A hand-written `<Message>.cs` or `<Result>.cs` in the same folder suppresses the generated file of the same name.
- `webapi-transport` writes, per use case record reachable over HTTP, transport models in the use case WebApi folder under the resolved target folder (`WebApi/{Aggregates}/{Stem}/` for an aggregate use case or `WebApi/Module/{Stem}/` for a module-level use case): `<Stem>Request.generated.cs` in `Requests/` when the use case declares HTTP-bound inputs, `<Stem>Response.generated.cs` in `Responses/` when it declares outputs, and `<Stem>EndpointContract.generated.cs` holding the HTTP method, route pattern, success status, and permission and refusal constants of the endpoint. A hand-written non-generated file of the same name in the same folder suppresses the generated file, and server-derived inputs such as the actor, the tenant, and the clock stay out of the request model.
- `svelte-use-case-hooks` writes one TypeScript file, `use-case-hooks.generated.ts`, in the target folder: for every HTTP-reachable use case at least one browser screen calls, and for every HTTP use case when no screen calls are wired yet, a typed contract naming the use case identifier, its kind, its HTTP method and path, and its refusal codes, with a query key factory and a typed refusal-code union for queries and, for commands, an `invalidates` list holding every query use case that reads an aggregate the command writes.
- `calculation-examples` writes, per module holding a scenario with a non-empty `examples` table, one C# file `<Module>CalculationExamples.generated.cs` in the resolved target folder: a public static class holding one nested public sealed row record per scenario with strongly typed properties inferred from the table columns (booleans as `bool`, integers as `int`, decimals as `decimal` with `m` literals, and all other values as `string`, nullable where any row holds null or omits the key), one public const string holding the scenario identifier, and one public static method returning every row verbatim as xUnit `TheoryData`.
- `aggregate-transitions` writes, per module holding a stateful aggregate, one C# file `<Module>AggregateTransitions.generated.cs` in the resolved target folder: a public static class with one nested public static class per aggregate declaring states and transitions, holding the declared state codes in `States`, the allowed transitions `(from, to, movedBy)` in `AllowedTransitions()` (preserving `-` for creation), the disallowed complement in `DisallowedTransitions()`, and an `IsAllowed(fromState, toState, movedBy)` check.
- `scenario-harness` writes one C# file, `ScenarioHarness.generated.cs`, in the target folder in the namespace the target names: `ScenarioContext<TWorld>` with `Given(...)`, `When(...)`, and `Then(...)` phase wrappers typed as `GivenScope<TWorld>`, `WhenScope<TWorld>`, and `ThenScope<TWorld>`; the `IOutboxTestHarness` contract with `ReadStagedAsync<TEvent>`, `AssertNothingElseStagedAsync`, `DeliverOneHopAsync`, `DrainToSettledAsync`, `RedeliverAsync`, `ReadDeadLettersAsync<TEvent>`, and `AssertDeadLetteredAsync<TEvent>`; and the `StagedEnvelope<TEvent>` and `DeadLetterEnvelope<TEvent>` records. The Given scope exposes world builders only, the When scope exposes the one proved act, and the Then scope exposes result, query, and outbox assertions. A project hand-writes one implementation of `IOutboxTestHarness` in its test harness folder; the generated file stands beside that implementation. The target accepts the optional `assertionScope: true` boolean field, which wraps `ScenarioContext<TWorld>.Then(...)` execution inside `AwesomeAssertions.Execution.AssertionScope` so multiple failed assertions in one `Then` block report together.

- `efcore-configurations` writes, per stored aggregate root, one C# file `<Root>Configuration.generated.cs` in `Infrastructure/Persistence/{Plural}/` under the resolved target folder when the consumer declares EF Core as its .NET ORM: an internal sealed partial entity configuration carrying the typed identifier converter, the `Money` converter of every `Money` property, the state discriminator of an aggregate, the version concurrency token, the declared indexes, and one conflict refusal constant per unique index. A hand-written non-generated configuration file for the same root suppresses the generated file.
- `marten-configurations` writes, per stored aggregate root, one C# file `<Root>StoreConfiguration.generated.cs` in `Infrastructure/Persistence/{Plural}/` under the resolved target folder when the consumer declares Marten as its .NET ORM: an internal sealed partial configuration registering the document on the store options with optimistic concurrency, the declared unique and secondary indexes, tenant scoping when an index is tenant-scoped, and one conflict refusal constant per unique index. A hand-written non-generated configuration file for the same root suppresses the generated file.
- `read-models` writes, per read model record, one C# file `<ReadModel>.generated.cs` in `ReadModels/{Plural}/` under the resolved target folder: a flat sealed record carrying the typed fields its record states, the typed identifier of the aggregate it is keyed by as its identity when no declared field already carries that identity, and one composite key struct when the record keys the model by a tuple of fields. A hand-written non-generated file for the same read model suppresses the generated file.
- `contract-events` writes, per module event or integration event record, one C# file `<Event>.generated.cs` in `Contracts/{Plural}/Events/` under the resolved target folder: a public sealed record carrying the typed fields its record states, the CloudEvents constants of an integration event, and a deterministic `From` factory copying the translated domain event field by field when the declared fields match the domain event it translates. A hand-written non-generated file for the same event suppresses the generated file.
- `rule-tables` writes, per rule table record, one C# file `<Table>.generated.cs` in `Domain/Rulebooks/` for a module table or in `Rulebooks/{Model}.{Variant}/` for a variant set table under the resolved target folder: a static data table holding every dated row as one row record literal with its key, role, effective dates, value, and source exactly as the YAML record states them. A hand-written non-generated file for the same table suppresses the generated file.

The `module-wiring`, `efcore-repositories`, `efcore-configurations`, `marten-configurations`, `read-models`, `contract-events`, `rule-tables`, `use-case-messages`, `webapi-transport`, `svelte-use-case-hooks`, and `scenario-harness` targets share the `sync` list shape of the targets above; each entry names the folder the files go in, and the .NET targets name the C# namespace:

| Target | Stack | Generated files | Hand-written override | Required configuration |
|:---|:---|:---|:---|:---|
| `module-wiring` | `dotnet` | `<Module>ModuleWiring.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace` |
| `efcore-repositories` | `dotnet` | `Infrastructure/Persistence/<Aggregates>/EfCore<Aggregate>Repository.generated.cs` | A hand-written file implementing `I<Aggregate>Repository` suppresses the file | `path`, `namespace`; optional `dbContext`; `orm: efcore` |
| `use-case-messages` | `dotnet` | `Inputs/<Message>.generated.cs` and `Outputs/<Result>.generated.cs` under `Application/UseCases/{Aggregates}/{Stem}/` or `Application/UseCases/Module/{Stem}/` | Hand-written `<Message>.cs` or `<Result>.cs` in the same folder suppresses that file | `path`, `namespace` |
| `webapi-transport` | `dotnet` | `Requests/<Stem>Request.generated.cs`, `Responses/<Stem>Response.generated.cs`, and `<Stem>EndpointContract.generated.cs` under `WebApi/{Aggregates}/{Stem}/` or `WebApi/Module/{Stem}/` | Hand-written file of the same name suppresses that file | `path`, `namespace` |
| `svelte-use-case-hooks` | `svelte` | `use-case-hooks.generated.ts` in the target folder | None; `litespec sync` rewrites the file on every run | `path` only; omit `namespace` |
| `calculation-examples` | `dotnet` | `<Module>CalculationExamples.generated.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace` |
| `aggregate-transitions` | `dotnet` | `<Module>AggregateTransitions.generated.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace` |
| `scenario-harness` | `dotnet` | `ScenarioHarness.generated.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace`; optional `assertionScope` |
| `efcore-configurations` | `dotnet` | `Infrastructure/Persistence/{Plural}/{Root}Configuration.generated.cs` | A hand-written configuration file for the same root suppresses the file | `path`, `namespace`; `orm: efcore` |
| `marten-configurations` | `dotnet` | `Infrastructure/Persistence/{Plural}/{Root}StoreConfiguration.generated.cs` | A hand-written configuration file for the same root suppresses the file | `path`, `namespace`; `orm: marten` |
| `read-models` | `dotnet` | `ReadModels/{Plural}/{ReadModel}.generated.cs` | A hand-written non-generated file for the same read model suppresses the file | `path`, `namespace` |
| `contract-events` | `dotnet` | `Contracts/{Plural}/Events/{Event}.generated.cs` | A hand-written non-generated file for the same event suppresses the file | `path`, `namespace` |
| `rule-tables` | `dotnet` | `Domain/Rulebooks/{Table}.generated.cs` or `Rulebooks/{Model}.{Variant}/{Table}.generated.cs` | A hand-written non-generated file for the same table suppresses the file | `path`, `namespace` |

Files sync writes carry the `#facet` marks their record determines: pipeline definitions carry `#authorization`, `#audit`, `#tenancy`, `#idempotency`, and `#hold`; validators and message types carry `#validation`, `#inputs`, and `#outputs`; transport models carry `#request`, `#route`, `#query-string`, and `#response`; state and selection types carry `#state`, `#schedule`, and `#selection`. Idempotency definitions use LiteBus `8.2.0` with `ReplayResult = true` and `ReleaseClaimWhen`. Command use cases may declare `runsAs: system` and `access.recentSignInWindow`, which sync reads from the record. Roslyn preserves hand-written concerns in partial files, and orphan `*.generated.cs` files are removed on the next run.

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

For a .NET stack the `path` may hold `{module}` for the record module name or `{Module}` for the same name in PascalCase, and each module writes its file into its own resolved folder. Without a placeholder each module writes into `<path>/<Module>/`. The `namespace` names the C# namespace with the same placeholders. For `kind: cast`, `path` and `namespace` name the target folder and namespace directly without module placeholders. A `svelte` stack target writes `cast.ts` when `kind` is `cast` and `use-case-hooks.generated.ts` when `kind` is `svelte-use-case-hooks`, and writes nothing for other kinds because frontend clients own those TypeScript tables.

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

Declare an EF Core repository target for a Claimwick module. The project file sets `stackConfig.dotnet.persistence.orm` to `efcore`, and the target names the qualified DbContext type the module registers; a project on the Marten ORM writes no files for this target:

```yaml
sync:
  - kind: efcore-repositories
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
    dbContext: Claimwick.Platform.Persistence.Context.ClaimwickDbContext
```

Declare the use-case message and transport targets for the same module. A hand-written `.cs` file already standing in `Inputs`, `Outputs`, `Requests`, or `Responses` keeps its place, and `litespec sync` omits the generated file of the same name:

```yaml
sync:
  - kind: use-case-messages
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
  - kind: webapi-transport
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
```

Declare the Svelte hooks target for the Claimwick web client. The one generated file holds a contract per HTTP use case, a query key factory per query, and the queries each command invalidates:

```yaml
sync:
  - kind: svelte-use-case-hooks
    stack: svelte
    path: apps/web/src/lib/litespec
```

```ts
export const listExpensesKeys = {
  all: ['spending', 'list-expenses'] as const,
  detail: (params?: Record<string, unknown>) => ['spending', 'list-expenses', params] as const,
};

export type ListExpensesRefusalCode = never;

export const listExpensesContract = {
  id: 'use-case/spending.list-expenses',
  kind: 'query',
  method: 'GET',
  path: '/api/expenses',
  refusals: [] as const,
} as const;

export type SubmitExpenseRefusalCode = 'spending.receipt-missing' | 'spending.late-submission';

export const submitExpenseContract = {
  id: 'use-case/spending.submit-expense',
  kind: 'command',
  method: 'POST',
  path: '/api/expenses',
  invalidates: ['use-case/spending.list-expenses', 'use-case/spending.get-expense'] as const,
  refusals: ['spending.receipt-missing', 'spending.late-submission'] as const,
} as const;
```

A command invalidates the queries that read the aggregates it writes. Both spending commands write the expense aggregate, so each one drops the cached expense queries:

| Command contract | Invalidated query contracts |
|:---|:---|
| `submitExpenseContract` | `listExpensesContract`, `getExpenseContract` |
| `approveExpenseContract` | `listExpensesContract`, `getExpenseContract` |

Declare the scenario harness target for a Claimwick integration test project. The generated file holds the phase scopes and the outbox harness contract; the project writes one implementation of `IOutboxTestHarness` beside it in the same folder, and every scenario test uses the generated `ScenarioContext<TWorld>` phases:

```yaml
sync:
  - kind: scenario-harness
    stack: dotnet
    path: apps/api/tests/IntegrationTests/Support
    namespace: Claimwick.IntegrationTests.Support
```

Declare the persistence, read model, contract event, and rule table targets for the Claimwick spending module. The EF Core configuration target writes no files on a Marten project, and the Marten configuration target writes no files on an EF Core project:

```yaml
sync:
  - kind: efcore-configurations
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
  - kind: marten-configurations
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
  - kind: read-models
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
  - kind: contract-events
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
  - kind: rule-tables
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
```

## Underneath

The command opens the consumer through the same root walk `litespec model check` uses, builds the project model, and renders every configured target, every frontend client, and every generated contract and app file in memory. `litespec model check` renders the same plan and reports each missing, differing, or replaced file as a `sync-drift` finding, so the check fails exactly when `sync` would write. Nothing beneath this command is separately runnable.
