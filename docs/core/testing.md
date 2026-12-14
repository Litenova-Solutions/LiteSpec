# Backend Testing

**Stack:** any

**Concern:** tests

Backend tests prove each boundary at its own tier of the Boundary-First Proof Pyramid: Domain rules with explicit inputs alone, use-case and reaction behavior through the real mediator and database, plumbing and persistence against the selected provider, HTTP contract through the real host, and live verification against the running product. This page states what each tier proves, what harness it runs with, and which project size keeps which tiers. It is for developers placing tests, and for reviewers judging whether a boundary carries proof, so a failure points at the tier that broke and fast tiers stay fast by running no heavier harness than their boundary needs.

## Concepts

### Test Boundaries

A test belongs to the tier whose boundary it proves, and proof belongs at the narrowest tier that can show the behavior. Each tier pairs one boundary with one harness, and a higher tier repeats a lower proof only where the boundary itself is the claim. The [cross-stack proof rules](../quality/testing.md) state how tests prove scenarios at every tier:

| Tier | Proves | Runs With |
|:---|:---|:---|
| Domain | Factories, lifecycles, invariants, value behavior, and domain rule and refusal outcomes | Explicit inputs alone, with no database, host, container, clock, or mock |
| Module and Slice Integration | Use-case commands and queries, plus one-hop reaction and job effects | The real mediator and the real database provider, with background processors off and one synchronous outbox drain |
| Outbox and Persistence Plumbing | Provider persistence, EF Core and Marten serialization, migration and schema parity, the audit chain, and duplicate-delivery idempotency | The selected PostgreSQL or SQLite provider with its migrations applied |
| Thin HTTP Contract | Authentication, Problem Details, resource authorization, validation, and rate limiting | The real WebApi host with the real configuration |
| Live Verification and Browser Proof | Scenario probes, adversarial replays, route health, and browser journeys against the running product | `litespec verify`, `litespec verify --adversarial`, `litespec ui audit`, and Playwright |

A small project keeps the Domain and Module and Slice Integration tiers, and adds the plumbing and HTTP contract tiers for the boundaries it ships. A large project keeps every tier, and each use case carries at least one scenario with a passing proof at the narrowest fitting tier. At either size, each recorded scenario needs a passing proof at its tier.

Business-readable acceptance classes in the LightBDD style stay optional at both sizes: a project selects LightBDD only where shared business language earns its cost, and plain xUnit tests prove the same scenarios without it. Structural rules that no analyzer or `model check` finding covers stay as static checks over compiled code beside the pyramid, in flat files with no production folder counterpart.

Domain behavior is deterministic: the same explicit inputs produce the same new state or the same refusal. A database, host, container, clock, or mock in a Domain test hides nondeterminism behind the call, so the same test passes and fails with no code change. The tier covers factories, every lifecycle state, allowed and rejected transitions, invariants, value equality, collections, money rules, exceptions, and raised events.

Module and Slice Integration tests drive the real mediator against the real database provider. Background processors stay off in tests (`EnableBackgroundProcessors = false`, and `EnableRecurringJobs = false` where the project schedules jobs), so a reaction effect appears only when the test drains the outbox. One synchronous `IOutboxProcessor` drain primitive empties the outbox before the assertion, which replaces polling loops and `Task.Delay` waits: the test observes the same delivery every run, with no timing window in which it passes by luck.

One `[AssemblyFixture]` migrated template database serves the whole run. The fixture applies the schema once to a template database, then clones it per test class, or per test where class isolation is not enough, and drops each clone when its owner finishes. A PostgreSQL clone takes milliseconds, so each test starts from an empty migrated schema with no second container. A SQLite project copies an isolated migrated database file per test class with `Pooling=False` in the connection string, so closing one test file never clears the pool the others share. A project that resets tables between tests instead records that strategy in its testing documentation.

One fixture, one host factory, and one drain helper give every integration test the same database and configuration. A container per test group multiplies run time by the group count and buys no isolation a cloned database lacks, so the fixture starts the pinned PostgreSQL once per run, or builds one migrated SQLite template file, and supplies each test group its database before the host builds.

The real host is where routing, serialization, authentication, and authorization are wired together, so HTTP contract tests run there and cover Problem Details, authentication, and resource authorization with the real configuration. A test bypassing the host proves the handler a second time and misses the boundary where status codes and policy denials actually come from.

Result files name each test in full: its namespace, its containing types joined with dots, and its method, without data-row arguments. A renamed test then matches nothing instead of matching another test's same-named method, so the rename fails loudly instead of lingering as an awaited run. Matching by short name hides the rename behind a passing name the test no longer owns.

