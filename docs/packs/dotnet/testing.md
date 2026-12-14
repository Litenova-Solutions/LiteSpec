# .NET Testing

**Stack:** dotnet

**Concern:** tests

This page states how a .NET backend proves its behavior through tests, for .NET developers writing backend tests at every tier. Plain xUnit v3 tests carrying a `proves` mark prove scenarios in the Domain, Module and Slice Integration, and HTTP Contract tiers, and LightBDD feature classes stay an optional style for cross-layer business scenarios. The page also states the deterministic harness integration tests run with, so a reaction effect appears on the drain the test calls instead of on a timer.

## Concepts

### Deterministic Integration Harness

An integration test asserts what a caller observes: the response, a later read, or a reaction effect. A reaction effect travels through the outbox, so the test drains the outbox before asserting it. Tests turn background processing off (`EnableBackgroundProcessors = false`, and `EnableRecurringJobs = false` where the project schedules jobs) and drain with one synchronous `IOutboxProcessor` call through the durable-messaging test package. The drain replaces `EventuallyAsync` and `Task.Delay` polling loops: delivery happens where the test asks for it, so the assertion reads settled state on every run.

In Claimwick, the expense-approval test sends the approve command, drains the outbox, and then asserts the payout the schedule-payout reaction wrote. Without the drain, the test asserts before delivery, and a polling wait passes only when the processor happens to run first. The suite still runs through the real application host.

One `[AssemblyFixture]` owns the migrated template database for the run. The harness applies the release migrations once to the template, clones the database per test class or per test, and drops each clone when its owner finishes. A SQLite project copies a migrated temp file per test class and sets `Pooling=False` on its connection string, so one test closing its file never clears the shared pool under the others. A PostgreSQL project clones databases inside the one container the fixture starts, so class isolation costs a clone instead of a container.

A one-hop reaction or job proof fires the trigger through the mediator, drains once, and asserts the effect. Where the record declares idempotency, the proof delivers the same outbox message twice and asserts the effect landed once. EF Core and Marten suites add a migration parity smoke test: migrate a fresh database, then compare the applied schema with the model schema and fail on any drift.

### Synced Scenario Harness

A project that declares a `scenario-harness` sync target receives one generated file, `ScenarioHarness.generated.cs`, in the target folder and namespace the target names. The [sync page](../../tools/sync.md) states the declaration. The generated file holds the fixed harness types every scenario test in the project uses, so the phase grammar and the outbox reads have one shape instead of a copy per test class:

- `ScenarioContext<TWorld>` exposes `Given(...)`, `When(...)`, and `Then(...)` phase wrappers, typed as `GivenScope<TWorld>`, `WhenScope<TWorld>`, and `ThenScope<TWorld>`. The Given scope exposes world builders only. The When scope exposes the one command, query, or outbox act the scenario proves. The Then scope exposes the result, query, and outbox assertions.
- `IOutboxTestHarness` exposes the outbox reads and deliveries in the table below.
- `StagedEnvelope<TEvent>(MessageId, ContractName, TenantId, Payload, RawPayloadJson)` and `DeadLetterEnvelope<TEvent>(MessageId, ContractName, TenantId, AttemptCount, LastError, Payload)` are the envelope records the harness reads and redelivers.

| Harness member | Returns | Proves |
|:---|:---|:---|
| `ReadStagedAsync<TEvent>(tenantId, cancellationToken)` | The staged envelopes of one event type, optionally for one tenant | The envelopes the commit staged, with message identifier, contract name, tenant, payload, and raw payload JSON |
| `AssertNothingElseStagedAsync(expectedEventTypes)` | No return value; it fails the test on any other staged type | That the act staged exactly the events the scenario names and no more |
| `DeliverOneHopAsync(cancellationToken)` | The number of envelopes delivered | That one staged envelope reached its consumer once |
| `DrainToSettledAsync(cancellationToken)` | The number of envelopes delivered until the outbox settles | That a whole reaction or job chain ran to its end |
| `RedeliverAsync(messageId, cancellationToken)` | No return value | That the same captured envelope delivered a second time |
| `ReadDeadLettersAsync<TEvent>(cancellationToken)` | The dead-lettered envelopes of one event type | That exhausted envelopes rest with their attempt count and last error |
| `AssertDeadLetteredAsync<TEvent>(expectedAttempts, cancellationToken)` | The one dead-lettered envelope | That an envelope dead-lettered after exactly the expected attempts |

The project hand-writes one harness implementation of `IOutboxTestHarness` in its test `Support` folder, over the same fixture, host factory, and cloned database the integration tier already uses, with background processors off. The generated contract stays fixed, so a test class never invents its own drain, polling helper, or envelope read. A harness implementation disposes its cloned database or pooled slot when its owner finishes, so class isolation keeps the cost of one clone instead of one container.

### Event-Driven Outbox Testing Protocol in .NET Tests

Each scenario test chooses the pattern its claim needs and calls the harness member that pattern names. The cross-stack [testing page](../../core/testing.md) states the five patterns; this section states the .NET calls and the facts the model builder reads from the test body.

