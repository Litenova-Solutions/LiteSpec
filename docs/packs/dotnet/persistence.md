# .NET Persistence

**Stack:** dotnet
**Concern:** infrastructure

This page states how a .NET 11 backend stores through PostgreSQL with Marten, embedded SQLite with EF Core 11, or PostgreSQL with EF Core 11. It is for developers who write repositories, read models, and migration steps. A second write path or a second serializer splits one command across two units of work, so storage goes through one session or context and one value-mapping configuration.

## Concepts

### How a Command Reaches the Store

Every command runs inside one scoped store: a Marten `IDocumentSession` or an EF Core `DbContext` the host resolves once per WebApi request or hosted operation. The handler loads and stages aggregates through Domain repositories, and the repository exposes no session, context, generic query, or save operation.

Exactly three persistence bindings are closed: `postgresql` with `marten`, which stores each aggregate root as a Marten document in PostgreSQL; `sqlite` with `efcore`, which maps each aggregate root through EF Core 11 to a row holding a JSON document column alongside indexed scalar columns and an integer `Version`; and `postgresql` with `efcore`, which maps each aggregate root through EF Core 11 to a row in the module PostgreSQL schema holding a `jsonb` shadow `Payload` column alongside indexed scalar columns and an explicit `xmin` concurrency token.

No other dialect, pairing, or parallel persistence model exists for an aggregate, and any other provider and ORM pair fails schema validation and fails loudly at sync time.

Infrastructure owns the mapping contract. `persistence-registry` emits the sealed generated registry and configuration types, executable `IStoreJsonConfiguration` (`CodedValueJsonConverter<T>` and `$kind` discriminated hierarchies), and the sealed generated `{Product}DbContext.generated.cs` wiring (`DbSet` properties and `OnModelCreating` registration). `marten-repositories` emits sealed `{Root}Repository.generated.cs` repositories inheriting `MartenDocumentRepository<T, TId>` with a per-message `LoadedAggregates` identity map, while `efcore-repositories` emits sealed generated repositories over the configured `dbContext` (`FindLocal<T>`, `LoadForWriteAsync`, `LoadForGuardAsync`, `LoadManyAsync`, `StageHybrid`, `RemoveHybrid`, and `EraseWorkspaceAsync`) under either `efcore` binding. No hand-written custom repository query partial companion exists beside a generated repository.

Generated `command-handlers` build on these repositories: when a repository declares composite tenant keys on `GetByIdAsync` or `FindByIdAsync`, generated handlers bind `(tenantId, ..., aggregateId)` parameters in declaration order, and when an aggregate act returns `bool` for idempotent no-op detection, the handler calls `_repository.Store(aggregate)` only when the act returns `true`.

Exactly one global command post-handler commits the scoped store. A failed command leaves it uncommitted, so no partial work persists. The declared consistency mode decides how work splits across commands: `consistency: atomic` covers everything the handler staged, and other modes split work across commands that each commit once, with the job resuming from its cursor or running the declared compensation.

Events leave through the LiteBus outbox in process. The staging step commits each envelope with the business work, and the outbox processor delivers module events and domain-event reactions from the selected PostgreSQL or SQLite database, retrying a failed handler with the configured backoff and dead-lettering at the bound. No broker sits in front of anything inside the bounded context, and each handler gets its own delivery, so one failing handler retries alone.

Guard reads and the commit share one transaction. A guarding aggregate reads through `GetForGuardAsync`. PostgreSQL uses `SELECT ... FOR SHARE` through the Marten session inside the transaction LiteBus opens through `IUnitOfWorkBoundary`, and a `postgresql` with `efcore` guard load runs `SELECT 1 ... FOR SHARE` on the aggregate row inside the same transaction. SQLite uses a write transaction that serializes the guarded read and commit on the single host that owns the database file.

LiteBus calls `BeginAsync` after guards, validators, and shortcuts and before the first pre-handler, commits on success, and rolls back otherwise. Claimwick submit-expense guards on the expense report staying open: its repository reads the report through `GetForGuardAsync`, so a close-report that lands first makes submit-expense read the closed report and turn away, while a close-report landing mid-submit waits until the submit commits.

