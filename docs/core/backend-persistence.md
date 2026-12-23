# Persistence

**Stack:** any

**Concern:** infrastructure

Commands change aggregates and queries read them, and neither touches the database directly. This page states that boundary, the transaction shape, and the obligations on stored data. It is for developers who write handlers, repositories, and store configuration. A second commit inside one command splits one unit of work across two transactions, and a failure between them leaves a partial write behind.

## Concepts

### The Storage Boundary

A command handler reaches persistence through Domain repositories alone. It loads aggregates through them, calls Domain behavior, and stages the changed aggregates back through them.

Exactly one command post-handler commits the command session or database context. A query handler projects its result through the read session or read-only database context instead of loading an aggregate, applying filtering, scope, ordering, and limit before materialization.

In the Claimwick product, `use-case/spending.submit-expense` stages the new expense through its repository, and one post-handler commits once after the handler returns. A failed submission leaves the session uncommitted, so no partial expense is stored.

One store stays the default, configured in the product-level `Infrastructure/` folder. Each module keeps its mappings and repositories in its own `Infrastructure/` folders, beside the aggregates they store. One explicit boundary keeps storage decisions reviewable in Infrastructure instead of scattered through handlers.

### Consistency Modes

Each use-case record declares one consistency mode, and persistence commits exactly that way. Under `atomic`, everything the handler staged commits in one unit of work. With `guards`, the guarded read holds each guard to commit by a lock, a version check, or serializable isolation, and the stack page fixes which. Under `per-record`, a job runs one command per record. Each command commits alone, and the cursor resumes the rest after a failure. Each mode still commits once per command pipeline. The mode decides how work splits across commands, not how a command commits.

### Stored Data Obligations

Stored JSON member names, mandatory values, and discriminator values are database schema: old documents and hybrid-row JSON stay on disk after the code changes. A rename, removal, type change, member move, or discriminator change ships with a reviewed transformation or an expand-and-contract rollout. An additive member defines its behavior for records written earlier, and counts as additive only when each earlier record stays valid.

Each stored aggregate carries a version the store compares at commit, so a stale write fails instead of silently overwriting newer work. Each uniqueness rule lives in the store: a unique index over the stored value, or an identity derived from its owner for a record existing at most once per owner. A check in code sees only its own transaction, while the store sees each concurrent write and arbitrates the race. When the rule ignores case or spacing, the stored value is normalized before writing and the index covers the normalized field.

A value shared by a list inside one aggregate, or unique across two record kinds, fits no single-record constraint. For those rules, the aggregate declares its current keys, and persistence compares the keys at load with the keys at commit, inserting the added keys and deleting the removed ones in the same transaction. Each unique constraint pairs by name with the conflict refusal of the use cases that break it, so the pipeline turns a lost race into the named refusal.

Document numbers for legal documents allocate from a per-owner sequence taken in the command transaction, so two concurrent issues share no number. A rule that an action happens at most once for a record lives as state on that record's aggregate, where the aggregate sees the earlier action in its own state and refuses the repeat.

Each aggregate document embeds only collections with an accepted business bound. Data with no accepted bound belongs in another aggregate, an owned document record, or a separate query-shaped document, depending on the consistency boundary it needs. Repeated cross-aggregate composition, deep traversal, or a distorting index shape belongs in a module-owned read document carrying that shape directly, with its owning use case defining consistency and rebuild behavior.

Serialization and persistence metadata live on no Domain type: Infrastructure owns member names, constructors, converters, and polymorphic registration, with each stored concrete type registered once. One shared mapping configuration serves the aggregate store, outbox, and any scheduled-job store, so a typed identifier or money value round-trips the same everywhere. Tests for repository behavior, projections, mappings, correctness indexes, commit behavior, and schema application run against the pinned database, which alone runs the real query planner, constraints, and type behavior.

Indexes start from an accepted query or a measured operating need, with plans inspected on representative data: each index costs write throughput on each change to its table. Schema names use `snake_case` for schemas, tables, columns, indexes, constraints, document aliases, and SQL identifiers, with the store configuration setting the casing once. Schema changes in hosted environments apply through a reviewed versioned step before traffic shifts, with no unreviewed change applied from a starting replica; development and disposable integration databases still apply schema automatically.

### How Conflicting Writes Settle

