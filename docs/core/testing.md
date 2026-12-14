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