### How Uniqueness and Concurrency Hold

The store arbitrates each race at commit. A Marten uniqueness rule over a stored value becomes a unique index declared with `DocumentAlias(snake_plural)` and `indexEntry.order`. A `tenantScoped: true` index includes the tenant field in its composite index. An EF Core uniqueness rule becomes a unique index over the indexed column or columns in the aggregate's generated configuration. A record that exists at most once per owner takes an identity derived from the owner instead.

Some Marten keys admit no index: Marten indexes no elements of a list inside a document, enforces no uniqueness across document types, and computed indexes skip `DateTime` and `DateTimeOffset` members. Those keys go through a small claims document whose id is the key text, written with `session.Insert`, which fails when the key document already exists. `Store` would upsert and overwrite a competing claim instead of colliding with it. The repository compares the aggregate keys at load with the keys at commit, and inserts the added key documents and deletes the removed ones in the same transaction. EF Core projects place cross-row or list-derived uniqueness keys in indexed claim rows and compare the same key sets inside the `DbContext` transaction.

In the library product, each copy barcode belongs to one book while a book holds its barcodes in a list, so each barcode goes through a `BarcodeClaim` keyed by the barcode text.

Each Marten unique index maps by name to its conflict refusal code in `PostgreSqlConstraintRefusalClassifier`, registered through `UseFaultRefusalClassifierInstance`. The pipeline fault classification turns the unique violation into the use case named conflict refusal. A version race travels the same path: each aggregate document type enables optimistic concurrency with `UseOptimisticConcurrency(true)`, or one `Policies.ForAllDocuments` policy covers every aggregate document type at once, and the registered classifier turns Marten `ConcurrencyException` into the use case conflict refusal.

An EF Core aggregate carries a concurrency token in an indexed column: a shadow integer `Version` under `sqlite` with `efcore`, and an explicit PostgreSQL `xmin` (`xid`) token under `postgresql` with `efcore`. The pipeline maps a `DbUpdateException` caused by a unique index or stale token to the same use case conflict refusal, and SQLite serializes competing writers so the losing command sees the conflict instead of overwriting the winner. Two approvers racing on one submitted expense show the result: the loser gets the approve conflict refusal and re-reads the expense before deciding again.

Under `postgresql` with `efcore`, the generated `{Product}PostgreSqlEfCoreFaultRefusalClassifier` turns a `DbUpdateConcurrencyException` and a PostgreSQL unique violation (SQLSTATE `23505`) into the use case conflict refusal. A unique violation maps by the violated `ConstraintName` through the declared constraint-to-refusal map, and every other database error propagates out of the classifier instead of becoming a refusal.

```csharp
services.UseFaultRefusalClassifierInstance(
    new PostgreSqlConstraintRefusalClassifier(new Dictionary<string, string>
    {
        ["uq_book_barcode"] = "book-barcode-taken",
        ["uq_payout_owner_number"] = "spending.payout-number-taken",
    }));
```

### How a Query Reads

A query handler projects through the configured read context, which filters, orders, pages, and shapes records. A Marten handler uses `IQuerySession`; an EF Core handler uses the project's `IReadDbContext`, backed by `DbContext`. The handler applies filter, scope, ordering, and limit before materialization. A read-store interface per aggregate, a generic read repository, or a callback wrapper adds a layer that repeats the context, so the handler uses it directly. Ordering and paging follow the bound-collection-queries rule.

A table the project keeps beside its documents reads through the same session. A spending-owners running total, a counter, or an append-only ledger written through plain SQL returns through `AdvancedSql.QueryAsync<TRow>` with a JSON-serializable row type. The SQL selects one JSON object per row, keyed in the casing the store serializer uses, with the filter, ordering, and limit in its `WHERE`, `ORDER BY`, and `LIMIT`. The handler keeps no repository for such a table, and the project adds no read interface for it.

