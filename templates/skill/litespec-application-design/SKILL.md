---
name: litespec-application-design
description: Design an Application use case, handler, validator, LitePersist document/table map, vertical-slice WebApi endpoint, or LiteVerify verification suite in a LiteSpec .NET backend. Load before adding or restructuring Application, Persistence, WebApi, or Verification code.
metadata:
  generated-by: litespec
  litespec-release: 7.0.0
---

# Application, Persistence, WebApi, and Verification Skill

This skill governs every layer outside `Domain/` in a LiteSpec .NET backend built on **LiteBus**, **LitePersist**, and **LiteVerify**.

## Module Directory Layout

Every module lives in its own folder under `apps/api/Modules/<Module>/` alongside its contract and verification projects:

```text
apps/api/Modules/<Module>/
  <Product>.<Module>.Contracts/       # Public cross-module surface: Typed IDs, RefusalCodes, Permissions, public Queries/Commands/Events
  <Product>.<Module>/
    <Module>Module.cs                 # Composition entry point (DI, LitePersist maps, LiteBus handlers, refusal mappings)
    Domain/<Aggregate>/               # Pure domain model (see litespec-domain-design)
    Application/
      <Aggregate>/<UseCase>/          # Flat vertical slice: Command/Query, CommandResult/QueryResult, Handler, Validator
      Settings/                       # Typed IOptions<T> classes
    Infrastructure/
      Persistence/
        Maps/                         # Strongly-typed IDocumentMap<T> and ITableMap<T> classes
        Repositories/                 # Thin LitePersist repositories implementing Domain I<Aggregate>Repository
    WebApi/
      <Aggregate>/<UseCase>/          # Vertical-slice HTTP endpoint: Endpoint, Request (if body), Response
      Webhooks/<Webhook>/             # Verified external webhooks (HMAC signature checks)
  <Product>.<Module>.Verification/    # LiteVerify proofs: Z3 theorems, PCG64 properties, PostgreSQL 18 lifecycle + HTTP tests
```

## Application Layer: Thin, Predictable Vertical Slices

- Place use cases directly at `Application/<Aggregate>/<UseCase>/` (never nest an extra `UseCases/` folder).
- Use consistent suffixes across every use-case folder:
  - Commands: `<UseCase>Command`, `<UseCase>CommandResult`, `<UseCase>CommandHandler`, optional `<UseCase>CommandValidator`.
  - Queries: `<UseCase>Query`, `<UseCase>QueryResult` (plus `<UseCase>QueryResultItem` for lists/pages), `<UseCase>QueryHandler`.
- **Thin command handlers (~4 lines of core logic):** load aggregate(s) via repository, invoke the aggregate root method, stage back to the repository, and return `<UseCase>CommandResult`. Do not put domain rules, conditionals, or multi-step orchestration inside command handlers (`LS2098`-`LS2102` flag fat handlers and `*ContextLoader` classes).
- **Direct and streaming queries (no shadow `ReadModels/`):**
  - Query handlers read directly through LitePersist's `IReadSession` (compile-time LINQ interceptors) and project straight into `<UseCase>QueryResult`.
  - Use `IStreamQuery<TResult>` (`IStreamQueryHandler<,>`) for unbounded/collection lists (such as published price lists) so items stream without wrapper list classes or buffering.
  - Use seek pagination (`PageRequest` / `Page<T>`) for large per-tenant lists (statements, credit notes, orders).
  - Do not create `ReadModels/`, `ReadModelMappings/`, or `*ContextLoader` classes for business queries; if data is queried as part of a business use case, it belongs on an aggregate or relational table aggregate.
- **Validation is a sibling class:** Structural input validation lives in `<UseCase>CommandValidator` (`ICommandValidator<T>`), never mixed into the handler.
- **Never expose internal commands over HTTP:** Commands intended only for cross-module reactions (such as metering usage counters) stay in `<Module>.Contracts` / `Application/` with no HTTP endpoint.

## Persistence Layer: Strongly-Typed `LitePersist` Maps

- **One map per aggregate** under `Infrastructure/Persistence/Maps/`:
  - Document aggregates implement `IDocumentMap<TDocument>` and are declared **`partial`** (`internal sealed partial class PlanDocumentMap : IDocumentMap<Plan>`). `LitePersist.SourceGen` transitively walks `TDocument`'s entire reachable graph (concrete types, single-scalar value objects/typed IDs, external factory values like `Money`, and closed polymorphic unions using `$type`) and generates zero-reflection `[UnsafeAccessor]` JSON converters automatically. Never write manual `*DocumentCodecs` files unless overriding one exotic wire format via `builder.ConfigureSerialization(...)`.
  - High-contention relational counter/table aggregates implement `ITableMap<TEntity>` using `TableBuilder<TEntity>`.
