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

A calculation scenario table and an aggregate transition table reach their xUnit tests directly from the records through `litespec sync`. Declaring a `calculation-examples` sync target aimed at a test project emits `<Module>CalculationExamples.generated.cs` with one strongly typed row record and `TheoryData` factory per scenario carrying `examples`, rendering numeric money outputs as exact `decimal` literals so tests bind `[MemberData]` straight to the specification rather than copying expected values by hand. Declaring an `aggregate-transitions` sync target emits `<Module>AggregateTransitions.generated.cs` with `States`, `AllowedTransitions()`, `DisallowedTransitions()`, and `IsAllowed(...)` per stateful aggregate so model-based lifecycle tests stay locked to the aggregate record.

## Standards

None.

## Conventions

None.