```csharp
internal sealed record SpendingTotalRow(Guid OwnerId, string Currency, decimal Submitted, decimal Approved);

var rows = await session.AdvancedSql.QueryAsync<SpendingTotalRow>(
    """
    select jsonb_build_object(
        'ownerId', owner_id, 'currency', currency, 'submitted', submitted, 'approved', approved)
    from spending_totals
    where owner_id = ?
    order by currency
    limit 100
    """,
    cancellationToken,
    query.OwnerId.Value);
```

In the Claimwick product, each spending owner running total lives in a `spending_totals` table that a command updates in place, and the read-spending-totals query reads it through the configured context. The Marten examples below bind typed identifiers by their underlying values because the PostgreSQL driver binds a list parameter by the element type it knows. The library list-loans query maps reader identifiers with `query.ReaderIds.Select(id => id.Value).ToList()` and passes the values as its parameter. A Marten repository loads several documents in one batch keyed by their underlying `Guid` values, and reserves `GetByIdAsync` for a single load that has to succeed.

EF Core takes a different query path. A value converter translates each typed identifier and value object inside a LINQ expression, so the query compares the typed identifier directly and needs no `.Value` projection. Raw SQL still binds the underlying value. The Marten-only analyzer rules for typed-identifier containment, batch document loads, and document identity values do not reject an EF Core query that its value converter translates correctly.

Generated `query-handlers` bind directly to the one closed binding the project selected, with no parallel persistence layer and no hand-written partial companion beside a generated handler. Under either `efcore` binding, generated queries read `IReadDbContext.Set<TSource>().AsNoTracking()` in SQL LINQ: predicates on indexed columns run in the selected database (the SQLite file, or the module PostgreSQL schema under `postgresql` with `efcore`) before materialization, predicates on unmapped JSON payload properties run in memory after materialization, and then ordering and paging slice the page, with `offset` paging as `Skip` and `Take` and `OpaqueCursor` paging as `Take(limit + 1)`.

Under `postgresql` with `marten`, generated queries resolve `IQuerySession` and filter through it. For filters targeting a closed-set `State` hierarchy, Marten queries use `candidate.MatchesSql(DocumentSql.StateIs(...))` for single-state filters and `candidate.MatchesSql(DocumentSql.StateIsAnyOf(...))` for state-set filters rather than `candidate.State is SomeState.Case`, because Marten silently drops the SQL `WHERE` clause on type-pattern expressions over state records; empty `in`-list filters short-circuit to an empty result before querying PostgreSQL.

On EF Core, any query whose `access.tenant` is `own` or `cross` requires a matched tenant filter input so the generated query narrows rows to the caller tenant rather than guessing a tenant column; sync refuses generation when that input is absent. In Claimwick, an expense listing runs its status and owner predicates in SQLite before loading rows, filters unmapped JSON memo fields in memory, and slices the page with `OpaqueCursor`.

### How PostgreSQL EF Core Stores an Aggregate

Under `postgresql` with `efcore`, each module maps its aggregates into its own PostgreSQL schema. The sealed generated `{Root}Configuration.generated.cs` calls `builder.ToTable("<snake_plural>", "<snake_module>")`, so the table name is the snake_case plural of the aggregate and the schema is the snake_case module name. The same row holds a `jsonb` shadow `Payload` column that serializes the aggregate with `System.Text.Json` through the configured `StoreJson` options and the executable `IStoreJsonConfiguration` converters, beside indexed scalar columns for the fields queries and constraints read. A `tenantScoped: true` uniqueness rule maps to a tenant-composite unique index over the tenant column and the ruled columns in that schema.

Concurrency uses an explicit PostgreSQL `xmin` (`xid`) concurrency token on the row, where a `sqlite` with `efcore` row carries the shadow integer `Version` instead. Read models under this binding are typed relational rows in the module schema with their own configurations and indexes, not document tables.