Persistence tests run against the selected provider rather than a substitute, in the Outbox and Persistence Plumbing tier. A Marten suite proves document serialization, typed-identifier mapping, concurrency, and schema application against PostgreSQL. An EF Core suite proves hybrid JSON and indexed-column mappings, value-converter round trips, migrations, uniqueness, and concurrency against its provider. Each suite also proves migration and schema parity with a smoke test that migrates a fresh database and compares the result with the model schema. An audit suite proves the append-only mechanism: PostgreSQL role privileges for a server database, or SQLite triggers for an embedded database.

Duplicate delivery proves idempotency at the same tier: the handler receives one outbox message twice, and the effect lands once. A project declaring idempotency on a reaction or an integration event earns that proof with the duplicate-delivery test, beside the one-hop proof of the effect itself in the integration tier.

### Scenario Harness Phases

A scenario test that uses the synced scenario harness states three phases in order, and each phase holds one role:

| Phase | Role |
|:---|:---|
| Given | Prepares the starting state through world builders and setup the scenario names. It asserts nothing and drives no act the scenario proves. |
| When | Executes the proved act: one command, one query, or the one trigger that starts the behavior under test. It asserts nothing. |
| Then | Observes the outcome: result fields, a later query state, staged envelopes, dead letters, or the refusal code. It sends no command and starts no trigger. |

A phase that borrows another phase's role hides which moment failed. An assertion inside Given passes against setup the test itself built, and a command inside Then proves a second act the scenario never named. The .NET analyzers `LS4002` and `LS4003` report a phase that breaks its role and a When block that executes more than one proved act in a single-use-case scenario. The [dotnet testing page](../packs/dotnet/testing.md) states the harness types and the .NET enforcement.

### Event-Driven Outbox Testing Protocol

An asynchronous effect travels in one chain: a command commits, the pipeline stages an envelope in the outbox, delivery runs a reaction or a job, and that work lands its effect. A scenario test turns background processing off and moves the chain only where the test calls a drain or a one-hop delivery, so each run delivers at the same point. Polling loops and sleep waits never stand in for that call. The test chooses one pattern from the claim it proves:

1. **Single use case, no drain.** The test sends one command or query through the mediator or the host and asserts its direct outcome: the result fields, a later query state, or the envelopes staged for it. It drains nothing, because no downstream effect is part of the claim. Where the scenario names the staged events, the test reads the staged envelopes and asserts that no other event type is staged. In Claimwick, the approve-expense scenario sends the approval, then asserts the expense state `approved` and the one staged approval envelope, and proves nothing about the payout the approval later triggers.
2. **One-hop reaction.** The test fires the trigger through the mediator, delivers one hop, and asserts the reaction or job effect through a query, a read model, or the state the effect wrote. One hop means the envelope the commit staged reaches its consumer once, and no further chain runs. In Claimwick, the schedule-payout scenario approves the expense, delivers the approval envelope one hop, and asserts the payout the reaction wrote.
3. **Redelivery of a real staged envelope.** The test reads a real envelope the harness staged, redelivers that same envelope by its message identifier, and asserts the effect landed once. The redelivered envelope is the captured row with its contract name, tenant, and payload, not a rebuilt event the test constructs. A reaction or an integration event that declares idempotency earns this pattern.
4. **Port fault, retry, and dead-letter.** The test faults a real outside port through a substitute at that port, advances a manual clock past each retry time, and exhausts the declared attempts. It then asserts the dead-lettered envelope: its message identifier, contract name, attempt count, and last error, plus the absence of a duplicate effect. A scenario whose ending is a dead letter proves nothing without the drain, the clock advances, and the dead-letter read.
5. **Seam contract and declared process saga.** A seam contract proves the contract between a producer and a consumer at their seam, as the next section states. A declared process saga proves a process record instead: the test runs the process steps in their declared order across the participant modules, delivers between steps, and asserts each step effect and the final settled state. Several proved acts in one When block belong to this pattern alone, because the process record declares every step the scenario runs.

A pattern that skips the delivery its claim needs proves the handler in isolation and misses the boundary where the effect is lost. A test that asserts before delivery, or that waits for a timer to deliver, passes and fails on scheduling alone.

### Seam Contract Tests

A seam is a declared meeting point between two owners: a decision port one module asks, a read model another module reads, a module or integration event envelope the pipeline stages, or a port an external system serves. A seam contract test proves what crosses that point, driven through the producer public boundary. It reads the real staged envelope or the real port call and asserts the contract facts: the contract name, the tenant, and the payload fields the consumer reads. Where a consumer exists, the test delivers the envelope one hop and asserts the consumer acted on that envelope.

