# .NET Persistence

**Stack:** dotnet
**Concern:** infrastructure

This page states how a .NET 11 backend persists aggregates, relational counters, and outbox envelopes through PostgreSQL and LitePersist. It is for developers who write document maps, table maps, and repositories. Storage flows through one unit of work and compile-time LitePersist maps with no parallel persistence DTOs and no manual JSON codecs.

## Concepts

### LitePersist Maps and Repositories

The .NET 11 persistence binding is `postgresql` with `litepersist`. Each aggregate root persists directly through a compile-time `IDocumentMap<T>` (or `ITableMap<T>` for relational tables such as atomic usage counters) co-located beside its repository under `Infrastructure/Persistence/{Aggregate}/`:

```text
Infrastructure/Persistence/
  Expenses/
    ExpenseDocumentMap.cs
    ExpenseRepository.cs
  MonthlyUsages/
    MonthlyUsageTableMap.cs
    MonthlyUsageRepository.cs
```

Separate `Infrastructure/Persistence/Maps/` or `Infrastructure/Persistence/Repositories/` bucket folders are retired (`LS2103`). Each map declares its table and module schema, tenant column, typed-identifier mapping, unique indexes, cross-aggregate uniqueness scopes, and `.DomainEvents(...)` harvest hook directly on the aggregate root without manual JSON converters or parallel persistence models.

### Unit of Work, Concurrency, and Conflict Mapping

Every command runs inside one scoped LitePersist unit of work managed by the LiteBus pipeline. Command handlers load and stage aggregates through Domain repository interfaces and never call save or commit methods directly (`LS2062`, `LS2067`). Optimistic concurrency uses LitePersist version tracking (`LS2066`), and PostgreSQL unique indexes and uniqueness scopes map to stable domain refusal codes in `{Module}Module` via `LitePersistFaultRefusalOptions.MapConstraint(...)` and `MapScope(...)`.

## Standards

### Stage Aggregate Writes Through Repositories

**ID:** `litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories`

**Strength:** required

**Applies to:** artifact: command-handler

**Statement:** A command handler MUST reach persistence only through a Domain repository, never directly through a database session or context.

**Rationale:** Infrastructure implements each Domain repository over LitePersist, so the handler loads and stages aggregates without naming provider types or committing early. This provision binds `litespec/core/backend-persistence#stage-aggregate-writes-through-domain-repositories` for .NET.

**Example:** The Claimwick submit-expense handler injects `IExpenseRepository`, calls `Expense.Submit(...)`, stages the aggregate, and lets the pipeline commit once.

**Checked by:** `dotnet build` reports `LS2004` for a command handler writing directly through a store session, `LS2052` for a repository reaching outside its aggregate boundary, `LS2062` for a handler or repository calling commit or save directly, and `LS2067` for a commit called outside the single Platform commit post-handler.

### Store Each Aggregate Root as Its Own Stored Model

**ID:** `litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** LitePersist MUST map each aggregate root directly via `IDocumentMap<T>` or `ITableMap<T>`, with no parallel persistence model for an aggregate.

**Rationale:** A parallel persistence DTO duplicates the aggregate shape in Infrastructure and splits behavior from storage. Compile-time LitePersist maps serialize typed identifiers, closed-set unions, and value objects directly while Domain carries zero persistence or serialization attributes. This provision binds [Backend Persistence](../../core/backend-persistence.md) for .NET.

**Example:** `ExpenseDocumentMap` in `Infrastructure/Persistence/Expenses/` maps `Expense` directly to `spending.expenses` with its tenant column, unique index, and `.DomainEvents(...)` harvest hook beside `ExpenseRepository`.

**Reviewed for:** Is every aggregate persisted directly through its co-located `{Root}DocumentMap.cs` or `{Root}TableMap.cs` without parallel persistence models?

### Keep Pipeline-Owned Collaborators Out of Handlers

**ID:** `litespec/packs/dotnet/persistence#keep-pipeline-owned-collaborators-out-of-handlers`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler

**Statement:** A command or query handler MUST NOT take a pipeline-owned collaborator, such as `IUnitOfWork`, `IIdempotencyStore`, or `ITransactionalOutbox`, through its constructor.

**Rationale:** The pipeline owns the unit of work, idempotency, outbox harvesting, and conflict classification. Injecting those collaborators into a handler splits commit ownership across handlers. This provision binds `litespec/core/backend-persistence#keep-uniqueness-out-of-handlers` for .NET.

**Example:** Claimwick handlers inject only repositories, options, or readers and never accept `IUnitOfWork` or `ITransactionalOutbox`.

**Checked by:** `dotnet build` reports `LS2016` for a command or query handler whose constructor takes a pipeline-owned type.

## Conventions

None.