The Platform hybrid helper contract is the one mapping and loading surface EF Core repositories use. `HybridAggregateMappingExtensions.MapHybridAggregate` builds the hybrid row mapping, `IgnoreUnmappedProperties` excludes aggregate members the row does not map, and `HybridAggregateDbContextExtensions.LoadForWriteAsync` loads one aggregate for a write inside the command transaction. `LoadForGuardAsync` guards one aggregate with `SELECT 1 ... FOR SHARE` on its row before the guarded write, `LoadManyAsync` loads a batch of aggregates by their keys in one round trip, and `StageHybrid` and `RemoveHybrid` stage one aggregate insert, update, or delete without a save call.

`EraseWorkspaceAsync` erases one tenant workspace and requires a mapped tenant column on the aggregate row, so an aggregate with no mapped tenant column fails loudly instead of erasing by an unmapped property.

EF Core sweep selection readers follow the same rule. A sweep port implementation is an `EfCore{Port}` reader over `IReadDbContext` that selects only on mapped columns, so a selection over an unmapped JSON payload property stops at sync instead of silently filtering in memory.

The generated `CrossModuleReadersRenderer` readers query with `AsNoTracking()`, batch identifier lookups through `FindByIdsAsync`, offer multi-field lookups named `FindBy{F1}And{F2}Async` for a composite index, honor the optional `readerPaging` setting where the read model declares paging, and register in dependency injection automatically with the module wiring, so a consumer adds no hand-written reader registration.

LiteBus 8.3.0 wires the PostgreSQL EF Core binding through the pooled Npgsql connection. The host registers `UseNpgsql` with a pooled `NpgsqlDataSource`, and the storage binding selects `EfCoreStorageProvider.PostgreSql`. The pipeline commits through `UseEntityFrameworkCoreUnitOfWork`, idempotency through `UseEntityFrameworkCoreIdempotencyStore`, recurring leases through `UseEntityFrameworkCoreRecurringLease`, outbox and saga storage through `UseEntityFrameworkCoreStorage`, and auditing through `UseEntityFrameworkCoreStore`. Holds use `UsePostgreSqlHolds` against the same PostgreSQL database, so a guard hold and the business write commit under one provider.

### How the Schema and Stored Documents Change

A release changes two different things in the store: the schema objects (tables, columns, indexes, and triggers) and the JSON inside documents or hybrid rows already on disk. Schema objects change through reviewed statements or migrations. Stored JSON stays as the earlier version wrote it, because a code change reshapes no bytes a previous version stored. Treating the two as one problem either drops data or leaves old records unreadable.

For Marten, `IDocumentStore.Storage.CreateMigrationAsync()` computes the schema difference between the configured model and the database without applying it, and `ToDatabaseScript()` returns the full creation script. `ApplyAllConfiguredChangesToDatabaseAsync(AutoCreate.CreateOrUpdate)` applies the difference, adding and altering objects to match the model. `AutoCreate.All` drops and recreates tables that differ from the model, so it stays away from any database holding data. `AssertDatabaseMatchesConfigurationAsync()` reports drift between the model and the database without changing either. Weasel, the schema tool behind Marten, offers the same jobs outside application code: `db-apply`, `db-assert`, `db-patch`, `db-dump`, and `db-list`.

A hosted Marten deployment applies its reviewed schema difference in a migration step before the hosts start. Each host opens its store with `AutoCreate.None`, so startup derives no schema. Development and disposable integration databases still create schema automatically. The step prints the SQL `CreateMigrationAsync()` plans, marks every destructive statement, and turns away those statements without an explicit allowance.

EF Core changes the schema through reviewed, versioned migrations under `Platform/Persistence/Migrations/`. Each migration states its schema change and data transformation, and the release reviews the generated SQL before applying it. The single-instance embedded SQLite startup path applies those reviewed migrations before readiness; no other host may open the same database file, and startup never derives an unreviewed schema from the current model. Development and disposable integration databases can create or migrate their schema automatically.

