# Store Each Aggregate Root as Its Own Stored Model

A project maps each aggregate root itself and writes no parallel persistence model for an aggregate. Marten stores the root as a document, and EF Core maps it to a hybrid row with a JSON document column and indexed columns. Infrastructure owns the mapping contract, so Domain carries no persistence attribute.

## Context

The repository examples load the aggregate type, but the pages did not say whether Infrastructure may introduce a second stored type. A parallel document or row model duplicates the aggregate shape, adds mapping code, and lets query handlers read a persistence type that Application cannot reference. The storage decision must also work for private setters, closed-set states, value objects, and typed identifiers without moving mapping concerns into Domain.

## Options

LiteSpec compared 2 options for aggregate storage. The table sets each option against the same two points: what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Map each aggregate root itself through the provider's document or hybrid-row mapping, with the contract owned in Infrastructure | One shape from the handler to the store, no parallel persistence model, and queries read the aggregate shape through the configured read context. | Infrastructure owns serializers or JSON converters, value converters, discriminators, indexed columns, non-public access, and optimistic concurrency. |
| Let each project choose between mapping the aggregate and writing parallel persistence types | Projects keep their existing persistence habit. | Two models of one thing, mapping code between them, and reads split across both. |

## Decision

Marten stores each aggregate root as its own document. EF Core maps each aggregate root to a hybrid row: one JSON document column holds the aggregate shape, and indexed columns hold the values used by queries, uniqueness rules, and concurrency checks. Neither provider introduces a parallel persistence model for an aggregate.

The Infrastructure store setup carries the alias or table mapping, typed-identifier and money converters, serializer or JSON configuration, discriminator registration, indexed columns, and optimistic concurrency token. Domain carries no persistence attribute.

## Consequences

The provision is `litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document`. Query handlers read the aggregate shape through `IQuerySession` for Marten or `IReadDbContext` for EF Core. LS2018 names the fix when an Application query names an Infrastructure persistence type: read the aggregate shape through the configured context.

The Marten-specific typed-identifier rules compare underlying values in PostgreSQL queries and load keyed documents one at a time. EF Core value converters translate typed identifiers inside LINQ queries, so those Marten rules do not reject a correctly converted EF Core query. Raw SQL still binds underlying values.

EF Core configurations and hybrid-row mappings live under `<Module>/Infrastructure/Persistence/{Aggregates}/`. Reviewed versioned migrations live under `Platform/Persistence/Migrations/`. A single-instance embedded SQLite host can apply those reviewed migrations before readiness. A query-shaped read model still serves queries under `litespec/core/backend-persistence#add-read-documents-for-query-shaped-data` and is no parallel aggregate model.

## Revisit Conditions

This decision reopens when a stored aggregate shape cannot be mapped through the aggregate type with the document or hybrid-row contract Infrastructure owns.

That case means the aggregate shape outgrew the provider mapping. The team then decides again how that shape is stored without introducing an unreviewed parallel model.
