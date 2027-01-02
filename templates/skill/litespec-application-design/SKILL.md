---
name: litespec-application-design
description: Design an Application use case, handler, validator, Options class, LitePersist document/table map, or vertical-slice WebApi endpoint in a LiteSpec .NET backend. Load before adding or restructuring Application, Options, Persistence, or WebApi code.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# Application, Options, Persistence, and WebApi Skill

This skill governs every non-Domain production layer in a LiteSpec .NET backend built on LiteBus and LitePersist. For `*.Verification` suites, load `litespec-verification-design`.

## Module Directory Layout

Every module lives in its own folder under `apps/api/Modules/<Module>/` alongside its contract and verification projects:

```text
apps/api/Modules/<Module>/
  <Product>.<Module>.Contracts/       # Public cross-module surface: Typed IDs, RefusalCodes, Permissions, Events, *Operation / *OperationResult contracts
  <Product>.<Module>/
    <Module>Module.cs                 # Composition entry point (DI, LitePersist maps, LiteBus handlers, refusal mappings, ValidateOnStart options)
    Options/                          # Public compose-time module *Options classes (with SectionName + ValidateOnStart)
    Domain/                           # Pure domain model (see litespec-domain-design)
    Application/
      <PluralOfAggregateRoot>/<UseCase>/          # Flat cohesive internal vertical slice: Command/Query, CommandResult/QueryResult, Handler, Validator
    Infrastructure/
      Persistence/
        <PluralOfAggregateRoot>/                  # Co-located strongly-typed IDocumentMap<T>/ITableMap<T> + thin <AggregateRoot>Repository
    ModuleApi/
      <PluralOfAggregateRoot>/<UseCase>/          # Vertical-slice in-process boundary adapter: internal sealed <UseCase>OperationHandler delegating to Application/
    WebApi/
      <PluralOfAggregateRoot>/<UseCase>/          # Vertical-slice HTTP endpoint: Endpoint, Request (if body), Response
      Webhooks/<Webhook>/                         # Verified external webhooks (HMAC signature checks + provider translation)
  <Product>.<Module>.Verification/    # LiteVerify proofs: Z3 theorems, PCG64 properties, startup options, PostgreSQL 18 lifecycle + ModuleApi + HTTP tests
```

## Application Layer: Thin, Predictable Vertical Slices

- Place use cases directly at `Application/<PluralOfAggregateRoot>/<UseCase>/` (never nest an extra `UseCases/` folder).
- **Cross-layer aggregate folder parity (`LS1040`):** Reuse the exact `Naming.PluralPascal(rootName)` folder from `Domain/<PluralOfAggregateRoot>/` across `Infrastructure/Persistence/`, single-aggregate `Application/` and `ModuleApi/` handlers (exempting `Processes`, `Reactions`, `Jobs`, `Reports`, `Notifications`, `Contexts`, `ExternalSystems`, `ReadModels`, `Settings`, `Services`), and `WebApi/` endpoints (exempting `Reports`, `Webhooks`). Keep every module HTTP endpoint implementing `I*Endpoint` under `WebApi/` rather than `Mcp/` or `Application/`.
- Use consistent suffixes across every use-case folder:
  - Commands: `<UseCase>Command`, `<UseCase>CommandResult`, `<UseCase>CommandHandler`, optional `<UseCase>CommandValidator`.
  - Queries: `<UseCase>Query`, `<UseCase>QueryResult` (plus `<UseCase>QueryResultItem` for lists/pages), `<UseCase>QueryHandler`, optional `<UseCase>QueryValidator`.
- Keep EVERY `Application/` command, query, result, validator, and handler `internal sealed` inside its own `Application/<Aggregate>/<UseCase>/` folder (never move internal Application messages into `<Module>.Contracts`; only `<Module>.Contracts` types, `Options/*Options`, `WebApi` Request/Response contracts, and `<Module>Module` stay `public`). Use explicit constructors (`private readonly` fields) and explicit `required` + `init` properties on models/messages; never use primary constructors on any `class`, `struct`, `record`, or `record struct` (`LS3005`).
- Cross-module operations belong in `*.Contracts` + `ModuleApi/`:
  - Publish `<UseCase>Operation` (`: IProducesResult<<UseCase>OperationResult>`, plus `: IReadOnlyMessage` for read-only operations) and `<UseCase>OperationResult` inside `<Product>.<Module>.Contracts/<Aggregate>/<UseCase>/`. Keep `*.Contracts` free of `LiteBus.Commands.Abstractions` and `LiteBus.Queries.Abstractions` (reference `LiteBus.Messaging.Abstractions` and `LiteBus.Events.Abstractions` only).
  - Implement one thin `internal sealed` `<UseCase>OperationHandler` (`: IAsyncMessageHandler<<UseCase>Operation, <UseCase>OperationResult>`) in `ModuleApi/<Aggregate>/<UseCase>/`, translating boundary fields and delegating to internal `Application/` through `ICommandMediator`, `IQueryMediator`, or `ICommandBatchMediator`.
  - Cross-module callers invoke operations via `IMessageMediator` (`MediateAsync`, `TryMediateAsync`, `StreamAsync`). Configure `ForbidNestedCommands()` and `ForbidMultipleCommandsPerScope()` on the LiteBus command module so a `ModuleApi` adapter commits at most one command per boundary call and another module's `ICommandHandler` cannot nest a write operation.