Each applied run goes into a ledger with the build schema fingerprint, and the ledger holds this build fingerprint before the release opens traffic. In Claimwick, a release adding an index over submitted expenses prints the planned SQL, stops on a statement dropping an old column until an owner allows it, writes the fingerprint after applying, and the readiness job checks that ledger entry.

For stored JSON, Marten upcasts events, not documents. An old document keeps the JSON its version wrote until the code reading it upgrades that JSON in memory. EF Core applies the same rule to the JSON document column of a hybrid row. The project registers an upgrade step for each stored contract version: a read runs the steps on the JSON before deserializing, and the stored form rewrites when the aggregate saves again.

That split protects an append-only record or a hash-chained audit record, whose stored form stays put: the upgrade shapes the in-memory object on read, and no step rewrites the bytes on disk. A deploy-time rewrite stays reserved for documents that change form, and then for a query or index that needs the new shape.

In Claimwick, expense version 1 stores the submitter under `submittedBy` and version 2 renames that member to `employeeId`: a registered step from version 1 to version 2 rewrites the JSON on read before deserializing, so old and new documents load as the current aggregate. An append-only approval record keeps its stored bytes and gains only the in-memory shape.

A Marten project shares one serializer configuration across the document store, outbox store, and scheduled-job store. They take their options from `ClaimwickJson.CreateOptions()`, which builds the `JsonSerializerOptions` with the converters and discriminator registrations. An EF Core project applies the same rule through its JSON converters, entity configurations, and value converters: a typed identifier with a validating constructor and a get-only value round-trips identically through the JSON document column, indexed columns, and outbox rows.

```csharp
internal static class ClaimwickJson
{
    public static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new MoneyJsonConverter());
        options.Converters.Add(new TypedIdJsonConverterFactory());
        return options;
    }
}
```

### Closed Sets, Typed Identifiers, and JSON Converters

A closed set stores its code as a record hierarchy, not an enum. The closed-set converter maps the flattened `States/` records of a closed set, and `CodedValueJsonConverter<T>` preserves the payload of each case through JSON. The `persistence-registry` sync target writes the registry entries and executable `IStoreJsonConfiguration` the store reads. A typed identifier round-trips through `TypedIdJsonConverterFactory`, whose `From(Guid)` factory and non-public constructor keep the identifier's validating constructor. An EF Core SQLite mapping marks the aggregate `Version` with `ValueGeneratedNever()`, relying on `TypedIdValueConverterConvention` and SQLite UTC `DateTimeOffset` ticks. `dotnet build` reports `LS2070` when a repository calls `LoadAsync<T>`, `Load<T>`, `Delete<T>`, or `CheckExistsAsync<T>` with a typed identifier that does not match its declared identifier type.

### Binary File and Blob Lifecycle

A file upload travels two paths: bytes to blob storage, facts to the aggregate. The endpoint streams the upload to a staging blob through `IReceiptBlobStore`, the generated port interface in `Ports/ReceiptBlobStore/IReceiptBlobStore.generated.cs`, which returns a blob key. The command carries that key, and the aggregate stores the key, not the bytes. Blob bytes stay outside the document, so the stored aggregate keeps its small JSON shape while the port owns content types, size bounds, and storage calls.

```csharp
internal interface IReceiptBlobStore
{
    Task<string> StageAsync(Stream content, string contentType, CancellationToken cancellationToken);
    Task PromoteAsync(string blobKey, CancellationToken cancellationToken);
    Task DeleteAsync(string blobKey, CancellationToken cancellationToken);
}
```

Promotion and deletion follow the aggregate lifecycle. Attaching the receipt stores the staged key on the expense; approving the expense promotes the staged blob to the final location; erasing or removing the expense deletes the blob beside the record. The aggregate names the key in each transition, and the adapter performs the storage move. A receipt deleted with its expense leaves no blob behind, and a rejected expense keeps its staged key until the rule holding it releases it.

