# Persistence Layer

LiteSpec standardizes on PostgreSQL 18 and LitePersist (`LitePersist.Abstractions`, `LitePersist.Core`, `LitePersist.PostgreSql`, `LitePersist.LiteBus`, `LitePersist.SourceGen`). Every aggregate persists through a strongly typed document or table map co-located beside its repository.

## Co-Located Aggregate Persistence Folders

Place each aggregate's LitePersist map and thin repository together under `Infrastructure/Persistence/<AggregatePlural>/`, never split into separate `Maps/` and `Repositories/` buckets (`LS2103`):

```text
Infrastructure/
  Persistence/
    ExpenseClaims/
      ExpenseClaimDocumentMap.cs    # partial class : IDocumentMap<ExpenseClaim>
      ExpenseClaimRepository.cs     # internal sealed class : IExpenseClaimRepository
```

## LitePersist Map and Codec Rules

- **Source-generated JSON serialization:** Declare each document map as `internal sealed partial class <Aggregate>DocumentMap : IDocumentMap<T>` (or `ITableMap<T>`) and let `LitePersist.SourceGen` generate zero-reflection serialization codecs at compile time. Write no hand-coded JSON codec classes.
- **Fluent mapping and zero-ordinal reads:** Configure table names, primary keys, indexed columns, and generated `out var` `ColumnRef` handles in an unbroken fluent chain, using strongly typed `RowValues<T>` reads rather than positional column ordinals.
- **Optimistic concurrency:** Keep optimistic concurrency version checking enabled on every aggregate persistence map (`LS2066`).
- **Indexed queries:** Always filter persisted collections with an indexed `.Where(...)` predicate before loading lists to prevent multi-tenant full-table scans (`LS2053`).

## Single-Commit Command Pipeline

- **Repositories stage writes only:** Command handlers mutate aggregates and stage them exclusively through their Domain repository (`LS2004`). Repositories never touch sibling aggregates (`LS2052`) and never commit sessions directly (`LS2062`).
- **One commit per command:** Only the single Platform commit post-handler commits the scoped LitePersist session and stages LiteBus outbox events atomically at the end of the command pipeline (`LS2067`).
- **No raw SQL leaks:** Keep raw SQL, `NpgsqlCommand`, and table string literals restricted to sanctioned `Infrastructure/Persistence` and `Platform/Persistence` slots (`LS2090`).
- **Explicit not-found refusals:** Translate missing aggregate loads into declared Domain not-found exceptions rather than throwing generic `InvalidOperationException` or `KeyNotFoundException` (`LS2035`).