- Thin command handlers: load aggregate(s) via repository (and narrow rulebook profiles/rules when needed), invoke clean Domain factories and one cohesive atomic aggregate root method, stage back to the repository, and return `<UseCase>CommandResult`. Do not put domain rules, conditionals, duplicated value-object parsing helpers, boolean-to-union sequencing, domain identifier/email formatting strings, defensive `Options` fallbacks, or multi-step orchestration inside command handlers (`LS2098` through `LS2102` enforce thin budgets across both entry methods and private helpers and forbid private Domain-assembly helpers in `ICommandHandler`; `LS2109` forbids throwing non-lookup/non-conflict `DomainException`s directly from command handlers; `LS2110` forbids calling two or more distinct mutating methods on the same aggregate instance inside one command handler). Validate `Options` at startup and expose normalized values from the options class rather than re-validating in handlers.
- One mutated aggregate type per `ICommandHandler` (`LS1037`): keep each command scoped to a single aggregate root type (storing two instances of the same root, such as an atomic reversal pair, remains allowed). Use a process orchestrator or reaction for sequential cross-aggregate workflows.
- Explicit vertical-slice commands instead of status-dispatcher bags (`LS2107`): never route one command handler across 3 or more distinct mutating aggregate methods by switching on a `*Status`, `*Kind`, `*Action`, `*Mode`, `*Operation`, or `*Type` discriminator. Create one command, validator, handler, and endpoint per business action.
- Keep host composition projects (`*.WebApi`, `*.Api`, `*.Host`, `*.Worker`) free of persistence maps and domain entities (`LS2106`): never place `IDocumentMap<T>`, `ITableMap<T>`, `IAggregateRoot`, or `IEntity` types inside a Host project. Those belong inside module `Domain/` and `Infrastructure/Persistence/` folders.
- Direct and streaming queries (no shadow `ReadModels/`):
  - Query handlers read directly through LitePersist's `IReadSession` (compile-time LINQ interceptors) and project straight into `<UseCase>QueryResult`.
  - Use `IStreamQuery<TResult>` (`IStreamQueryHandler<,>`) for unbounded/collection lists (such as published price lists) so items stream without wrapper list classes or buffering.
  - Use seek pagination (`PageRequest` / `Page<T>`) for large per-tenant lists (invoices, credit notes, orders).
  - Do not create `ReadModels/`, `ReadModelMappings/`, or `*ContextLoader` classes for business queries; if data is queried as part of a business use case, it belongs on an aggregate or relational table aggregate.
- Validation is a sibling class: structural input validation lives in `<UseCase>CommandValidator` (`ICommandValidator<T>`) or `<UseCase>QueryValidator` (`IQueryValidator<T>`), never mixed into the handler.
- Never expose internal-only commands over HTTP: operations intended only for cross-module reactions (such as metering usage counters) stay in `<Module>.Contracts` + `ModuleApi/` + `Application/` with no HTTP endpoint in `WebApi/`.
- Keep `Application/` provider-agnostic: never name payment processors or external vendors (such as Stripe, Mollie, or Adyen) in Application commands, queries, or handlers. Accept generic `ProviderCode`, `ExternalCustomerId`, and `ExternalSubscriptionId` inputs instead.
- Public compose-time options live at module root (`Options/`): do not create `Application/Settings/`. Place operator/deployment-level `*Options` classes (such as `InvoiceIssuerOptions` and `StripeBillingWebhookOptions`) under `Options/` beside `<Module>Module.cs`, each declaring `public const string SectionName` and validated at host startup via `.ValidateOnStart()`.

## Dated Rulebooks: Model Behavior vs Pure Data Variant Sets