An orphan sweep job removes staged blobs past their window. It selects staged keys older than the staging window with no live aggregate pointing at them, sends one delete per key, and keeps a cursor so a restart resumes where the last run stopped. In Claimwick, the sweep selects staged receipt keys past seven days with no expense carrying them, deletes each blob through `IReceiptBlobStore`, and stores its cursor after each batch.

## Standards

### Stage Aggregate Writes Through Repositories

**ID:** `litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories`

**Strength:** required

**Applies to:** artifact: command-handler

**Statement:** A command handler MUST reach persistence only through a Domain repository, never through `IDocumentSession` or `DbContext`.

**Rationale:** Infrastructure implements each Domain repository with the scoped store, so the handler stages work without naming a provider type. A repository that exposed the session or context, a generic query, or a save operation would hand the handler the provider surface the layer exists to hide. This provision binds `litespec/core/backend-persistence#stage-aggregate-writes-through-domain-repositories` for .NET.

**Example:** The submit-expense handler takes its Domain repository and no store session or context, so the commit stays in the one post-handler. A handler constructor adding `IDocumentSession` or `DbContext` is reported at the parameter.

**Checked by:** `dotnet build` reports `LS2004` for a command handler writing through a document session or database context, `LS2052` for a repository querying another aggregate's root or calling a Domain service, `LS2062` for a handler or repository calling `SaveChanges` or `SaveChangesAsync` on a document session, a database context, or a unit of work, and `LS2067` for a commit called anywhere other than the single Platform commit post-handler.

### Store Each Aggregate Root as Its Own Stored Model

**ID:** `litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** The selected store MUST map each aggregate root itself, with no parallel persistence model for an aggregate.

**Rationale:** A parallel persistence model duplicates the aggregate shape in Infrastructure, forcing mapping code between the two and splitting reads between two models of one thing. Marten stores the root as a document; EF Core maps the root to a hybrid row with a JSON document column and indexed columns for queries and constraints. Infrastructure owns the mapping contract: serializers or JSON converters handle non-public members, constructors, discriminators, `Money`, and typed identifiers, while Domain carries no persistence attribute. Query handlers read the aggregate shape through `IQuerySession` or `IReadDbContext`. A query-shaped read model serves queries and is no parallel aggregate model. This provision binds [Backend Persistence](../../core/backend-persistence.md) for .NET.

**Example:** The product `Infrastructure/` store setup registers the expense aggregate with its stable alias and typed-identifier mapping, and a serializer carrying the converters and discriminator registrations:

```csharp
options.Schema.For<Expense>().Identity(x => x.Id);
options.Serializer(new ClaimwickSerializer());
```

```csharp
internal sealed class ClaimwickSerializer : MartenSerializer
{
    public override JsonSerializerOptions JsonSerializerOptions { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new MoneyJsonConverter());
        options.Converters.Add(new TypedIdJsonConverterFactory());
        options.TypeInfoResolver = JsonTypeInfoResolver.Combine(
            ExpensePolymorphism.Resolver,
            new DefaultJsonTypeInfoResolver());
        return options;
    }
}
```

The resolver registers one discriminator per closed-set case, the converters read and write `Money` and typed identifiers, and a modifier on the same resolver exposes the non-public members and constructors the aggregate shape needs. Domain carries no serialization attribute.

An EF Core project maps `Expense` itself to the expense row under `Infrastructure/Persistence/Expenses/`, in the sealed generated configuration file named `{Root}Configuration.generated.cs`. Its configuration stores the aggregate JSON in one column and maps submitted time, status, owner, and version to indexed columns, marking the version a concurrency token or row version so a stale write fails at commit. The configuration also registers the typed-identifier and money value converters, so no `ExpenseDocument` type sits between the repository and the aggregate. Under `postgresql` with `efcore` the same generated configuration sets the module schema with `ToTable("<snake_plural>", "<snake_module>")` and marks `xmin` as the concurrency token.

**Reviewed for:** Is any aggregate stored through a parallel persistence model instead of being mapped itself? Look at the Marten document registrations or EF Core entity configurations beside the aggregates.

### Keep Pipeline-Owned Collaborators Out of Handlers

**ID:** `litespec/packs/dotnet/persistence#keep-pipeline-owned-collaborators-out-of-handlers`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler

**Statement:** A command or query handler MUST NOT take a pipeline-owned collaborator, such as `IUnitOfWork`, `IIdempotencyStore`, or `ITransactionalOutbox`, through its constructor.

**Rationale:** The pipeline owns the unit of work, the idempotency store, the outbox, and the uniqueness claim service. A handler that takes one of them commits or reserves work outside the post-handler that owns the commit. The analyzer list of pipeline-owned types is closed in the analyzer package and names the LiteBus types; no project key adds a type to that list. This provision binds `litespec/core/backend-persistence#keep-uniqueness-out-of-handlers` for .NET.

**Example:** The submit-expense handler takes its Domain repository and no unit of work, so the commit stays in the one post-handler. A handler constructor that adds `IUnitOfWork` is reported at the parameter.

**Checked by:** `dotnet build` reports `LS2016` for a command or query handler whose constructor takes a pipeline-owned type.

### Compare Typed Identifiers by Their Underlying Values in Queries

**ID:** `litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries`

**Strength:** required

**Applies to:** artifact: query-handler

**Statement:** A Marten query MUST compare typed identifiers by their underlying values instead of passing a list of typed identifiers as a query parameter.

**Rationale:** The PostgreSQL driver binds a list parameter by the element type it knows. A list of typed identifiers reaches the driver as a list of an unknown structured type, and the comparison then fails or matches nothing at the database. Comparing the underlying values keeps the parameter a list of values the driver binds. Each identifier still travels as its typed form in code and crosses into its underlying value at the query. An EF Core query instead relies on its registered value converter and keeps the typed identifier in the LINQ expression.

**Example:** In the library product, the Marten list-loans query takes a list of reader identifiers and compares `reader_id` against the underlying values:

```csharp
var ids = query.ReaderIds.Select(id => id.Value).ToList();
```

The query passes `ids` as its parameter, so the database compares values it binds. The EF Core list-loans query compares `ReaderId` directly, and its converter translates the value.

**Checked by:** `dotnet build` reports `LS2032` for a Marten query passing a list of typed identifiers as a database parameter. It reports `LS2037` for a Marten query reading the document's own identity value inside a queryable expression. Neither rule reports an EF Core query translated through its value converter.

### Load Documents Keyed by Typed Identifiers One at a Time

**ID:** `litespec/packs/dotnet/persistence#load-documents-keyed-by-typed-identifiers-one-at-a-time`

**Strength:** required

**Applies to:** artifact: repository

**Statement:** A Marten repository MUST load several documents keyed by typed identifiers in one batch load by their underlying `Guid` values, reserving the throwing single-document load for one document.

**Rationale:** A Marten batch load keys its lookup by the underlying values the store understands. A batch of typed identifiers reaches the store in a form its key comparison misses, so the call returns nothing or the wrong documents. Loading the batch by the underlying `Guid` values keeps one round trip for every document and returns the found subset when an identifier has no stored document. The throwing `GetByIdAsync` stays reserved for a single load that has to succeed, where its not-found refusal is the intended answer. An EF Core repository can query a set of typed identifiers in one statement because its value converter translates each key.

**Example:** In the Claimwick product, a repository method that needs several expenses loads them in one batch by their underlying values:

```csharp
public async Task<IReadOnlyList<Expense>> GetByIdsAsync(
    IReadOnlyList<ExpenseId> ids,
    CancellationToken cancellationToken)
{
    var values = ids.Select(id => id.Value).ToArray();
    return await session.LoadManyAsync<Expense>(values, cancellationToken);
}
```

One batch load returns every stored document for the identifiers and leaves an absent identifier out of the result instead of failing the batch.

**Checked by:** `dotnet build` reports `LS2033` for a Marten batch document load keyed by typed identifiers instead of by their underlying values. It does not report an EF Core set query translated through its value converter.

## Conventions

None.