1. **Single use case, no drain.** Send the one command or query through the mediator or the host. Assert the result fields or a later query state. Where the scenario names the staged events, call `ReadStagedAsync<TEvent>` for each named type and `AssertNothingElseStagedAsync` with exactly those types. Deliver nothing: the payout a Claimwick approval later triggers is a different scenario claim.
2. **One-hop reaction.** Fire the trigger, call `DeliverOneHopAsync`, and assert the effect through a public query or read model. Call `DrainToSettledAsync` only where the claim covers the whole chain to its settled end. The reader records `UsesOutboxDrain` for a drain or one-hop call, and a trigger-home scenario derives no confirmation from an assertion alone without one, unless its ending states a before-delivery fact.
3. **Redelivery of a real staged envelope.** Read the staged envelope with `ReadStagedAsync<TEvent>`, call `RedeliverAsync` with its `MessageId`, and assert the effect landed once. The reader records `UsesEnvelopeRedelivery`. A rebuilt event the test constructs proves its own payload, so the redelivery uses the captured `StagedEnvelope<TEvent>` row.
4. **Port fault, retry, and dead-letter.** Substitute the outside port only, advance the manual clock (`Advance`, `AdvanceAsync`, or `SetUtcNow`, which the reader records as `UsesClockAdvance`), and drain after each attempt until the retries exhaust. Then call `AssertDeadLetteredAsync<TEvent>` with the declared attempt count, or read the dead letters with `ReadDeadLettersAsync<TEvent>`, and assert the attempt count and last error on the `DeadLetterEnvelope<TEvent>`. The reader records `AssertsDeadLetter`. A dead-letter scenario without the drain and the dead-letter read confirms nothing.
5. **Seam contract and declared process saga.** Drive the producer, assert the seam envelope as the next section states, and deliver one hop to the consumer. For a process scenario, run the steps the process record declares in order, deliver between steps, and assert each step effect and the final state. A process scenario is the one When block that may execute more than one proved act, because the process record declares each act.

### Seam Contract Tests in .NET Tests

A seam contract test drives the producer through the mediator or the host, reads the real `StagedEnvelope<TEvent>`, and asserts `ContractName`, `TenantId`, and the typed `Payload` fields the consumer reads, with `RawPayloadJson` held to the declared payload shape where the consumer reads JSON. It then calls `DeliverOneHopAsync` and asserts the consumer effect through a query or read model. The test resolves no handler or repository, constructs no consumer, and reads no persistence context or document session: `LS4004` and `LS4005` report each of those outside the exempt harness files. In the library product, the checkout seam test asserts the loan envelope contract name and loan, book, and borrower fields, delivers it one hop, and asserts the catalog copy state.

### Test Analyzers LS4001 Through LS4007

The analyzers package reports seven test rules, all in the `LiteSpec.Tests` category at error severity under the provision `litespec/quality/testing#prove-each-scenario-through-the-public-boundary`:

| Rule | Reports |
|:---|:---|
| `LS4001` | A test with no assertion, where an empty assertion helper or a literal tautology such as `Assert.True(true)` counts as no assertion |
| `LS4002` | An assertion inside Given or When, a command dispatch inside Then, or world-builder setup inside When |
| `LS4003` | More than one command or query send inside one When block of a single-use-case scenario; a declared process saga is exempt |
| `LS4004` | A test outside the harness that constructs or resolves a type ending in `Handler` or `Repository`, directly or through the service provider |
| `LS4005` | A scenario test that references a persistence context, a document session, or raw SQL outside `Support` and plumbing tests |
| `LS4006` | A polling or sleep wait, such as `Task.Delay`, `Thread.Sleep`, or an `EventuallyAsync` helper, in place of a harness drain or a manual clock advance |
| `LS4007` | A tautological assertion, or a refusal code checked only with a negated assertion |

Files under a `Support` folder and classes whose names end in `Fixture`, `Harness`, `WorldBuilder`, `Factory`, `PlumbingTests`, `ParityTests`, `ConcurrencyTests`, or `AuditAppendOnlyTriggerTests` are exempt from `LS4004` and `LS4005`, because the harness and the plumbing suites own those reaches. Every other test drives behavior through the mediator, the endpoint, or the Domain entry point its tier names, and observes state through public queries or the harness reads.

The model builder reads the same discipline from the test body: a test confirms a scenario only when it actually dispatches the command or query type or requests the route, asserts an observable value beyond an HTTP status code, and keeps every helper it calls non-empty and non-tautological. A success test that asserts only a status code reports `then-assertion-vague`, and a refusal code that appears only inside a negated assertion confirms no refusal.

### Optional LightBDD Scenarios

A project uses LightBDD only where business language improves shared understanding of cross-layer behavior, and at either project size the choice stays optional. A business scenario is then a C# method on a LightBDD feature class: its steps are calls to step methods, and its readable text is the scenario method, the step method names, and the generated report. LightBDD binds steps at compile time, so a step that no longer exists, or whose parameters changed, fails the build rather than the run. Routine behavior stays in plain xUnit tests at the narrower tier, where a failure points at the exact rule in milliseconds.