Statutory laws, tax rates, thresholds, filing deadlines, retention periods, and starter charts are never hardcoded as bare `const` numbers in modules or exposed through global mutable static service locators. Organize every rulebook area under `apps/api/Rulebooks/` (flat `Rulebooks/<Product>.<Area>[.<Variant>]/` or grouped `Rulebooks/<Area>/<Product>.<Area>[.<Variant>]/`) with `LiteSpec.Analyzers` enabled:

- **Rulebook Model (`<Product>.<Area>`):** Owns all row schemas, dated-table storage (`DatedRule<T>`, `DatedRuleTable<TKey, TValue>`), fail-closed missing-rule exception, startup overlap/coverage validation, one data-only variant set contract (such as `IJurisdictionRuleSet`), one Model-owned `Registry` indexing all registered sets once at startup, and **narrow, role-specific read interfaces** (for example `IJurisdictionProfileRulebook`, `IVatRulebook`, `IIncomeAndCorporateTaxRulebook`, `IRetentionRulebook`, `IStarterChartRulebook`) rather than a single fat god-interface.
- **Variant Sets (`<Product>.<Area>.<Variant>`):** Carry **only** `internal static readonly` typed data rows built through Model constructors and literal value factories plus one thin `<Variant>RuleSet` exposing `IReadOnlyList<...>` properties. Variant sets contain zero `if`, `switch`, loops, throws, or lookup methods (`LS2039`).
- **Composition and Module Consumption:** Register variant sets and the Model registry once as DI singletons in the Host composition root, validating coverage at startup before serving traffic. Modules inject only the narrow read interface(s) they use, never reference a variant set directly (`LS2038`), and never construct rulebook keys from raw string literals outside variant sets (`LS2040`). Resolve rules by `(country/scope, role, date)` in Application handlers and pass resolved immutable rule values into pure Domain methods.
- **Engineering constants vs statutory rules:** Use `const` / `static readonly` only for non-statutory engineering/protocol constants (DB schema/table/column names, token prefixes, XML/MT940 tags, HTTP routes), never for dated laws or rates.

## Persistence Layer: Co-Located Strongly-Typed `LitePersist` Slices

- Co-locate map and repository per aggregate under `Infrastructure/Persistence/<Aggregate>/` (no horizontal `Maps/` + `Repositories/` split), mirroring `Domain/<Aggregate>/`, `Application/<Aggregate>/`, and `WebApi/<Aggregate>/`:
  - Document aggregates implement `IDocumentMap<TDocument>` and are declared `partial` (`internal sealed partial class PlanDocumentMap : IDocumentMap<Plan>`). `LitePersist.SourceGen` transitively walks `TDocument`'s entire reachable graph (concrete types, single-scalar value objects/typed IDs, external factory values like `Money`, and closed polymorphic unions using `$type`) and generates zero-reflection `[UnsafeAccessor]` JSON converters automatically. Never write manual `*DocumentCodecs` files unless overriding one exotic wire format via `builder.ConfigureSerialization(...)`.
  - High-contention relational counter/table aggregates implement `ITableMap<TEntity>` using `TableBuilder<TEntity>`.
- Unbroken fluent chains with typed `ColumnRef` handles (`out var`):
  - Declare each physical table, schema, column, index, and constraint name once as a constant or `static readonly` field on a shared `*PersistenceSchema` class and reference it in `ToTable`, `Column`, `GeneratedColumn`, `Index`, `UniqueIndex`, `Unique`, `PrimaryKey`, and `HasConstraintName` calls; never pass inline string literals or interpolated strings (`LS2108`).
  - Keep raw Postgres and SQLite access (`mt_doc_`, `sqlite_master`, `PRAGMA `, `FromSql*`, `ExecuteSql*`, `NpgsqlCommand`, `SqliteCommand`, `SqliteConnection`) inside sanctioned `Infrastructure/Persistence` or `Platform/Persistence` slots (`LS2090`).
  - Capture `out var col` only for columns reused in composite indexes, primary keys, tenant selectors, typed checks (`CheckNonNegative`, `CheckRange`, `CheckOneOf`), or `ReadWith(row => ...)`.
  - Use inline column callbacks (`static col => col.Precision(19, 4).UniqueIndex("...")`) for single-column modifiers and indexes.
  - Use `RowValues<TEntity>` (`row.Get(col)`) in `TableBuilder.ReadWith(...)` with zero magic numeric ordinals (`r.GetInt32(3)`).
  - Share `public static readonly ConstraintName` and `UniqueScope` constants between the map and `<Module>Module.Configure<Module>Refusals(...)` so constraint names never drift.