- **Unbroken fluent chains with typed `ColumnRef` handles (`out var`):**
  - Declare each physical PostgreSQL column name once in `.Column("col_name", static x => ...)`.
  - Capture `out var col` only for columns reused in composite indexes, primary keys, tenant selectors, typed checks (`CheckNonNegative`, `CheckRange`, `CheckOneOf`), or `ReadWith(row => ...)`.
  - Use inline column callbacks (`static col => col.Precision(19, 4).UniqueIndex("...")`) for single-column modifiers and indexes.
  - Use `RowValues<TEntity>` (`row.Get(col)`) in `TableBuilder.ReadWith(...)` — zero magic numeric ordinals (`r.GetInt32(3)`).
  - Share `public static readonly ConstraintName` and `UniqueScope` constants between the map and `<Module>Module.Configure<Module>Refusals(...)` so constraint names never drift.
- **Repositories are thin adapters:** Named `<Aggregate>Repository` (not `LitePersist<Aggregate>Repository`), implementing `I<Aggregate>Repository` in 15-40 lines over `IWriteSession` / `IReadSession`.

## WebApi Layer: Vertical-Slice ASP.NET Core Minimal APIs

- Keep HTTP endpoints as pure ASP.NET Core Minimal APIs in vertical-slice folders `WebApi/<Aggregate>/<UseCase>/`:
  - `<UseCase>Endpoint.cs` implementing `I<Module>Endpoint` (`void MapEndpoint(IEndpointRouteBuilder routes)`).
  - `<UseCase>Request.cs` (only when the endpoint takes a JSON body; never accept tenant/actor IDs from request bodies — bind them from route/auth context).
  - `<UseCase>Response.cs` (dedicated HTTP wire model using primitives and `MoneyDto`; **never** return `CommandResult`, `QueryResult`, domain IDs, or `Page<T>` directly onto the HTTP wire).
- **Zero dead boilerplate files:** Do not create per-endpoint `*EndpointContract`, `*Permissions`, `*RefusalCodes`, or `WebApi/Refusals/*RefusalFields` files, and do not wrap single files in `Requests/` or `Responses/` subfolders.
- **Wire LiteBus HTTP bridges cleanly:**
  - Use `commands.TrySendAsync(...)` / `queries.TryQueryAsync(...)` + `result.ToHttpResult(httpContext, ...)` from `LiteBus.Extensions.AspNetCore`.
  - Attach `.RequireAuthorization(<Module>Permissions.*)` (or explicit `.AllowAnonymous()`), `.WithIdempotencyKey()` + `new CommandMediationSettings().WithIdempotencyKey(httpContext)` on monetary writes, and `.Produces<TResponse>(...)` / `.ProducesProblem(...)`.
  - Register all module refusal codes once in `IRefusalProblemCatalog` and classify `DomainException`s via `IFaultRefusalClassifier`.
  - External webhooks live in `WebApi/Webhooks/<Webhook>/` with constant-time HMAC signature + replay window verification.

## Verification Layer: `LiteVerify` Beside the Module

- Every module has one `<Product>.<Module>.Verification` project beside it using `LiteVerify` (no separate `*.UnitTests` / `*.IntegrationTests` / `*.AcceptanceTests` split).
- Combine four proof layers in one fast run:
  1. `Theorems/`: Z3 formal mathematical proofs on pricing, VAT, allowances, and credit caps.
  2. `Properties/`: PCG64 deterministic property tests.
  3. `<Aggregate>/`: real PostgreSQL 18 + LitePersist + LiteBus lifecycle suites (isolated cloned databases).
  4. `WebApi/`: real ASP.NET Core Kestrel HTTP suites verifying auth (`401`/`403`), `Idempotency-Key` (`400`), RFC 9457 ProblemDetails refusal codes (`404`/`409`/`422`), streaming, seek pagination, and HMAC webhook verification.

## Refuse Five Shortcuts

Do not return `CommandResult` or `QueryResult` directly from HTTP endpoints. Map to dedicated `WebApi/` `Response` types.

Do not group all aggregate routes into one controller-style `*Endpoints.cs` class. Keep one vertical-slice folder and `Endpoint` class per HTTP use case.

Do not write manual JSON codec registries (`*DocumentCodecs.cs`). Mark `IDocumentMap<T>` classes `partial` and let `LitePersist.SourceGen` emit zero-reflection converters.

Do not read `DbDataReader` by magic numeric ordinals (`r.GetInt32(3)`). Use `TableBuilder.ReadWith(row => ...)` with typed `ColumnRef` handles (`row.Get(paidTickets)`).

Do not create `*ContextLoader` classes or put business logic inside command/query handlers. Keep command handlers to ~4 lines calling the aggregate root.