A command that conflicts with another accepted write states `conflicts` with the subject naming the operations and the invalid result, the winner naming `first-write`, `last-write`, or `merge`, and the refusal naming the id the loser gets. Claimwick's approve-expense command names a second approval of the same expense, keeps the first write, and refuses the late one with its declared refusal id. Every stored aggregate already carries a version the store compares at commit, while caller-supplied versions appear only beside a `conflicts` entry.

```yaml
# use-case/spending.approve-expense
conflicts:
  subject: two approvals of the same expense
  winner: first-write
  refusal: expense-already-approved
```

The caller reads the current state with its strong persistence-derived `ETag` and sends it back in `If-Match` on the write. The server compares what the caller saw with what the store holds, inside the same transaction as the change. A missing `If-Match` answers 428 `precondition_required`, and a stale version answers 409 `version_conflict` with its stable Problem Details code.

A conflicting write that replaces the accepted change destroys committed work while the loser learns nothing. The conflict answer carries the facts the caller reconciles with, and no version value leaks into another contract field past the `ETag`.

### How Retried Operations Return One Result

Idempotency runs as a pipeline stage after authorization and validation, before the handler. A replayed key returns the stored response without running the handler again, while a denied or invalid attempt consumes no client key. The client sends `Idempotency-Key` up to 255 characters of visible ASCII, and each operation declares the header where its contracts expose it so generated API contracts show it to every client author.

Each key scopes to tenant, authenticated actor, and operation, so one caller's key replays nobody else's operation. A project without tenancy uses one fixed tenant value. The fingerprint derives from canonical mapped command input, route identity, and the actor identifier, with credentials and the client key outside it. A cryptographic hash stands in where support needs no original sensitive content, and the store keeps original content only where support reads it.

The fingerprint, state, response status, response body, and expiry commit with the business change in one provider transaction, leaving neither a completed record without its change nor a change without its replay record. The unique constraint on tenant, actor, operation, and client key admits one winner among concurrent same-key requests. A losing request with a matching fingerprint reloads the winning record and replays it, while a reuse of one key with a different fingerprint meets the documented rejection. A failed pre-commit request leaves neither the business change nor a completed replay record, so a later retry performs the operation for the first time.

A completed retry returns the original response status and body, so the caller sees one execution however often the network retries. Each use case states whether a concurrent request waits, learns the work is in progress, or receives a stable conflict. A provider call with no undo runs after the business transaction commits, and each outside effect travels through the core outbox capability or a documented provider idempotency contract. Idempotency persistence and transaction handling live in Infrastructure with the provider mechanics, and replay response mapping lives at the API boundary with the transport shapes.

### How Keys Expire and What Replays Hold

Each key lives past the caller retry window plus the business risk of a late duplicate, recorded as a setting record. A key that expires inside the promised window turns a legitimate retry into duplicate business work. A bounded maintenance process removes expired records within fixed limits on rate and batch, keeping the store small without starving the application.

A completed retry reproduces the stored statuses and headers instead of the live ones, from the declared list on the use case. The store holds only safe response fields that reproduce the accepted result. Authentication failures, transient server failures, `Set-Cookie`, caching headers, hop-by-hop headers, tokens, and secrets stay out of replays, since each describes the exchange that produced it rather than the accepted result. The replayed response computes its own freshness values.

Outside effects that travel past a process failure use [Durable Delivery](outbox.md).

### Read the Cheapest Current Copy

A read that needs another module's data takes the cheapest path that stays current enough, stopping at the first step that fits:

1. Same module, flat indexed write table, no heavy historical rollup: a direct query over the read context.
2. Independent widgets from different modules on one screen: screen composition calling each owner query.
3. One or two live scalar checks from an upstream module where zero lag is legally required: a live Contracts query through the query mediator.
4. Cross-module joins or matching, pagination over nested aggregate children, or fast rollups over years of history: an event-driven read model in `ReadModels/`, kept current by projections with immediate dispatch for interactive screens, placed in the owning module's `ReadModels/` folder or in a dedicated read-only module when no single domain module owns the view.

Each step up pays more: a direct query reads current state with no copy to keep current, while a read model lags by up to its declared freshness. A read model where a direct query fits copies state the product must then maintain; a direct cross-module query where a read model fits turns one screen into many round trips. The Claimwick reimbursed-expenses list reads its reporting read model filled from the spending expense-reimbursed event, while a reimbursement command checks the current expense through the spending public read-expense query because the money decision needs zero lag.

