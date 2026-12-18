# Sync

## Name

`litespec sync` writes the generated files the records determine: the C# data files of the `sync` targets, the TypeScript tables of the frontend clients, the typed screen contracts of each browser frontend, and the navigation file of each entry point.

## Synopsis

```bash
litespec sync [--root <consumer>] [--check] [--clients] [--audit [--kind <kind>] [--module <module>] [--record <id>] [--format text|json]] [--diff-suppressed --kind <kind> --module <module> [--record <id>]] [--adopt --kind <kind> --module <module> [--record <id>] [--dry-run]] [--help]
```

## Description

The command reads the built project model and writes one file set per `sync` target in `.litespec/project.yaml`, plus the TypeScript tables of each frontend that names a client. Each target names a `kind`, a `stack`, and the `path` folder the files go in:

- `refusal-codes` writes the refusal codes the records declare. For a .NET stack each module with refusals gets one C# file named `<Module>RefusalCodes.cs` with a public static class holding one public const string per refusal, named from the refusal key in PascalCase with the code as its value and the refusal's meaning as its documentation.
- `permissions` writes the permission ids the same way: one C# file named `<Module>Permissions.cs` per module holding permissions.
- `event-decisions` writes, per module with domain events, one C# file named `<Module>EventDecisions.cs` with a static table holding each domain event the records declare with the outcome the outbox decision check derives from the records: `ignored` when the event record states `ignored: true`, `consumed` when a reaction or a translating event consumes it, and `missing` when the records state neither. A consumer's startup check compares its own decisions against this table instead of typed lists.
- `closed-sets` writes, per module or rulebook holding closed value sets, one C# file named `<Module>ClosedSets.cs` with a static class holding one nested class per set, each with one const string per allowed value. A set is a rule table or a setting stating `choices`. When `fromCodeHierarchy: true` is set, each set renders as a public abstract partial record hierarchy with sealed cases, `All`, `FromCode`, and `TryFromCode`.
- `persistence-registry` writes, per module, one C# file named `<Module>PersistenceRegistry.generated.cs` listing every typed id, single-value domain wrapper, and closed-set or state hierarchy with its base type, sealed case types, and stable discriminators, plus executable `IStoreJsonConfiguration` (`CodedValueJsonConverter<T>` and `$kind` discriminated hierarchies), and partial `{Product}DbContext.generated.cs` wiring (`DbSet` properties and `OnModelCreating` registration of generated configurations with `partial void OnModelCreatingDetails`). It carries no mark.
- `module-wiring` writes, per module holding refusals or use cases, one C# file named `<Module>ModuleWiring.cs` with a public static class holding a refusal map pointing at the generated refusal constants, the message contracts the records declare in identifier order, and the registration helpers the module root calls.
- `cast` writes typed cast data synced from `.litespec/cast.yaml`: for `.NET`, `<path>/CastData.cs` wrapped in `#if DEBUG` with a `<development-shortcut>` tag; for `svelte`, `<path>/cast.ts` with typed cast constants and `partyFact` / `partyFacts` helpers. Synced cast files emit no seeds marks so hand-written seeds continue declaring which entries they exercise.
- `typed-ids` writes, per aggregate record, one C# file `<Aggregate>Id.generated.cs` in `<Module>/Contracts/<Aggregates>/Identifiers/` when `placement: contracts` (emitting a `public readonly record struct`) or `<Module>/Domain/<Aggregates>/Identifiers/` when `placement: domain` (emitting an `internal readonly record struct`): a struct over one GUID value with a private constructor rejecting `Guid.Empty`, `New()` minting a version 7 value (controllable via `allowNewInContracts` in Contracts), `From(Guid)` refusing the empty value, and `Parse` and `TryParse` annotated with `[NotNullWhen(true)]` and `[MaybeNullWhen(false)]`.
- `aggregate-states` writes, per aggregate record that declares `states`, one C# file `<Aggregate>State.generated.cs` in `Domain/<Aggregates>/States/`: an abstract partial record with a private parameterless constructor (preventing external subclasses from breaking switch exhaustiveness), one const string code per state, the abstract `Code` property, `FromCode`, and `TryFromCode(string?, out TState?)`.
- `domain-events` writes, per domain event record, one C# file `<Aggregate><Event>DomainEvent.generated.cs` in `Domain/<Aggregates>/Events/`: an internal sealed partial record implementing `IDomainEvent`, resolving cross-module `identifies` namespaces against the owning aggregate module, emitting nullable `?` on optional fields, and carrying the `implements` mark so the generator adds `Classification`.
- `domain-exceptions` writes, per rule that names a refusal its aggregate declares, one C# file `<Exception>DomainException.generated.cs` in the declaring aggregate's `Exceptions` folder: an internal sealed partial class deriving from the kernel `DomainException`, supporting `exceptionConstructor` (`parameterless`, `message`, or `message-and-id`), emitting `IsNotFound => true` or `IsUnprocessable => true` from the refusal category, and leaving `Code` to the source generator.
- `marten-repositories` writes, per aggregate record, one C# file `Marten<Aggregate>Repository.generated.cs` in `Infrastructure/Persistence/` when the consumer declares Marten as its .NET ORM: an internal sealed partial class inheriting `MartenDocumentRepository<T, TId>(IDocumentSession session, IChangedAggregateCollector collector)` with a per-message `LoadedAggregates` identity map, `LoadRequiredAsync`/`LoadOptionalAsync`, fused `Stage` and collector writes, and `partial` CRUD methods that coexist with hand-written partials. Target options customize `baseClass`, `collectorInterface`, `classPrefix` (default `Marten`; empty string omits it), `emitBaseTypes` (default `true`), `loadRequiredStyle` (`generic` or `factory-with-id`), and `emitStoreAll`.
- `pipeline-definitions` writes, per command or query use case declaring a pipeline position, one C# file `<Message>Definitions.generated.cs` in `Application/UseCases/{Aggregates}/{Stem}/Definitions/` or `Application/UseCases/Module/{Stem}/Definitions/`: sealed classes in authorization, audit, tenancy, idempotency, and hold order. Authorization emits LiteBus `8.3.0` 1-argument `AuthorizationDeclaration.Authorized(string)` through `AccessPolicies` (`Permission`, `RecentSignIn`, `SelfPermission`, `RecentSignInSelf`, `When` for `access.condition`, `SystemOr` for `runsAs: system`, `AnyPermission`, `InTenant`), reading `accessPoliciesNamespace` (default `<Root>.Platform.Access`). Audit keeps `IAuditDefinition<T>` and `IAuditTargetDefinition<T>` separate so a hand-written target never suppresses `IAuditDefinition<T>`. Idempotency emits `ReplayResult = true` with `.ReleaseClaimWhen<TResult>(...)` from `idempotency.releaseWhen` (failing sync on `replay: refuses` for result-producing commands). Holds emit `HoldDeclaration.Exclusive`, `Shared`, or `Multiple` from `consistency.holdMode`, `consistency.holdKey`, and `consistency.patience`.
- `efcore-repositories` writes, per aggregate record, one C# file `EfCore<Aggregate>Repository.generated.cs` in `Infrastructure/Persistence/<Aggregates>/` when the consumer declares EF Core (`stackConfig.dotnet.persistence.orm: efcore` or `persistenceDialect` `relational` or `hybrid-sqlite`): an internal sealed partial class over the shared `dbContext` (or `<Module>DbContext`), emitting `partial` CRUD methods that coexist with hand-written partials, and in `hybrid-sqlite` emitting `FindLocal<T>`, `LoadForWriteAsync` detached reads, `StageHybrid`, `RemoveHybrid`, tenant-scoped reads, and `EraseWorkspaceAsync`. Target options configure `classPrefix` (default `EfCore`), `tenantParamStyle` (`guid` or `typed-id`), `eraseReturnType` (`int` or `tuple`), and `notFoundException`.
- `use-case-messages` writes, per command or query use case, `<Message>.generated.cs` in `Inputs/` and `<Result>.generated.cs` in `Outputs/` under `Application/UseCases/` (or `Contracts/{Aggregates}/{Stem}/` when cross-module or `placement: contracts`), emitting `[MessageContract("{module}.{use-case}", 1)]`, `visibility` (`public` in Contracts, `internal` in Application), `recordStyle` (`positional` or `init-properties`, auto-switching past 6 fields when unset), optional computed `IdempotencyKey`, and static cross-module command dispatch factories requiring explicit `(TenantId, idempotencyKey, ...)`. When `actingAccountInterface` and `actingAccountClaimInput` are set, matching messages implement the marker interface and optionally forward the claim through `actingAccountGuidMember`.
- `webapi-transport` writes, per HTTP-reachable use case under `WebApi/{Aggregates}/{Stem}/` or `WebApi/Module/{Stem}/`: `<Stem>Request.generated.cs` (suffix configurable via `requestSuffix`) for body operations or `[AsParameters]` `<Stem>Route.generated.cs` (`[FromRoute]`) and `<Stem>QueryString.generated.cs` (`[FromQuery]`) for `GET` and `DELETE`, `{param:guid}` constraints, `<Stem>Response.generated.cs` (`responseSuffix`), `<Stem>EndpointContract.generated.cs`, and `<Stem>Endpoint.generated.cs` emitting `.WithSummary(...)`, `.WithDescription(...)`, `.ProducesProblem(...)`, `.RequireAuthorization(...)`, `.WithMetadata(new LiteSpecEndpointMetadata(...))`, `http.created` `{field}` substitution, and `Results<...>` unions (`endpointStyle`, `sessionBinder`, `sessionIdConversion`, `nullableSession`, `returnStyle`, and `moneyWireAmount`).
- `svelte-use-case-hooks` writes `use-case-hooks.generated.ts`: when a frontend declares an OpenAPI client contract and `paths.apiClient`, it writes a HeyAPI composition module into `<apiClient>/src/litespec/use-case-hooks.generated.ts` that imports generated SDK functions, `*Options`, `*Mutation`, `*QueryKey`, and Zod schemas by `x-litespec-use-case`, parses with Zod at the edge, brands IDs from `x-litespec-id`, mints `crypto.randomUUID()` for keyed commands, narrows errors to `ApiProblem<UseCaseRefusalCode>`, invalidates `invalidates` queries via HeyAPI query keys, and applies `audience` transport profiles (`session`, `capability-token`, `device-key`, `static`); with no matching OpenAPI operation it falls back to the standalone descriptor file in the target folder.
- `calculation-examples` writes, per module holding a scenario with a non-empty `examples` table, one C# file `<Module>CalculationExamples.generated.cs` in the resolved target folder: a public static class holding one nested public sealed row record per scenario with strongly typed properties inferred from the table columns (booleans as `bool`, integers as `int`, decimals as `decimal` with `m` literals, and all other values as `string`, nullable where any row holds null or omits the key), one public const string holding the scenario identifier, and one public static method returning every row verbatim as xUnit `TheoryData`.
- `aggregate-transitions` writes, per module holding a stateful aggregate, one C# file `<Module>AggregateTransitions.generated.cs` in the resolved target folder: a public static class with one nested public static class per aggregate declaring states and transitions, holding the declared state codes in `States`, the allowed transitions `(from, to, movedBy)` in `AllowedTransitions()` (preserving `-` for creation), the disallowed complement in `DisallowedTransitions()`, and an `IsAllowed(fromState, toState, movedBy)` check.
- `scenario-harness` writes one C# file, `ScenarioHarness.generated.cs`, in the target folder in the namespace the target names: `ScenarioContext<TWorld>` with `Given(...)`, `When(...)`, and `Then(...)` phase wrappers typed as `GivenScope<TWorld>`, `WhenScope<TWorld>`, and `ThenScope<TWorld>`; the `IOutboxTestHarness` contract with `ReadStagedAsync<TEvent>`, `AssertNothingElseStagedAsync`, `DeliverOneHopAsync`, `DrainToSettledAsync`, `RedeliverAsync`, `ReadDeadLettersAsync<TEvent>`, and `AssertDeadLetteredAsync<TEvent>`; and the `StagedEnvelope<TEvent>` and `DeadLetterEnvelope<TEvent>` records. The Given scope exposes world builders only, the When scope exposes the one proved act, and the Then scope exposes result, query, and outbox assertions. A project hand-writes one implementation of `IOutboxTestHarness` in its test harness folder; the generated file stands beside that implementation. The target accepts the optional `assertionScope: true` boolean field, which wraps `ScenarioContext<TWorld>.Then(...)` execution inside `AwesomeAssertions.Execution.AssertionScope` so multiple failed assertions in one `Then` block report together.