- Repositories are thin adapters: named `<Aggregate>Repository` (not `LitePersist<Aggregate>Repository`), implementing `I<Aggregate>Repository` in 15 to 40 lines over `IWriteSession` / `IReadSession`.

## WebApi Layer: Vertical-Slice ASP.NET Core Minimal APIs

- Keep HTTP endpoints as pure ASP.NET Core Minimal APIs in vertical-slice folders `WebApi/<Aggregate>/<UseCase>/`:
  - `<UseCase>Endpoint.cs` implementing `I<Module>Endpoint` (`void MapEndpoint(IEndpointRouteBuilder routes)`).
  - `<UseCase>Request.cs` (only when the endpoint takes a JSON body; never accept tenant or actor IDs from request bodies, bind them from route or auth context).
  - `<UseCase>Response.cs` (dedicated HTTP wire model using primitives and `MoneyDto`; never return `CommandResult`, `QueryResult`, domain IDs, or `Page<T>` directly onto the HTTP wire).
- Zero dead boilerplate files: do not create per-endpoint `*EndpointContract`, `*Permissions`, `*RefusalCodes`, or `WebApi/Refusals/*RefusalFields` files, and do not wrap single files in `Requests/` or `Responses/` subfolders.
- Wire LiteBus HTTP bridges cleanly:
  - Use `commands.TrySendAsync(...)` / `queries.TryQueryAsync(...)` plus `result.ToHttpResult(httpContext, ...)` from `LiteBus.Extensions.AspNetCore`.
  - Attach `.RequireAuthorization(<Module>Permissions.*)` (or explicit `.AllowAnonymous()`), `.WithIdempotencyKey()` plus `new CommandMediationSettings().WithIdempotencyKey(httpContext)` on monetary writes, and `.Produces<TResponse>(...)` / `.ProducesProblem(...)`.
  - Register all module refusal codes once in `IRefusalProblemCatalog` and classify `DomainException`s via `IFaultRefusalClassifier` (using `AddLiteDomainRefusalClassification()` / `DomainExceptionRefusalClassifier` from `LiteDomain.LiteBus` in Host/WebApi composition).
  - Keep `LiteDomain.LitePersist` (`IPersistedEntityId<TSelf>`) in `Kernel/` and `*.Contracts` typed IDs (and organize `<Product>.Kernel` into topic folders such as `Identities/`, domain-specific topic folders, and `Values/` with at most 10 files per folder and zero 1-file folders). Keep `Domain/` free of `LiteDomain.LitePersist` and `LiteDomain.LiteBus` imports.
  - External webhooks live in `WebApi/Webhooks/<Webhook>/` with constant-time HMAC signature and replay window verification and act as the provider anti-corruption boundary, translating vendor-native statuses and payloads into canonical provider-agnostic Application commands (such as `SyncExternalSubscriptionCommand`) so zero vendor names enter `Application/` or `Domain/` and zero `Domain/` types enter `WebApi/`.

## Verification Layer: `LiteVerify` Beside the Module

Every module holds one `<Product>.<Module>.Verification` executable beside it using `LiteVerify` rather than separate `*.UnitTests`, `*.IntegrationTests`, or `*.AcceptanceTests` projects. Load `litespec-verification-design` before writing or refactoring verification suites so every `.litespec/` contract maps to Z3 `[Theorem]` + real-code `[Property]`, real-aggregate `StateMachine<TState>` `[Simulation]`, pre-baked `PostgresTemplate<TState>` savepoints, `ClonedDatabase` + `Verify.RaceAsync` races, `OutboxDriver`, or thin HTTP wire checks.

## Refuse Five Shortcuts

Do not return `CommandResult` or `QueryResult` directly from HTTP endpoints. Map to dedicated `WebApi/` `Response` types.

Do not group all aggregate routes into one controller-style `*Endpoints.cs` class. Keep one vertical-slice folder and `Endpoint` class per HTTP use case.

Do not write manual JSON codec registries (`*DocumentCodecs.cs`). Mark `IDocumentMap<T>` classes `partial` and let `LitePersist.SourceGen` emit zero-reflection converters.

Do not read `DbDataReader` by magic numeric ordinals (`r.GetInt32(3)`). Use `TableBuilder.ReadWith(row => ...)` with typed `ColumnRef` handles (`row.Get(paidTickets)`).

Do not create `*ContextLoader` classes or put business logic inside command/query handlers. Keep command handlers to ~4 lines calling the aggregate root.