### Coordinate Shared State with Three Reference Patterns

Three patterns cover the coordination cases that recur across products:

1. Context-heavy synchronous command: the parser turns raw input into Domain values, the hold definition guards the shared state, sibling aggregate repositories load the records the decision needs, and a pure Domain policy decides. The Claimwick close-period command parses its raw period text, takes an exclusive hold over the spending period, and a Domain policy decides the close from the loaded expenses.
2. Set-wide invariant command: a register or coordinator aggregate holding versioned state when one owner can serialize the set, or a shared or exclusive hold when the set spans owners. The Claimwick close-period command over one spending period takes an exclusive hold over that period, while a recurring multi-module pay run serializes through a coordinator aggregate holding the run state and version.
3. Composite analytical screen: a materialized read model keeps the joined rows, the query parser turns raw cursors and filters into values, an optional mapping shapes the result, and the screen composes each owner query for the live parts. The Claimwick reimbursed-expenses screen pages its reporting read model and composes the spending public query for the live totals.

### Where the Stack Binding Lives

The provisions below state the boundary, the transaction shape, and the obligations on stored data: writes travel through Domain repositories, queries project through the read context, and exactly one post-handler commits each command. The [.NET persistence binding](../packs/dotnet/persistence.md) names the members and configuration surface for the three closed .NET persistence bindings: PostgreSQL with Marten, embedded SQLite with EF Core 11, and PostgreSQL with EF Core 11 (`--persistence efcore-postgresql`). Each aggregate runs under exactly one provider, and any other provider and ORM pair fails schema validation and fails loudly at sync time.

The manifest pins the providers' packages, and `.litespec/project.yaml` records which choices a consumer took.

## Standards

### Stage Aggregate Writes Through Domain Repositories

**ID:** `litespec/core/backend-persistence#stage-aggregate-writes-through-domain-repositories`

**Strength:** required

**Applies to:** artifact: command-handler

**Statement:** A command handler MUST reach persistence only through a Domain repository, never through the store session or database context directly.

**Rationale:** The repository is the one reviewable path from a handler to the store, shaped around one aggregate type. Without it, handlers reach the session or context directly, bypass aggregate loading, and scatter store calls through Application. Infrastructure implements each repository with the command session or context. The repository exposes no session, context, generic query, or save operation.

**Example:** The submit-expense handler stages the new expense through the expense repository, without touching the session or issuing a store call of its own.

**Checked by:** `litespec check` reports `repository-unimplemented` for an aggregate a use case changes that has no Infrastructure repository implementing its domain repository, and `code-placement-drift` for a repository implementation outside its aggregate's `Persistence/` folder.

### Query Through the Read Session

**ID:** `litespec/core/backend-persistence#query-through-the-read-session`

**Strength:** required

**Applies to:** artifact: query-handler

**Statement:** A query handler MUST project through the read session or read-only database context, applying filter, scope, ordering, and limit before materialization.

**Rationale:** The read context already projects, filters, and pages. A read-store interface per aggregate, a generic read repository, or a callback wrapper adds a layer that only repeats it. Applying filter, scope, ordering, and limit before materialization keeps that work in the database. Materializing first loads rows the caller sees nowhere. Ordering and paging follow `litespec/core/backend-api#bound-collection-queries`.

**Reviewed for:** Is any query handler projecting outside the read context, or applying filter, scope, ordering, or limit after materialization? Look at each query handler body.

### Commit Each Command Pipeline Once

**ID:** `litespec/core/backend-persistence#commit-each-command-pipeline-once`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Exactly one global command post-handler MUST commit the session or database context for a command pipeline.

**Rationale:** One commit point makes the transaction boundary visible. Everything the handler staged succeeds or fails together, and a failed command leaves the store uncommitted. When handlers or repositories commit, a later failure in the same pipeline leaves a partial write behind. Handlers, repositories, validators, reactions, jobs, and endpoints commit nothing. Each command runs as a top-level pipeline with its own commit, because no handler sends a command. A command uses no caller's commit. A declared consistency mode other than `atomic` splits work across commands. Each command still commits once.