In the library product, checking out a book stages the loan envelope at the lending seam. A seam contract test drives the checkout, reads the staged envelope, and asserts its contract name and its loan, book, and borrower fields, and then delivers it one hop and asserts the catalog copy state the consumer wrote. The test never constructs the consumer handler, resolves it from a service provider, or reads the database session to check the payload, because each of those steps bypasses the seam the contract exists to prove.

### Strict Scenario Probes

A scenario probe states its HTTP method, its path, and its expected status. A probe that omits any of the three is invalid: the tools apply no default method and no default status, and no request is sent for that probe. A report entry with no result never counts as a passed probe.

The model builder checks each probe against its use case record. It reports `probe-verb-drift` when the probe method disagrees with the HTTP method the use case declares, which includes a read-only probe on a mutating command. A multi-step probe satisfies the check when at least one step invokes the declared method.

It reports `probe-path-unknown` when the probe path, after placeholders and any query string are normalized, matches neither the route the use case declares nor any endpoint route declared for it. A success scenario whose test asserts only an HTTP status code, with no result field, query state, or staged event, reports `then-assertion-vague`. A change that rewrites a scenario `then`, `examples`, or `probe` beside implementation code, with no Intent or decision record change in the same change, reports `scenario-expectation-drift`.

In Claimwick, the submit-expense probe posts to the declared expense route as the signed-in claimant and expects `201` with the expense state asserted from the body. A probe that instead reads the expense list with a GET request proves a different use case, and the verb check reports it before the run.

### Proving Rules and Aggregates

An examples table holds the debated rows, and property tests range beyond them: each generated input checks the same stated property the rows illustrate. Seeding from the table ties the properties to reviewed values instead of invented ones. At large, each calculation rule earns property tests seeded from its scenario examples; at small, property tests stay optional. The table itself lives on a scenario proving the rule.

The transitions table declares every allowed move between states. A model-based test walks generated sequences through that model, checking allowed moves succeeding and rejected moves refused. Generating from the declared table keeps the model and the test in agreement by construction. At large, each aggregate earns a model-based test walking its declared transitions; at small, model-based tests stay optional. An expense test generates walks across submitted, approved, refused, and reimbursed, checking each move against the declared transitions. A walk attempting reimbursement from submitted ends in the refusal the transitions table allows.

### Naming Tests and Data

The failing test name is often the first thing anyone reads in a broken build. A name stating operation, condition, and expected result identifies the broken behavior without opening the file. A name such as `Test1` or `HappyPath` describes the author's intent instead of the behavior breaking, so the reader opens the file to learn what broke. A test class carries the name of the production type it covers.

A builder starting from valid state keeps each test focused on the one value it changes. Building state by bypassing Domain methods is reserved for a persistence compatibility test, since that test alone needs state the Domain refuses.

A focused assertion fails when the behavior it covers breaks. A broad object snapshot fails on an unrelated field addition, which trains readers to update it without reading it.

## Standards

None.

## Conventions

### Mirror Production Module Names

**ID:** `litespec/core/testing#mirror-production-module-names`

**Strength:** default

**Default:** Mirror the production module, aggregate, and use case folder names inside each test suite, with no layer segment.

**Replacement:** A project names its test tree shape in its testing documentation.

**Rationale:** When test folders mirror production folders, a reader finds the tests for a module without searching.

Harness and flat files stay exempt: a `Support` folder and flat static-check files need no production counterpart. Adapter tests sit under the adapter's `Infrastructure/` path and are exempt by kind, since they prove a scenario through an adapter owning no use case folder.

**Example:** Each test tree mirrors the production module folders, with no layer segment:

```text
Domain tests/
  Posts/
    Posts/
      CreateDraft/
      GetPost/
Integration tests/
  Posts/
    Posts/
      CreateDraft/
  Support/
Static checks/
```

The same module names appear in every test tree, apart from the exempt harness files and adapter tests.

**Checked by:** `litespec model check` reports `code-placement-drift` for a test folder under `{Module}/{Aggregates}/` naming no declared aggregate or use case, and `use-case-unimplemented` for a use case with scenarios and no `Application/` folder.

## Reference Example

This informative example demonstrates `litespec/core/testing#mirror-production-module-names`.

A publishing product mirrors its Posts module in every tier: `Posts/Posts/CreateDraft/` holds the domain and module integration tests for that use case, with no layer segment in the path. The static-check files stay flat, and the `Support/` folder holds the shared fixtures, both exempt from mirroring.