Each scenario carries one `proves` claim naming the scenario record it proves, written as a mark on the scenario method in the declared style. The example below traces a cancellation scenario:

```csharp
/// <proves>scenario/cancel-order.canceling-twice-is-refused</proves>
```

A plain `[Fact]` or `[Theory]` test proves the same way, with the same mark on the test method and a direct call through the mediator, the endpoint, or the domain entry point its tier names. The claim names the scenario, the steps call the proved use case through a public boundary, and the assertion checks its result. Without the claim, the model builder does not know which scenario the class proves.

### Step Boundaries and Assertions

Each LightBDD step calls the HTTP API or another declared public system boundary, and each plain test calls the boundary its tier names: domain inputs, the mediator message, or the HTTP endpoint. A test reaching past the boundary depends on implementation detail, so a refactoring breaks the scenario without breaking the behavior. Each step definition translates its business phrase into a typed test-driver call, keeping HTTP mechanics, JSON shapes, and assertion mechanics in the driver while the scenario stays readable. Step definitions resolve no repositories, handlers, sessions, or the production service provider.

Each scenario asserts an observable outcome: a response, a later read, a durable event, an audit record, or another observable outcome. A run asserting nothing proves only that nothing threw. Direct database assertions appear only for a documented durable boundary, such as an outbox row, where the stored row is itself the promised evidence.

### Scenario Ownership and Isolation

Each scenario owns its identifiers, actor context, requests, responses, and expected state. A scenario borrowing identifiers or state prepared elsewhere breaks when that other setup changes. Owning everything keeps each scenario self-contained and runnable alone.

The suite resets database state between scenarios and avoids order dependencies. State left by one scenario becomes a hidden precondition of the next, and the suite then passes only in one order. Hooks await asynchronous setup and cleanup without replacing the original scenario failure, so the evidence stays trustworthy.

### Suite Layout

Plain test classes group under `{Module}/{Aggregates}/{UseCase}/` folders in the Domain, Module and Slice Integration, and HTTP Contract test projects, with a module-level read dropping the aggregate segment. LightBDD feature classes, where a project uses them, group under the same folders. A test filed by business module and aggregate sits beside the vocabulary it exercises, so a reader finds every example of one aggregate in one folder.

Reusable step definitions stay narrow and serve one business vocabulary. A step reused across vocabularies, such as a generic success step, means something subtly different in each place and couples unrelated modules to one definition. Each scenario context object holds only scenario state; resolving services from it turns it into a service locator hiding what the scenario depends on.

The small pull-request subset carries a critical test trait on the test, separate from the `proves` claim, whether the test is plain xUnit or a LightBDD scenario. The trait selects the small subset whose failure stops a release, for fast pull-request feedback. The subset keeps a stated size bound and an owner keeping it within that bound.

Every .NET test project runs xUnit v3 4.x (`xunit.v3`) on `Microsoft.Testing.Platform` with `Microsoft.Testing.Extensions.TrxReport`, each pinned in the manifest. A project adding LightBDD takes `LightBDD.XUnit3` beside the same host, so plain tests and feature classes share one test host and one result format.

### Persistence Snapshot Harness

A .NET consumer proves its stored documents still read by keeping one snapshot per release and a small console project that reads and writes them. On record the harness serializes one canonical instance of each stored aggregate root and outbox envelope through the product serializer and writes the snapshots; on check it deserializes every snapshot and prints one JSON object per line with the snapshot file, whether it reads, and why not.

In Claimwick, the harness holds one submitted expense and one payout outbox envelope. After the team changes how the expense stores its amount, the check run prints a failed line for the earlier release, and `litespec verify persistence-compat` reports the snapshot as incompatible until the team adds the converter that reads the earlier shape. The harness prints only the JSON lines, one object per line, such as `{"file": ".litespec/proof/persistence-snapshots/v1/expense.json", "status": "ok", "message": ""}`. It serializes through the product serializer, not a test copy, and it holds one canonical instance of each stored document, so a passing check proves the current code reads what the earlier release stored.

### Synced Calculation Examples and Aggregate Transitions

A calculation scenario table and an aggregate transition table reach their xUnit tests directly from the records through `litespec sync`. Declaring a `calculation-examples` sync target aimed at a test project emits `<Module>CalculationExamples.generated.cs` with one strongly typed row record and `TheoryData` factory per scenario carrying `examples`, rendering numeric money outputs as exact `decimal` literals so tests bind `[MemberData]` straight to the specification rather than copying expected values by hand.

Declaring an `aggregate-transitions` sync target emits `<Module>AggregateTransitions.generated.cs` with `States`, `AllowedTransitions()`, `DisallowedTransitions()`, and `IsAllowed(...)` per stateful aggregate so model-based lifecycle tests stay locked to the aggregate record. The model builder records whether a test binds its rows to the synced calculation examples or transitions data, and a scenario carrying an `examples` table confirms through the synced rows where the project declares the target, not through expected values the test copies by hand.

## Standards

None.

## Conventions

None.