**Example:** In the Claimwick product, `use-case/spending.submit-expense` stages the expense through its Domain repository, and one post-handler commits once after the handler returns:

```text
handler stages the expense through its repository
post-handler collects the pending events
post-handler commits the session once
```

A failed submission leaves the session uncommitted, so no partial expense is stored.

**Checked by:** `dotnet build` reports `LS2062` for a handler or repository calling `SaveChanges` or `SaveChangesAsync` on a document session, a database context, or a unit of work, and `LS2067` for a commit called anywhere other than the single Platform commit post-handler.

### Evolve Stored Document Contracts Explicitly

**ID:** `litespec/core/backend-persistence#evolve-stored-document-contracts-explicitly`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** A rename, removal, type change, member move, or discriminator change MUST have a reviewed data transformation or an expand-and-contract rollout.

**Rationale:** Stored JSON member names, mandatory values, and discriminator values are database schema. Old documents and hybrid-row JSON stay on disk after the code changes. Without a reviewed transformation or an expand-and-contract rollout, a rename or type change makes old records unreadable. An additive member defines its behavior for records written earlier.

An additive change is the only kind that needs no transformation. It counts as additive only when each earlier record stays valid. A new member with a defined absent-value behavior qualifies. A new mandatory member, a narrowed type, or a new discriminator value that an earlier reader rejects counts as breaking instead.

**Reviewed for:** Is any rename, removal, type change, member move, or discriminator change shipping without a reviewed transformation or an expand-and-contract rollout? Look at each stored-contract change.

### Control Production Schema Changes

**ID:** `litespec/core/backend-persistence#control-production-schema-changes`

**Strength:** required

**Applies to:** artifact: migration

**Statement:** A hosted environment MUST apply schema changes through a reviewed versioned step before traffic shifts, not through an unreviewed schema diff from a starting replica.

**Rationale:** A schema diff that runs from each starting replica races the other replicas, and the winner is nondeterministic. A reviewed step produces the migration artifact instead. A deployment step applies that artifact before traffic shifts. Development and disposable integration databases still apply schema automatically. A single-instance embedded SQLite host applies the same reviewed migrations before it reports readiness, because one host owns the file and no second replica can race it.

**Reviewed for:** Is any hosted schema change applied outside a reviewed versioned step before traffic shifts, or through an unreviewed diff from a starting replica? Look at the deployment steps beside the startup paths.

### Page and Filter Collection Queries in the Store

**ID:** `litespec/core/backend-persistence#page-and-filter-collection-queries-in-the-store`

**Strength:** required

**Applies to:** artifact: query-handler

**Statement:** Each collection query MUST page and filter in the store, never load a whole list to shape it in memory.

**Rationale:** A query that loads a whole list to filter, sort, or page it in memory pays the full read on each call. It breaks when the data grows. Repository list methods take the scope and the page and filter in the database instead, through the shared page request and page shapes.

**Example:** The list-expenses query passes its employee scope and page to the repository. A handler that filters a full list in memory is reported.

**Checked by:** `litespec check` reports `query-filter-invalid` (level S) for a query handler filtering a repository list in memory.

### Assign Document Numbers from a Sequence

**ID:** `litespec/core/backend-persistence#assign-document-numbers-from-a-sequence`

**Strength:** required

**Applies to:** artifact: command-handler, repository; when: document-number

**Statement:** Each legal document number MUST allocate from a per-owner sequence taken in the command transaction.

**Rationale:** A number computed from a count plus one gives two concurrent issues the same legal number. A per-owner counter row taken in the command transaction allocates each number once, no matter what races it.

**Example:** The reimburse-expense command takes its number from the spending payout sequence, not from a list count.

**Reviewed for:** Is any legal document number allocated outside a per-owner sequence taken in the command transaction? Look at each number allocation.

### Enforce Uniqueness in the Store

**ID:** `litespec/core/backend-persistence#enforce-uniqueness-in-the-store`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** Each uniqueness rule MUST be enforced by the store, through a unique index over the stored value or, for a record that exists at most once per owner, through an identity derived from its owner.

**Rationale:** The store is the one place that sees each concurrent write. A check in code sees only its own transaction. Two commands that both check and then both write store the same value twice. A unique index or an owner-derived identity makes the second write fail in the store instead. When the rule ignores case or spacing, the stored value is normalized before writing and the index covers the normalized field. Differently cased writes still collide.