- `efcore-configurations` writes, per stored aggregate root or read model, `<Root>Configuration.generated.cs` in `Infrastructure/Persistence/{Plural}/` when `orm: efcore` or `persistenceDialect` is `relational` or `hybrid-sqlite`. In `relational` dialect it emits typed identifier and `Money` converters, state discriminators, version concurrency tokens, declared indexes, and unique conflict refusal constants. In `hybrid-sqlite` dialect it emits `modelBuilder.MapHybridAggregate<T>(...)` with shadow `Payload`, integer `Version`, `IgnoreUnmappedProperties`, indexed scalar columns, closed-set `ValueComparer` mappings, and `indexEntry.order`.
- `marten-configurations` writes, per stored aggregate root or read model, `<Root>StoreConfiguration.generated.cs` in `Infrastructure/Persistence/{Plural}/` (or one per-module `{Module}StoreConfiguration.generated.cs` implementing `IStoreConfiguration` over `IModuleDocumentStore` and global `IAggregateRootEvents` when `persistenceDialect: marten-module-store`): registering `DocumentAlias(snake_plural)`, optimistic concurrency, composite tenant indexes under `martenTenancy: row-level` (emitting `MultiTenanted` only under `martenTenancy: session`), `schemaPerModule` (`true` by default), JSONB `.Index(...)` or `duplicate-field` via `indexStrategy`, and unique conflict refusal constants.
- `read-models` writes, per read model record, `<ReadModel>.generated.cs` in `ReadModels/{Plural}/`: a flat sealed record (or `sealed partial class` with `private set` for EF Core projection updates) carrying typed fields, a `Version` concurrency property when persistence requires it, and `{Pascal}Key Id` when keyed by a tuple of fields.
- `contract-events` writes, per module event or integration event record, `<Event>.generated.cs` in `Contracts/{Plural}/Events/`: a public sealed record carrying `[MessageContract(..., 1)]`, `: IEvent` (and `: IIntegrationEvent` with `MessageId`, `OccurredAt`, `PublishedName`), nullable `?` on optional fields, a `SchemaFingerprint` constant, and a deterministic `From` factory copying matching domain-event fields.
- `rule-tables` writes, per rule table record, `<Table>.generated.cs` in `Domain/Rulebooks/` or `Rulebooks/{Model}.{Variant}/`: a static data table holding every dated row literal plus dated-window lookup helpers (`TryFind(key, role, DateOnly asOf)`, `EffectiveOn(DateOnly asOf)`, and `RefersTo` chain resolution).
- `validators` writes, per command or query use case with structural `inputs[]` checks (or a hand-written `ValidateAdditional` partial hook), `<Message>Validator.generated.cs` in `Application/UseCases/{Aggregates}/{Stem}/` or `Module/{Stem}/`: an `internal sealed partial class` implementing `ICommandValidator<{Message}>` or `IQueryValidator<{Message}>` that checks required fields, choices, file `contentTypes` and `maxSize` bytes, unique row fields, and required nested row fields, returns `Validity.Valid` when empty, and invokes `partial void ValidateAdditional`.
- `parsers` writes, per command or query use case whose inputs carry closed-set codes, typed IDs, dates, months, decimals, or `shape` references (or a hand-written `ParseAdditional` partial hook), `<UseCase>Parsed.generated.cs` and `<UseCase>Parser.generated.cs` in `Application/UseCases/{Aggregates}/{Stem}/` or `Module/{Stem}/`: an `internal sealed partial record` holding the strongly typed values and an `internal sealed partial class` implementing `ICommandParser<{Message}, {UseCase}Parsed>` or `IQueryParser<{Message}, {UseCase}Parsed>` that parses raw inputs, returns `ParseResult.Invalid<{UseCase}Parsed>(failures)` on invalid values, and invokes `partial void ParseAdditional`.
- `settings-accessors` writes, per `setting` record, `{Pascal}SettingAccessor.generated.cs` in `Application/Settings/`: a typed accessor exposing the declared `default`, configuration section and property when keyed, numeric or duration range bounds, choices, and read-time `outOfRange` enforcement (`refuse`, `truncate`, or `degrade`).
- `aggregate-transition-guards` writes, per stateful aggregate, `{Root}.generated.cs` in `Domain/{Plural}/`: an `internal sealed partial class` companion holding typed `data[]` properties, `State` initialized to the creation target, and per-act guard methods refusing disallowed states with the mapped domain exception, calling `partial void {Act}Body(...)`, and assigning the target state.
- `mcp-tools` writes, when the `ai-mcp` extension is selected, `{Stem}McpTool.generated.cs` in `Mcp/{Aggregates}/{Stem}/` or `Mcp/Module/{Stem}/` for each MCP-exposed use case: an `internal sealed partial class` implementing `IMcpTool` with record-derived `InputSchemaJson`, `call.Identity` mediation, and `partial void ResolveContext`. Target options configure `mcpCallType`, `mcpResultStyle` (`ok` or `json-error`), and `connectionContextFields`.
- `scope-lookups` writes, per aggregate declaring `ownedBy`, `{Pascal}ScopeLookup.generated.cs` in `Infrastructure/Persistence/{Aggregates}/`: a projection-only `IScopeOwnerLookup<TId>` and `IScopeEventLookup<TId>` querying only declared scope columns or fields through Marten or EF Core without loading full aggregate documents.
- `read-model-projectors` writes, per read model, `{Pascal}Projector.generated.cs` in `ReadModels/{Plural}/`: partial `IEventHandler<TEvent>` handlers applying each field's `from` mapping and `accumulate` rule (`latest`, `sum`, `count`), clearing fields named in `erasedBy`, and removing rows on `removedBy` through the Marten session or EF Core `DbContext`.
- `cross-module-readers` writes, per read model, `Contracts/{Plural}/I{Pascal}Reader.generated.cs` (`FindByIdAsync` and single-field `FindBy{Field}Async` lookups) and `Infrastructure/Readers/{Plural}/{Marten|EfCore}{Pascal}Reader.generated.cs` replacing raw `mt_doc_*` cross-module lookups.
- `outbox-wiring` writes `Infrastructure/Messaging/{DomainEvent}Translator.generated.cs` (`IDomainEventTranslator<T>` delegating to `From` while preserving message identities across retries) and `Infrastructure/Messaging/{Module}OutboxWiring.generated.cs` (`ConfigureGeneratedOutbox`, `ContributeGeneratedRefusals`, `ContributeGeneratedRefusalProblems`, `ConfigureGeneratedLiteBus`, `AddRecurringJobs`, `AddGeneratedServices`, and `VerifyEventProducers`).
- `reaction-dispatch` writes `Application/Reactions/On{Fact}/{Name}EventHandler.generated.cs` dispatching declared `runs` and `onRefusal` effects with `from` mappings and idempotency keys, `Application/Jobs/{Job}/{Job}Schedule.generated.cs` and `{Job}Job.generated.cs` (`every`, `cron`, `at: startup`, `timeZone`, `batchSize`, `lease`), and `Application/Processes/{Stem}/{Stem}ProcessState.generated.cs` and `{Stem}ProcessOrchestrator.generated.cs` (`Steps`, `after`, `onHeld.retryAfter`, tenant-bearing `CorrelationKey`, `completesWith`). Target options set `subscriberNameAttribute` (`[SubscriberName]`) and `systemIdentityExpression` (default `ExecutionIdentity.System`).
- `recurring-jobs` writes, per scheduled `job` record declaring `runs` and a `schedule` or `cadence`, `Application/Jobs/{Job}/{Job}RecurringRegistration.generated.cs` wiring LiteBus `AddRecurring` or `AddRecurringBatch` with `every`, `cron`, `lease`, and `onFailure` error backoff (plus `OverrideCommand` and `OverrideOptions` partial hooks), and `Application/Jobs/{Job}/{Job}BatchSource.generated.cs` implementing `IRecurringCommandBatchSource<{Command}>` over `IRecurringTenantSource` (with `CreateTenantCommand` and `OverrideBatch` partial hooks) when `perTenant: true` or `scope: tenant`.
- `telemetry-wiring` writes `{Module}TelemetryWiring.generated.cs` per module, stamping `litespec.use_case`, `litespec.rules`, and `litespec.refusal` attributes onto mediation pipeline spans and counters.
- `scenario-tests` writes `{Module}ScenarioTests.generated.cs` partial xUnit test classes from `scenario.probe`, typed `examples` theory rows, and `competesWith` concurrency race declarations running both commands against a cloned store and asserting one winner, the exact concurrency refusal, and final state.
- `browser-scenario-harness` writes, for `svelte`, `scenarios.gen.ts` in the target folder: a typed operation table from `x-litespec-refusals` and records, a traffic recorder checking `x-litespec-use-case` response headers, and per-scenario Playwright fixtures locating `data-litespec-screen`, `data-litespec-action`, and `data-litespec-field`.
- `command-handlers` writes partial `ICommandHandler<TCommand, TResult>` files at `Application/UseCases/{Aggregates|Module}/{Stem}/{Message}Handler.generated.cs`, honoring `clockAbstraction` (`time-provider`, `execution-context`, or `handled-clock`), `notFoundException`, conditional persistence on `bool` aggregate acts, `partial void` sync hooks, and companion-detected async hooks.
- `query-handlers` writes partial `IQueryHandler<TQuery, TResult>` files for `ReadById` and `ListPaged` shapes using `pagingStyle` (`offset` or `opaque-cursor`), `notFoundException`, `hybrid-sqlite` SQL-vs-payload splitting, Marten `DocumentSql.StateIs*` filters, and `ApplyCustomFilter` or `ApplyPostLoadFilter` hooks.
- `external-systems` writes `Ports/{Pascal}/I{Pascal}.generated.cs`, port models, `Infrastructure/{Pascal}/` adapter, options, exception, and `Add{Pascal}HttpClient` registration from typed `send` operations and `httpClient`, plus `{Pascal}PortStub.generated.cs` when `portStubPath` is set.
- `notifications` writes `{Pascal}Notification.generated.cs`, `{Pascal}NotificationDeduplicationKey.generated.cs`, and `{Pascal}NotificationDispatcher.generated.cs` under `Application/Notifications/{NotificationPascal}/`, plus `NotificationRegistry.generated.cs`, using `typedParameters` and `messengerInterface`.
- `screen-data-slices` writes per included screen under `{screen}` (default `src/lib/screens/{screen}/`): `queries.generated.ts` (`{camel}QueryOptions`, `{screenBase}Permissions`, and hook re-exports), `commands.generated.ts` (`implements: "use-case/<id>#mutation"`, `{camel}MutationOptions`, invalidations, `refusalCodeOf*`, and exhaustive `refusalCopyFor*`), `prefetch.generated.ts`, and `+page.ts` loaders validating UUID params, parsing `searchParameters`, and respecting `audience` (`session`, `capability-token`, `device-key`, `static`). Screens with `slices: custom` are skipped, and `transport: server-session` or `offlineCapable: true` screens keep only route parameter helpers and `{screenBase}Permissions`.
- `screen-forms` writes `forms.generated.svelte.ts` runes controllers under `{screen}` for `form`, `wizard`, and `settings` screens when `@tanstack/svelte-form` is declared: binds `createForm` to HeyAPI's Zod schema (`zodExportPattern`, default `z{Pascal}Body`) and `extendSchema`, wires `{camel}MutationOptions(queryClient)`, parses RFC 7807 field errors (`fieldErrorsFromProblem`, `applyFieldProblems`), tracks `refusalCode` and `$derived` `refusalCopy`, and exposes `submit()`, `reset()`, and `leadsToHref()`. Opts out on `forms: custom`, `slices: custom` (when `forms` is unset), `transport: server-session`, `offlineCapable: true`, or non-form archetypes such as `workbench`.
- `screen-shells` writes opt-in slot-composed Svelte 5 shells (`ListScreenShell.generated.svelte`, `DetailScreenShell.generated.svelte`, `FormScreenShell.generated.svelte`, `SettingsScreenShell.generated.svelte`) once per frontend inside `src/`, emitting only archetypes where a page-placed screen declares `shell: generated` with required template facts. Non-CRUD screens (`workbench`, `report`, `wizard`, `home`, `outcome`, `auth`, `landing`, `custom`) stay `shell: custom` and record a sync error if they declare `shell: generated`. Set `floorplanImport` to import named floorplans from a UI package instead of local block wrappers.
- `withheld-tests` reads held-back YAML proof cases under `.litespec/proof/withheld/` and writes `WithheldTests.generated.cs` in the target folder, holding `ExpectedRuleIds`, one typed theory data class and partial test class per withheld file, and a completeness test class; hand-written companions supply only a `partial void` arrange hook.
- `stored-contracts` writes `StoredContractCatalog.generated.cs` in the target folder holding `StoredContractEntry(RecordId, typeof(T))` items in `Entries` and `StoredTypes` across every aggregate record, so renamed or missing aggregate types fail compilation instead of failing at runtime.