**Example:** In the Claimwick product, each payout carries a legal document number that is unique per spending owner. The store holds a unique index over the owner and number pair, so two concurrent reimbursements collide on the index and the loser ends with the use case conflict refusal instead of sharing one number. In the library product, each book barcode is unique across books: two clerks registering the same barcode at once collide on the barcode unique index, and the second commit refuses with `book-barcode-taken`.

**Checked by:** `litespec check` reports `uniqueness-index-missing` (level S) for a uniqueness rule with no matching unique index in the Marten or EF Core configuration, and `conflict-map-drift` (level S) for a declared unique index with no entry in the platform unique-constraint-to-refusal map. Whether any uniqueness rule indexes a denormalized field is reviewed: look at the store configuration for each rule.

### Keep Uniqueness Out of Handlers

**ID:** `litespec/core/backend-persistence#keep-uniqueness-out-of-handlers`

**Strength:** required

**Applies to:** artifact: command-handler

**Statement:** A handler MUST NOT reserve, claim, check or release a uniqueness key.

**Rationale:** A reservation made in a handler runs outside the commit that needs it. It leaks when the command fails later. It also teaches each later handler to coordinate with the store directly. The store enforces the rule at commit through `litespec/core/backend-persistence#enforce-uniqueness-in-the-store`. The pipeline turns a lost race into the use case conflict refusal under `litespec/core/backend-application#refuse-a-lost-race-as-a-conflict`, so the handler carries no reservation, check, or cleanup.

**Example:** The register-reader handler creates the reader aggregate and stages it through its Domain repository. It reserves no card number and checks no registry first. When two registrations race for one card number, the second commit violates the unique index and refuses with the use case conflict, with no reservation or cleanup code in the handler. The submit-expense handler likewise stages the expense and leaves the payout number to the store sequence.

**Reviewed for:** Is any handler reserving, claiming, checking, or releasing a uniqueness key? Look at each handler body.

### Version Every Aggregate

**ID:** `litespec/core/backend-persistence#version-every-aggregate`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** Each stored aggregate MUST carry a version that the store compares at commit, so a lost update fails the commit.

**Rationale:** Without a compared version, two commands load the same aggregate and both commit. The second silently overwrites the first. The store compares the version each command loaded with the version it commits against. A stale write fails the commit instead of erasing newer work. A failed comparison ends with the use case conflict refusal, following `litespec/core/backend-application#refuse-a-lost-race-as-a-conflict`.

**Example:** Two approvers open the same submitted expense. The first approval commits and moves the version forward, and the second approval fails its version comparison and refuses with the approve conflict instead of overwriting the first decision. In the library product, two clerks extending one loan race the same way, and the loser re-reads the loan before deciding again.

**Checked by:** `dotnet build` reports `LS2066` for a stored aggregate configuration that omits optimistic concurrency: no Marten `UseOptimisticConcurrency(true)` and no EF Core concurrency token or row version. Whether any stale write escapes the use case conflict refusal is reviewed: look at each stored aggregate beside its commit.

### Version Every Stored Aggregate

**ID:** `litespec/core/backend-persistence#version-every-stored-aggregate`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** Each stored aggregate configuration MUST enable optimistic concurrency in the store, through Marten `UseOptimisticConcurrency(true)` or an EF Core concurrency token or row version on its version property.

**Rationale:** The aggregate version compares at commit only when the store configuration turns that comparison on. A configuration that registers the aggregate without optimistic concurrency stores documents with no version check, so two commands load the same aggregate and both commit. Enabling the check in the configuration turns a lost update into a failed commit and then into the use case conflict refusal.

**Example:** Claimwick registers `Expense` with `UseOptimisticConcurrency(true)` in its Marten store configuration, so the second of two racing approvals fails its commit instead of overwriting the first. An EF Core configuration passes the same way by marking the version property with `IsConcurrencyToken` or `IsRowVersion`; a configuration that calls neither reports `LS2066`.

**Checked by:** `dotnet build` reports `LS2066` for a stored aggregate configuration that enables no optimistic concurrency.

### Document Write Conflict Behavior

**ID:** `litespec/core/backend-persistence#document-write-conflict-behavior`

**Strength:** required

**Applies to:** artifact: record:use-case; layer: behavior

**Statement:** A command that can conflict with another accepted write MUST state `conflicts` naming what conflicts in `subject`, which write wins in `winner`, and the refusal id the loser gets in `refusal`.

**Rationale:** The subject names the operations and the invalid result they leave, the winner names first-write, last-write, or merge, and the refusal gives the loser a stable code. Without the entry, each conflict invents its own answer and callers handle all of them.

**Example:** Claimwick's approve-expense command states `conflicts` with `subject` naming a second approval of the same expense, `winner: first-write`, and `refusal` naming the refusal id the late approval gets.

**Checked by:** `litespec check` reports `record-invalid` for a `conflicts` entry that names no `subject`, no `winner`, or no `refusal`, or a `winner` outside `first-write`, `last-write`, and `merge`.

### Compare Caller and Stored Versions in One Transaction

**ID:** `litespec/core/backend-persistence#compare-caller-and-stored-versions-in-one-transaction`

**Strength:** required

**Applies to:** artifact: command-handler; when: concurrency

**Statement:** An implementation MUST compare the caller-supplied version with the stored version in the same transaction as the change.

**Rationale:** The caller version marks the state the caller saw, and the stored version marks what the database holds. Comparing the two inside the same transaction as the change catches a competing accepted write that lands between the read and the write.

**Reviewed for:** Does every caller-version comparison run inside the transaction carrying its change? Check the conflicting-write paths.

### Reject Silent Overwrites

**ID:** `litespec/core/backend-persistence#reject-silent-overwrites`

**Strength:** required

**Applies to:** artifact: command-handler; when: concurrency

**Statement:** An implementation MUST NOT silently overwrite a conflicting accepted change.

**Rationale:** A conflicting write that replaces the accepted change destroys work another caller committed, and the losing caller loses its change without learning it. Refusing hands the caller the facts it reconciles with.

**Reviewed for:** Does any conflicting write silently replace the accepted change? Check the conflict outcomes.

### Store Idempotency State Atomically

**ID:** `litespec/core/backend-persistence#store-idempotency-state-atomically`

**Strength:** required

**Applies to:** artifact: command-handler; when: concurrency

**Statement:** An idempotent operation MUST store its fingerprint, state, response status, response body, and expiry with its business change in one provider transaction.

**Rationale:** The fingerprint, state, response, and expiry describe the accepted change, so they commit with it in one provider transaction. One transaction leaves neither a completed record without its change nor a change without its replay record.

**Reviewed for:** Does every idempotent operation store its fingerprint, state, response, and expiry with its business change in one transaction? Check the keyed write paths.

### Reject Conflicting Key Reuse

**ID:** `litespec/core/backend-persistence#reject-conflicting-key-reuse`

**Strength:** required

**Applies to:** artifact: command-handler; when: concurrency

**Statement:** An idempotent operation MUST reject reuse of one key with a different request fingerprint.

**Rationale:** One key names one intent. A different fingerprint under the same key names a different intent, and replaying the first result answers a request nobody made.

**Reviewed for:** Does every reuse of one key with a different fingerprint meet the documented rejection? Check the key-reuse paths.

### Replay Completed Results

**ID:** `litespec/core/backend-persistence#replay-completed-results`

**Strength:** required

**Applies to:** artifact: command-handler; when: concurrency

**Statement:** A completed idempotent retry MUST return the original response status and body.

**Rationale:** The first attempt did the work, and the retry repeats the answer instead of the work. The caller sees one execution however often the network retries.

**Example:** Claimwick's submit-expense retry returns the accepted result with its original status after the first attempt commits.

**Reviewed for:** Does every completed idempotent retry return the original response status and body? Check the replay paths.

### Delay Irreversible Provider Calls

**ID:** `litespec/core/backend-persistence#delay-irreversible-provider-calls`

**Strength:** required

**Applies to:** artifact: command-handler; when: concurrency

**Statement:** An idempotent operation MUST NOT perform an irreversible provider call before its business transaction commits.

**Rationale:** Some provider calls have no undo. A call placed before commit fires even when the transaction then rolls back, so the business change vanishes while its outside effect stands. The commit comes first, and a rolled-back change leaves no outside trace.