The `sync` targets share one list shape where each entry names `kind`, `stack`, `path`, and (for `dotnet`) `namespace`, plus optional target options documented in [Project File](../reference/project-file.md#the-sync-object):

| Target | Stack | Generated files | Hand-written override | Required configuration |
|:---|:---|:---|:---|:---|
| `module-wiring` | `dotnet` | `<Module>ModuleWiring.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace` |
| `closed-sets` | `dotnet` | `<Module>ClosedSets.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace`; optional `fromCodeHierarchy` |
| `efcore-repositories` | `dotnet` | `Infrastructure/Persistence/<Aggregates>/EfCore<Aggregate>Repository.generated.cs` | Hand partial methods suppress individual generated methods | `path`, `namespace`; optional `dbContext`, `persistenceDialect`, `classPrefix`, `tenantParamStyle`, `eraseReturnType`, `notFoundException` |
| `marten-repositories` | `dotnet` | `Infrastructure/Persistence/<Aggregates>/Marten<Aggregate>Repository.generated.cs` | Hand partial methods suppress individual generated methods | `path`, `namespace`; `orm: marten`; optional `baseClass`, `collectorInterface`, `classPrefix`, `emitBaseTypes`, `loadRequiredStyle`, `emitStoreAll` |
| `use-case-messages` | `dotnet` | `Inputs/<Message>.generated.cs` and `Outputs/<Result>.generated.cs` under `Application/UseCases/` or `Contracts/` | Hand-written `<Message>.cs` or `<Result>.cs` suppresses that file | `path`, `namespace`; optional `placement`, `visibility`, `recordStyle`, `actingAccountInterface`, `actingAccountClaimInput`, `actingAccountGuidMember` |
| `webapi-transport` | `dotnet` | `Requests/<Stem>(Route|QueryString|Request).generated.cs`, `Responses/<Stem>Response.generated.cs`, `<Stem>EndpointContract.generated.cs`, `<Stem>Endpoint.generated.cs` | Hand-written file of the same name suppresses that file | `path`, `namespace`; optional `endpointStyle`, `sessionBinder`, `moneyWireAmount`, `requestSuffix`, `responseSuffix`, `sessionIdConversion`, `nullableSession`, `returnStyle` |
| `svelte-use-case-hooks` | `svelte` | `<apiClient>/src/litespec/use-case-hooks.generated.ts` (or `<path>/use-case-hooks.generated.ts` pre-OpenAPI) | None; `litespec sync` rewrites the file on every run | `path` only; omit `namespace` |
| `calculation-examples` | `dotnet` | `<Module>CalculationExamples.generated.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace` |
| `aggregate-transitions` | `dotnet` | `<Module>AggregateTransitions.generated.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace` |
| `scenario-harness` | `dotnet` | `ScenarioHarness.generated.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace`; optional `assertionScope` |
| `efcore-configurations` | `dotnet` | `Infrastructure/Persistence/{Plural}/{Root}Configuration.generated.cs` | A hand-written configuration file for the same root suppresses the file | `path`, `namespace`; optional `persistenceDialect`, `dbContext` |
| `marten-configurations` | `dotnet` | `Infrastructure/Persistence/{Plural}/{Root}StoreConfiguration.generated.cs` or `{Module}StoreConfiguration.generated.cs` | A hand-written configuration file suppresses the file | `path`, `namespace`; optional `persistenceDialect`, `schemaPerModule`, `martenTenancy`, `indexStrategy` |
| `read-models` | `dotnet` | `ReadModels/{Plural}/{ReadModel}.generated.cs` | A hand-written non-generated file for the same read model suppresses the file | `path`, `namespace` |
| `contract-events` | `dotnet` | `Contracts/{Plural}/Events/{Event}.generated.cs` | A hand-written non-generated file for the same event suppresses the file | `path`, `namespace` |
| `rule-tables` | `dotnet` | `Domain/Rulebooks/{Table}.generated.cs` or `Rulebooks/{Model}.{Variant}/{Table}.generated.cs` | A hand-written non-generated file for the same table suppresses the file | `path`, `namespace` |
| `validators` | `dotnet` | `Application/UseCases/{Aggregates|Module}/{Stem}/{Message}Validator.generated.cs` | Non-partial or hand-written `ValidateAsync` suppresses the file | `path`, `namespace` |
| `parsers` | `dotnet` | `Application/UseCases/{Aggregates\|Module}/{Stem}/{UseCase}Parsed.generated.cs` and `{UseCase}Parser.generated.cs` | Non-partial or hand-written `ParseAsync` / parser interface suppresses the file | `path`, `namespace` |
| `settings-accessors` | `dotnet` | `Application/Settings/{Pascal}SettingAccessor.generated.cs` | Non-partial or hand-written `Resolve` suppresses the file | `path`, `namespace` |
| `aggregate-transition-guards` | `dotnet` | `Domain/{Plural}/{Root}.generated.cs` | Hand-written act methods suppress individual generated guards | `path`, `namespace` |
| `mcp-tools` | `dotnet` | `Mcp/{Aggregates|Module}/{Stem}/{Stem}McpTool.generated.cs` | Hand-written `IMcpTool` suppresses the file; `ResolveContext` partial coexists | `path`, `namespace`; `ai-mcp` extension; optional `mcpCallType`, `mcpResultStyle`, `connectionContextFields` |
| `scope-lookups` | `dotnet` | `Infrastructure/Persistence/{Aggregates}/{Pascal}ScopeLookup.generated.cs` | Hand-written `IScopeOwnerLookup` or `IScopeEventLookup` suppresses the file | `path`, `namespace`; optional `persistenceDialect`, `dbContext` |
| `read-model-projectors` | `dotnet` | `ReadModels/{Plural}/{Pascal}Projector.generated.cs` | None; hand partial methods extend the projector | `path`, `namespace`; optional `persistenceDialect`, `dbContext` |
| `cross-module-readers` | `dotnet` | `Contracts/{Plural}/I{Pascal}Reader.generated.cs` and `Infrastructure/Readers/{Plural}/{Marten|EfCore}{Pascal}Reader.generated.cs` | None; `litespec sync` rewrites the files on every run | `path`, `namespace`; optional `persistenceDialect`, `dbContext` |
| `outbox-wiring` | `dotnet` | `Infrastructure/Messaging/{DomainEvent}Translator.generated.cs` and `{Module}OutboxWiring.generated.cs` | Hand-written `IDomainEventTranslator<T>` suppresses the translator | `path`, `namespace` |
| `reaction-dispatch` | `dotnet` | `Application/Reactions/On{Fact}/{Name}EventHandler.generated.cs`, `Application/Jobs/{Job}/*`, `Application/Processes/{Stem}/*` | Hand-written non-partial or overriding methods suppress the file | `path`, `namespace`; optional `subscriberNameAttribute`, `systemIdentityExpression` |
| `recurring-jobs` | `dotnet` | `Application/Jobs/{Job}/{Job}RecurringRegistration.generated.cs` and optional `{Job}BatchSource.generated.cs` | Hand-written non-partial or overriding methods suppress the file | `path`, `namespace` |
| `telemetry-wiring` | `dotnet` | `{Module}TelemetryWiring.generated.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace` |
| `scenario-tests` | `dotnet` | `{Module}ScenarioTests.generated.cs` in the target folder | None; companion partial class supplies store execution | `path`, `namespace` |
| `browser-scenario-harness` | `svelte` | `scenarios.gen.ts` in the target folder | None; `litespec sync` rewrites the file on every run | `path` only; omit `namespace` |
| `command-handlers` | `dotnet` | `Application/UseCases/{Aggregates\|Module}/{Stem}/{Message}Handler.generated.cs` | Non-partial `{Message}Handler.cs`, `HandleAsync`, or hand `ICommandHandler` suppresses the file | `path`, `namespace`; optional `clockAbstraction`, `notFoundException` |
| `query-handlers` | `dotnet` | `Application/UseCases/{Aggregates\|Module}/{Stem}/{Message}Handler.generated.cs` | Hand-written handler or `IQueryHandler` suppresses the file | `path`, `namespace`; optional `pagingStyle`, `clockAbstraction`, `persistenceDialect`, `notFoundException` |
| `external-systems` | `dotnet` | `Ports/{Pascal}/*`, `Infrastructure/{Pascal}/*`, optional `{Pascal}PortStub.generated.cs` | Hand `I{Pascal}.cs` suppresses the system; partial adapter methods suppress generated methods | `path`, `namespace`; optional `portStubPath` |
| `notifications` | `dotnet` | `Application/Notifications/{NotificationPascal}/*`, `NotificationRegistry.generated.cs` | Non-partial `{Pascal}Notification.cs` suppresses the notification; partial methods suppress `Of` or `SendAsync` | `path`, `namespace`; optional `messengerInterface`, `portStubPath` |
| `screen-data-slices` | `svelte` | `{screen}/queries.generated.ts`, `commands.generated.ts`, `prefetch.generated.ts`, route `+page.ts` | `slices: custom` skips generation; `transport: server-session` or `offlineCapable: true` omits mutations, prefetch, and `+page.ts` | `path` with `{screen}`, `svelte-use-case-hooks`, frontend `client` |
| `screen-forms` | `svelte` | `{screen}/forms.generated.svelte.ts` for `form`, `wizard`, and `settings` screens | `forms: custom`, `slices: custom`, `transport: server-session`, or `offlineCapable: true` skips generation | `path` with `{screen}`, `@tanstack/svelte-form`, optional `zodExportPattern` |
| `screen-shells` | `svelte` | `{target}/{List\|Detail\|Form\|Settings}ScreenShell.generated.svelte` | Default `shell: custom` skips shell emission per screen; only `shell: generated` CRUD pages emit shells | `path` inside frontend `src/`; optional `floorplanImport` |
| `withheld-tests` | `dotnet` | `WithheldTests.generated.cs` in the target folder | None; hand-written partial companion supplies only an arrange hook | `path`, `namespace` |
| `stored-contracts` | `dotnet` | `StoredContractCatalog.generated.cs` in the target folder | None; `litespec sync` rewrites the file on every run | `path`, `namespace` |

Files sync writes carry the `#facet` marks their record determines: pipeline definitions carry `#authorization`, `#audit`, `#tenancy`, `#idempotency`, and `#hold`; validators and message types carry `#validation`, `#inputs`, and `#outputs`; transport models carry `#request`, `#route`, `#query-string`, and `#response`; state and selection types carry `#state`, `#schedule`, and `#selection`; event translators carry `#translation`. Idempotency definitions use LiteBus `8.3.0` with `ReplayResult = true` and `ReleaseClaimWhen`. Command use cases may declare `runsAs: system`, `access.recentSignInWindow`, and `access.condition`, which sync reads from the record. Roslyn preserves hand-written concerns in partial files, and orphan `*.generated.cs` files are removed on the next run.

When `paths.apiClient` is configured in `.litespec/project.yaml`, `litespec sync` writes shared `refusals.ts` (including `Record<RefusalCode, string>` meanings and localized refusal dictionary skeletons), `permissions.ts`, and `use-case-hooks.generated.ts` once into `<apiClient>/src/litespec/`, while writing `capabilities.ts`, `navigation.generated.ts`, and `screen-contracts.generated.ts` into each frontend frame (`<frontend>/src/lib/app/`). Without `paths.apiClient`, each frontend whose project file entry names a `client` receives `refusals.ts`, `permissions.ts`, `capabilities.ts`, and `screen-contracts.generated.ts` beside its client at `<client package>/src/litespec/`:

- `refusals.ts` holds every declared refusal code as a const array with its `RefusalCode` union type, a `Record<RefusalCode, string>` meanings map from the records, and per-use-case refusal dictionary skeletons (`en` messages from `results[].message` plus typed key maps for secondary locales).
- `permissions.ts` holds every declared permission id as a const object with its `PermissionId` type.
- `capabilities.ts` maps each screen route to the permissions the use cases the screen offers need, typed against `PermissionId`.

For each Svelte frontend, `screen-contracts.generated.ts` writes one typed contract object per screen binding its `id`, `route`, `archetype`, `template`, `shell` (`"ListScreenShell" | "DetailScreenShell" | "FormScreenShell" | "SettingsScreenShell" | null`), `transport`, `offlineCapable`, and `searchParameters`, with typed route-parameter href builders parsing both `[param]` and `{param}` segments for `route` and `leadsTo`, `RowFor<C>` column typing (`number` and configurable `Money`), per-offered-use-case operation IDs, refusal unions, and query keys, the permissions those use cases need, and the display states the screen declares.

The `template` line holds the component name of the default page template of the screen's archetype. The command reads the mapping from the UI Registry in the release's `registry/registry.json`, where each page template item names its archetype in `defaultTemplateFor` (`ListPage` for `list`, `PageFrame` for `custom`). A screen that declares no archetype gets `PageFrame`. The command stops with an error when no item serves the archetype, and `--check` reports a contract whose `template` names another component than the registry does.

The `template` line is read by the task packet (`litespec_task_packet`), by the scaffold (`litespec scaffold screen/<id>`), and by the route template rule (`@litespec/route-template`).

A list screen also gets its `columns`, the table column kind of each field of its list query, and its `list`: the choice filters the caller sets, the row identity, the detail screen a row opens, and the default page size, which is `null` when the query is not paged. A detail screen gets its `detail`: the read query, the route parameter that names the record, and the query's scalar output fields with their kinds.

A form screen gets its `form`: the command it submits and the caller inputs of that command, with the control facts each record type states. A wizard screen gets the same `form`, for its one command.

A settings screen gets its `settings`: one section for each command it offers, in record order, each with its command and fields. A route-bound field carries `fromRoute`, as `docs/core/ui-page-types.md` states. A report screen gets its `report`: the first offered query that is not a read of one record, its caller inputs as parameters, its list columns, and the commands it offers as exports. A workbench screen gets its `workbench`: the facts of its read, as a detail screen gets them, and one decision for each command it offers, with its fields. A report or workbench screen with no qualifying read gets no such block. The page templates read these blocks as `docs/core/ui-page-types.md` states.

When a use case, a permission, a refusal code, a route parameter, or an i18n key changes, `svelte-check` fails at once on the stale reference while the route files stay handcrafted `shadcn-svelte`.

The command also writes `src/lib/app/navigation.generated.ts` from the browser entry point's `navigation`: a plain TypeScript nav tree of groups, routes, labels, `permissions`, and detail-level visibility, with no style or density data, resolving or excluding parameterized routes cleanly.

A screen whose contract cannot render is reported with its file and reason while every other file is still written, and the command exits 1, so one unfinished screen does not hold back the contracts of the rest; `litespec model check` reports it as `sync-drift` on the screen record.

A C# target with no module holding its kind writes no files, and a TypeScript table with no entries writes no file. Rendering is deterministic: modules, files, and entries order by identifier, so two runs write byte-identical files.

Every file opens with a header line saying `litespec sync` wrote it from the records and naming the command to rerun, followed by `// <auto-generated/>`. The header carries no tool version. On its first run in a consumer, the command deletes the matching old `<Module><Kind>.generated.cs` file it replaces.

For a .NET stack the `path` may hold `{module}` for the record module name or `{Module}` for the same name in PascalCase, and each module writes its file into its own resolved folder. Without a placeholder each module writes into `<path>/<Module>/`. The `namespace` names the C# namespace with the same placeholders. For `kind: cast`, `path` and `namespace` name the target folder and namespace directly without module placeholders.

A `svelte` stack target writes `cast.ts` when `kind` is `cast`, `use-case-hooks.generated.ts` when `kind` is `svelte-use-case-hooks`, `scenarios.gen.ts` when `kind` is `browser-scenario-harness`, per-screen files under `{screen}` for `screen-data-slices` and `screen-forms`, and `*ScreenShell.generated.svelte` inside `src/` for `screen-shells`. Orphaned `*.generated.ts` and `*.generated.svelte.ts` files under `src/lib/screens/` and orphaned `*ScreenShell.generated.svelte` files under declared `screen-shells` folders are deleted on the next sync run.

With `--check` the command writes nothing, lists each file it would write, rewrite, or delete, and exits 1 when any would change.

With `--clients` the command also runs each configured client package's OpenAPI export script (`api:export`, `openapi:export`, or `export:openapi`) and `api:codegen` (or `openapi-ts -c openapi.config.ts`) after writing sync files. `--clients` cannot combine with `--check` or the scoped audit modes.

With `--audit` the command writes nothing and reports every `generated`, `suppressed`, `shape-refused`, or `unconfigured` artifact in the scope set by `--kind`, `--module`, and `--record`, printed as text or as `--format json`.

With `--diff-suppressed` the command writes nothing and prints a unified diff between each hand-written suppressor file in scope and the generated replacement it suppresses; it requires `--kind` and `--module` and accepts `--record`.

With `--adopt` the command deletes each verified hand-written suppressor file in scope and writes its generated replacement while preserving hand-written partial companions, refusing before changing anything when any slice in scope is `shape-refused` or unconfigured. It requires `--kind` and `--module`, accepts `--record`, and supports `--dry-run` to preview deletions and writes without changing disk.

When a record file does not parse, the command writes nothing, names each invalid file, and exits 2, so a synced file is never quietly short. When a target names an unsupported kind or stack combination, the command writes nothing and names each invalid target.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--check` | off | Writes nothing, lists each file that would change, and exits 1 when any would. |
| `--clients` | off | Runs each configured OpenAPI export and `@hey-api/openapi-ts` client regeneration step after writing sync files. |
| `--audit` | off | Writes nothing; prints every `generated`, `suppressed`, `shape-refused`, and `unconfigured` artifact in scope. |
| `--diff-suppressed` | off | Writes nothing; prints the unified diff of each suppressed file in scope. Requires `--kind` and `--module`. |
| `--adopt` | off | Deletes each verified suppressor in scope, writes its generated replacement, and preserves partial companions. Requires `--kind` and `--module`. |
| `--kind <kind>` | all kinds | Filters `--audit`, `--diff-suppressed`, or `--adopt` to one sync target kind. |
| `--module <module>` | all modules | Filters `--audit`, `--diff-suppressed`, or `--adopt` to one module. |
| `--record <id>` | all records | Filters `--audit`, `--diff-suppressed`, or `--adopt` to one record identifier. |
| `--format <text\|json>` | `text` | With `--audit`, prints audit entries as human text or as `json`. |
| `--dry-run` | off | With `--adopt`, prints the files adoption would delete, write, and preserve without changing disk. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The files are written, `--check` found every file current, or `--audit`, `--diff-suppressed`, or `--adopt` completed. |
| `1` | A file would change with `--check`, a target is invalid, the records cannot be read, a file cannot be written, `--adopt` refused a `shape-refused` or `unconfigured` slice, or a `--clients` step failed. |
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

Declare the Svelte screen data slice, form controller, and opt-in CRUD shell targets for the Claimwick web frontend. `screen-data-slices` and `screen-forms` require the `{screen}` placeholder, and `screen-shells` resolves inside the frontend's `src/` tree:

```yaml
sync:
  - kind: screen-data-slices
    stack: svelte
    path: apps/web/src/lib/screens/{screen}
  - kind: screen-forms
    stack: svelte
    path: apps/web/src/lib/screens/{screen}
    zodExportPattern: z{Pascal}Body
  - kind: screen-shells
    stack: svelte
    path: apps/web/src/lib/components/shells
    floorplanImport: "@claimwick/ui/floorplans"
```

Audit suppressed slices, inspect a unified diff, preview adoption, and adopt generated files for one Claimwick module:

```bash
litespec sync --root ../claimwick --audit --kind command-handlers --module spending --format json
litespec sync --root ../claimwick --diff-suppressed --kind command-handlers --module spending
litespec sync --root ../claimwick --adopt --kind command-handlers --module spending --dry-run
litespec sync --root ../claimwick --adopt --kind command-handlers --module spending
```

Declare the withheld proof test and stored contract catalog targets for a Claimwick integration test project:

```yaml
sync:
  - kind: withheld-tests
    stack: dotnet
    path: apps/api/tests/IntegrationTests/Withheld
    namespace: Claimwick.IntegrationTests.Withheld
  - kind: stored-contracts
    stack: dotnet
    path: apps/api/tests/IntegrationTests/Support
    namespace: Claimwick.IntegrationTests.Support
```

Declare the inbound parser and recurring job targets for the Claimwick spending module:

```yaml
sync:
  - kind: parsers
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
  - kind: recurring-jobs
    stack: dotnet
    path: apps/api/src/Modules/{module}
    namespace: Claimwick.{Module}
```

## Underneath

The command opens the consumer through the same root walk `litespec model check` uses, builds the project model, and renders every configured target, every frontend client, and every generated contract and app file in memory. `litespec model check` renders the same plan and reports each missing, differing, or replaced file as a `sync-drift` finding, so the check fails exactly when `sync` would write. Nothing beneath this command is separately runnable.