**Reviewed for:** Does any irreversible provider call run before its business transaction commits? Check the idempotent operation paths.

### Use One Persistence Folder

**ID:** `litespec/core/backend-persistence#use-one-persistence-folder`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Store setup MUST live in the product `Infrastructure/` folder, each module's store setup in its own `Infrastructure/Persistence/` folder, each aggregate's repository implementation, stored documents or hybrid-row configuration, and mapping in `Infrastructure/Persistence/{Aggregates}/`, and each read model table mapping in `Infrastructure/Persistence/ReadModelMappings/{Plural}/`.

**Rationale:** The product `Infrastructure/` folder holds store setup, session or context plumbing, commit handling, and value mapping shared by each module. Each persistence type then has one discoverable home. Each module keeps its store setup in its own `Infrastructure/Persistence/` folder, and each aggregate's repository implementation, stored documents or hybrid-row configuration, and mapping in `Infrastructure/Persistence/{Aggregates}/`, so each layer nests by aggregate. Scattered configuration hides the provider setup across the product.

**Example:**

```text
{Product}/
  Infrastructure/                   store setup: registration, configuration, commit handler, event buffer
    StoreServiceRegistration
    StoreConfiguration
    Commands/
      CommitCommandPostHandler
    Events/
      DomainEventBuffer
  Posts/                            one aggregate: every layer holds the plural aggregate folder
    Infrastructure/
      Persistence/
        Posts/
          PostRepository
          PostStoreConfiguration
  Customers/                        two aggregates: one folder per aggregate
    Infrastructure/
      Persistence/
        CustomerAccounts/
          CustomerAccountRepository
          CustomerAccountStoreConfiguration
        Consents/
          ConsentRepository
          ConsentStoreConfiguration
```

The module folders follow `litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case`: each module keeps its repositories in its `Infrastructure/Persistence/{Aggregates}/` folders.

Aggregate-specific configuration sits beside its aggregate's repository. Session and commit plumbing sit under the product store root.

**Checked by:** `litespec check` reports `code-placement-drift` for a repository implementation outside its aggregate's `Persistence/` folder, for a use-case model or adapter file in `Persistence/`, and for any other file directly in `Persistence/` outside module-wide store setup.

### Use One Session per Command

**ID:** `litespec/core/backend-persistence#use-one-session-per-command`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A command MUST resolve one session or database context for the repositories and the commit handler in one command.

**Rationale:** One store scope per command means the repositories and the commit handler stage and commit the same unit of work. Two scopes in one command commit separately. A failure between them leaves a partial write behind.

**Reviewed for:** Is any command resolving more than one session or database context across its repositories and commit handler? Look at the store wiring in each command.

### Add Read Documents for Query-Shaped Data

**ID:** `litespec/core/backend-persistence#add-read-documents-for-query-shaped-data`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Repeated cross-aggregate composition, deep traversal, or a distorting index shape MUST use a module-owned read document carrying that shape directly.

**Rationale:** Aggregate documents serve simple reads. Repeated cross-aggregate composition or deep traversal through them loads whole aggregates to show a few fields. A module-owned read document carries that shape directly. Its owning use case defines its consistency and rebuild behavior.

**Reviewed for:** Is any read document missing recorded consistency and rebuild behavior beside its owning use case? Look at each read document.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/backend-persistence#evolve-stored-document-contracts-explicitly`, `litespec/core/backend-persistence#version-every-aggregate`, and `litespec/core/backend-persistence#enforce-uniqueness-in-the-store`.

An `Order` document holds a `PaymentMethod` collection with `CardPayment` and `BankTransfer` values. Infrastructure registers the stable `card` and `bank_transfer` discriminators through the stored JSON contract. The Domain hierarchy carries no serialization metadata.

A `Post` document stores one `state` object, and the published case uses the stable `published` discriminator and owns `publishedAt`. No `isPublished` flag or aggregate-level `publishedAt` value sits beside it.

Renaming `shippingAddress.postalCode` to `shippingAddress.postcode` ships with a mixed-version reader and a reviewed data transformation, and the old reader is removed only after the rollout. A rename in code without that rollout is no compatible document evolution.

An accepted business rule caps `Order.Lines` at 200 entries inside the aggregate document. An unbounded status history goes in a separate read document or projection instead of growing the `Order` document indefinitely.
