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

### Test Project Granularity and Closed Test Folders

Test project granularity follows the project size the records declare. A small project keeps one Domain test project for every module. A large project splits Domain tests per module, so a compile or a failure points at one module, while integration and HTTP contract tests still compose the whole host in single projects.

| Size | Test projects |
|:---|:---|
| `size: small` | `{Product}.Domain.Tests`, `{Product}.Application.Tests`, `{Product}.WebApi.Tests`, and `.litespec/proof/withheld/{Product}.Withheld.Tests` |
| `size: large` | `{Product}.{Module}.Domain.Tests` for each declared module, `{Product}.Kernel.Domain.Tests`, and optional `{Product}.{Rulebook}.Domain.Tests`; one `{Product}.Application.Tests`; one `{Product}.WebApi.Tests`; and `.litespec/proof/withheld/{Product}.Withheld.Tests` |

The optional split of an integration project into a shared test kit and per-module projects is a scale step past this base granularity. The pinned stack section states its activation thresholds.

Every test project holds files only in the closed folder set for its kind. A folder outside the set, or a file of a named kind outside its folder, hides proof where no listing expects it. The tables below state the top-level set for each project kind.

Single-project Domain tests, for `size: small`, hold these top-level folders:

| Folder | Holds |
|:---|:---|
| `{Module}/` | Domain tests, one folder per declared module |
| `Kernel/` | Tests for shared kernel types and values |
| `Rulebooks/` | Tests for rulebook rules in the single Domain project |
| `Support/` | Harness, fixtures, builders, and drivers, with no test methods |

Per-module Domain tests, for `size: large`, hold these top-level folders in each `{Product}.{Module}.Domain.Tests` project:

| Folder | Holds |
|:---|:---|
| `{Aggregates}/` | Aggregate lifecycle, transition, and invariant tests |
| `{ModuleUseCase}/` | Domain tests for one module use case |
| `Rules/` | Domain rule tests that answer to no single aggregate |
| `Generated/` | Synced calculation examples and aggregate transition tests |
| `Support/` | Harness, fixtures, builders, and drivers, with no test methods |

The `{Product}.Kernel.Domain.Tests` project holds `Domain/`, `Values/`, `Auditing/`, and `Support/`. The optional `{Product}.{Rulebook}.Domain.Tests` project holds `{Jurisdiction}/`, `Generated/`, and `Support/`.

Integration tests hold these top-level folders:

| Folder | Holds |
|:---|:---|
| `{Module}/` | Module and slice integration tests |
| `Seams/{ProducerModule}To{ConsumerModule}/` | Seam contract tests for one producer and consumer pair |
| `Plumbing/` | Harness plumbing, migration parity, and concurrency suites |
| `Support/` | Harness, fixtures, builders, and drivers, with no test methods |

HTTP Contract tests hold these top-level folders:

| Folder | Holds |
|:---|:---|
| `{Module}/` | Endpoint and authorization tests for one module |
| `Flows/{Flow}/` | Cross-module flow tests, one folder per declared flow |
| `Security/` | Authentication and authorization surface tests |
| `Surface/` | Route and contract surface tests with no business flow |
| `Support/` | Harness, fixtures, builders, and drivers, with no test methods |

Withheld proof holds record files under `.litespec/proof/withheld/` and their tests in `{Product}.Withheld.Tests`:

| Folder or file | Holds |
|:---|:---|
| `.litespec/proof/withheld/{module}/{aggregate}.yaml` | One withheld aggregate proof record |
| `.litespec/proof/withheld/{module}/{module}.yaml` | One withheld module proof record |
| `.litespec/proof/withheld/platform/platform.yaml` | The withheld platform proof record |
| `{Product}.Withheld.Tests/{Module}/{Aggregate}WithheldTests.cs` | Tests for one withheld aggregate record |
| `{Product}.Withheld.Tests/{Module}/{Module}WithheldTests.cs` | Tests for one withheld module record |
| `{Product}.Withheld.Tests/Platform/PlatformWithheldTests.cs` | Tests for the withheld platform record |
| `{Product}.Withheld.Tests/Support/` | Harness and readers for withheld records, with no test methods |

Inside a `{Module}/` folder, only these subfolders are listed:

| Folder | Holds |
|:---|:---|
| `{Aggregates}/` | Tests for aggregate behavior and lifecycles |
| `{ModuleUseCase}/` | Tests for one module use case |
| `Reactions/On{Fact}/` | Reaction tests, named for the fact they answer |
| `Jobs/{Job}/` | Job tests, one folder per job |
| `Processes/{Process}/` | Process saga tests, one folder per process |
| `Adapters/{ExternalSystem}/` | Adapter tests for one external system |
| `Rules/` | Rule tests that answer to no single aggregate or use case |
| `Generated/` | Synced example and transition tests |
| `Support/` | Module-scoped helpers, with no test methods |

A `Support/` folder holds the harness, fixtures, builders, and drivers its project uses, and it declares no test methods. While `Support/` directly holds at most 12 files, those files sit directly in it. Past 12 files, the files group into `Host/`, `Outbox/`, `Ports/`, `Drivers/`, or `World/` subfolders, and no other grouping folder appears directly in `Support/`.

A helper lives at the lowest folder that holds every test that uses it. A helper used by one class stays private inside that class. A helper used by one aggregate goes to `{Module}/{Aggregates}/Support/`, and a helper used by one module goes to `{Module}/Support/`.

A helper used across modules goes to the top-level `Support/` folder. World builders and fixtures that arrange state go to `Support/World/`. Drivers that call a public boundary go to `Support/Drivers/`. Outside-port substitutes go to `Support/Ports/`, and host and outbox plumbing go to `Support/Host/` and `Support/Outbox/`.

The [Naming and Code Style](../../workspace/naming.md) page lists the Test Role Suffixes table and the Test Support Suffixes table. A test class carries the suffix its role assigns there and matches its file name, and a support type carries its support suffix and matches its file name.

Banned batch and vague name fragments stay out of test and support names, because they state storage order or a miscellaneous bucket instead of the subject. The banned fragments are `Part1`, `Part2`, `CoreScenario`, `EntriesA`, `Batch1`, `Slice1`, `Wave1`, `Helpers`, `Helper`, `Utils`, `Utility`, `Common`, `Shared`, `Misc`, `Other`, `General`, `Base`, `TestBase`, `Manager`, and `Stuff`.

A non-generated test file stays within a 500-line focus budget, because one file proves one subject at a readable size. `test-class-oversized` (level R) reports a non-generated test file past 500 lines, or one that proves several triggers or use cases outside `Flows/` and `Seams/`.

### Arrange, Act, and Assert Phase Comments

Every non-generated `[Fact]` and `[Theory]` method marks its three phases with single-line comments in ascending source order: `// Arrange`, `// Act`, and `// Assert`. The rule covers plain xUnit tests and `ScenarioRunner` tests. Generated files carry no such comments, and LightBDD `[Scenario]` methods carry none, because their step calls already name the phase each step runs.

`// Arrange` sets up the world and inputs. `// Act` performs the one command, query, or outbox act the test proves. `// Assert` checks the observable outcome. In a `ScenarioRunner` test, the three comments sit before the `Given`, `When`, and `Then` calls in that order, and the scopes keep the same boundary `LS4002` checks.

```csharp
[Fact]
public async Task ApproveExpense_PendingExpense_ReturnsApprovedResult()
{
    // Arrange
    var pending = World.PendingExpense();
    // Act
    var result = await SendAsync(new ApproveExpenseCommand(pending.Id));
    // Assert
    result.Status.Should().Be(ExpenseStatus.Approved);
}
```

A reader scans the three comments and reads the act without reading the setup or the assertions. An assertion that appears before `// Assert`, or a second act after `// Act`, breaks the order a reader relies on, and `LS4010` reports the method.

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

Where the sync target sets `assertionScope: true`, the generated `Then` scope wraps its body in `AwesomeAssertions.Execution.AssertionScope`. Several assertions in one `Then` then report together on failure, instead of stopping at the first failed assertion. A target without `assertionScope: true` generates the plain `Then` scope, and the test keeps the same `// Assert` comment position.

### Event-Driven Outbox Testing Protocol in .NET Tests

Each scenario test chooses the pattern its claim needs and calls the harness member that pattern names. The cross-stack [testing page](../../core/testing.md) states the five patterns; this section states the .NET calls and the facts the model builder reads from the test body.

1. **Single use case, no drain.** Send the one command or query through the mediator or the host. Assert the result fields or a later query state. Where the scenario names the staged events, call `ReadStagedAsync<TEvent>` for each named type and `AssertNothingElseStagedAsync` with exactly those types. Deliver nothing: the payout a Claimwick approval later triggers is a different scenario claim.
2. **One-hop reaction.** Fire the trigger, call `DeliverOneHopAsync`, and assert the effect through a public query or read model. Call `DrainToSettledAsync` only where the claim covers the whole chain to its settled end. The reader records `UsesOutboxDrain` for a drain or one-hop call, and a trigger-home scenario derives no confirmation from an assertion alone without one, unless its ending states a before-delivery fact.
3. **Redelivery of a real staged envelope.** Read the staged envelope with `ReadStagedAsync<TEvent>`, call `RedeliverAsync` with its `MessageId`, and assert the effect landed once. The reader records `UsesEnvelopeRedelivery`. A rebuilt event the test constructs proves its own payload, so the redelivery uses the captured `StagedEnvelope<TEvent>` row.
4. **Port fault, retry, and dead-letter.** Substitute the outside port only, advance the manual clock (`Advance`, `AdvanceAsync`, or `SetUtcNow`, which the reader records as `UsesClockAdvance`), and drain after each attempt until the retries exhaust. Then call `AssertDeadLetteredAsync<TEvent>` with the declared attempt count, or read the dead letters with `ReadDeadLettersAsync<TEvent>`, and assert the attempt count and last error on the `DeadLetterEnvelope<TEvent>`. The reader records `AssertsDeadLetter`. A dead-letter scenario without the drain and the dead-letter read confirms nothing.
5. **Seam contract and declared process saga.** Drive the producer, assert the seam envelope as the next section states, and deliver one hop to the consumer. For a process scenario, run the steps the process record declares in order, deliver between steps, and assert each step effect and the final state. A process scenario is the one When block that may execute more than one proved act, because the process record declares each act.

### Seam Contract Tests in .NET Tests

A seam contract test drives the producer through the mediator or the host, reads the real `StagedEnvelope<TEvent>`, and asserts `ContractName`, `TenantId`, and the typed `Payload` fields the consumer reads, with `RawPayloadJson` held to the declared payload shape where the consumer reads JSON. It then calls `DeliverOneHopAsync` and asserts the consumer effect through a query or read model. The test resolves no handler or repository, constructs no consumer, and reads no persistence context or document session: `LS4004` and `LS4005` report each of those outside the exempt harness files. In the library product, the checkout seam test asserts the loan envelope contract name and loan, book, and borrower fields, delivers it one hop, and asserts the catalog copy state.

### Test Analyzers LS4001 Through LS4010

The analyzers package reports ten test rules, all in the `LiteSpec.Tests` category at error severity under the provision `litespec/quality/testing#prove-each-scenario-through-the-public-boundary`:

| Rule | Reports |
|:---|:---|
| `LS4001` | A test with no assertion, where an empty assertion helper or a literal tautology such as `Assert.True(true)` counts as no assertion |
| `LS4002` | An assertion inside Given or When, a command dispatch inside Then, or world-builder setup inside When |
| `LS4003` | More than one command or query send inside one When block of a single-use-case scenario; a declared process saga is exempt |
| `LS4004` | A test outside the harness that constructs or resolves a type ending in `Handler` or `Repository`, directly or through the service provider, or that substitutes a type ending in `Handler`, `Repository`, `DbContext`, or `DocumentSession` through `Substitute.For` or `Substitute.ForPartsOf` |
| `LS4005` | A scenario test that references a persistence context, a document session, or raw SQL outside `Support` and plumbing tests |
| `LS4006` | A polling or sleep wait, such as `Task.Delay`, `Thread.Sleep`, or an `EventuallyAsync` helper, in place of a harness drain or a manual clock advance |
| `LS4007` | A tautological assertion, or a refusal code checked only with a negated assertion |
| `LS4008` | A `[Fact]`, `[Theory]`, or `[Scenario]` test method declared inside a `Support/` folder |
| `LS4009` | A test or support type that violates the closed role suffixes, carries a banned batch or vague name fragment, or does not match its file name |
| `LS4010` | A non-generated `[Fact]` or `[Theory]` method that omits `// Arrange`, `// Act`, or `// Assert`, or that places them outside ascending source order |

Files under a `Support` folder and classes whose names end in `Fixture`, `Harness`, `WorldBuilder`, `Factory`, `PlumbingTests`, `ParityTests`, `ConcurrencyTests`, or `AuditAppendOnlyTriggerTests` are exempt from `LS4004` and `LS4005`, because the harness and the plumbing suites own those reaches. Every other test drives behavior through the mediator, the endpoint, or the Domain entry point its tier names, and observes state through public queries or the harness reads.

`LS4008` applies only inside `Support/` folders, where helpers live and tests do not. `LS4010` skips generated files and LightBDD `[Scenario]` methods, and `LS4009` reads the Test Role Suffixes and Test Support Suffixes tables on the [Naming and Code Style](../../workspace/naming.md) page. `LS2069` also runs in test projects: a type carrying a `seeds` mark compiles only in a build that defines `DEBUG`, so cast seed code stays out of release binaries.

The model builder reads the same discipline from the test body: a test confirms a scenario only when it actually dispatches the command or query type or requests the route, asserts an observable value beyond an HTTP status code, and keeps every helper it calls non-empty and non-tautological. A success test that asserts only a status code reports `then-assertion-vague`, a success HTTP probe for a use case with declared output fields that asserts only status reports `probe-assertion-vague`, and a refusal code that appears only inside a negated assertion confirms no refusal.

### Pinned Testing Library Stack, Optional Capabilities, and Exclusions

Every .NET test project uses one pinned testing stack, with versions pinned in the manifest so each project reads the same contracts. The stack centers on xUnit v3 on `Microsoft.Testing.Platform`, one assertion dialect, a manual clock, and deterministic outbox draining through the durable messaging test packages.

The required and default stack is:

| Library | Version | Role |
|:---|:---|:---|
| `xunit.v3` | 4.x | Test host on `Microsoft.Testing.Platform` |
| `Microsoft.Testing.Extensions.TrxReport` | 2.x | TRX result reports |
| `Microsoft.Testing.Extensions.CodeCoverage` | 18.x | Code coverage collection |
| `AwesomeAssertions` | 9.x | Assertions, with `AssertionScope` from `AwesomeAssertions.Execution.AssertionScope` |
| Synced `ScenarioRunner` | Generated by `litespec sync` | `Given`, `When`, and `Then` scopes and harness reads |
| `Microsoft.Extensions.TimeProvider.Testing` | Pinned in the manifest | `FakeTimeProvider` and `FakeTimeProviderExtensions.AdvanceUntilCompletedAsync` |
| `LiteBus.Testing.DurableMessaging` | 8.2+ | Deterministic outbox draining and envelope reads |
| `LiteBus.Testing.Mediation` | 8.2+ | Mediator dispatch in tests |
| `Microsoft.AspNetCore.Mvc.Testing` | 11.x | HTTP host factory for contract tests |
| `YamlDotNet` | 18.x | YAML record and withheld proof reads |

A project adds an optional capability only where its stated activation holds, and the capability stays inside the folder home and boundary its entry names. An optional package never replaces a required stack entry, a synced row, or a withheld case.

1. **`FsCheck` (3.x) for Domain invariants.** Activation: a Domain invariant or state machine spans an input space that a few examples cannot cover, such as amounts, dates, and state combinations together. Home: the Domain test project folder for the aggregate or use case it proves. Boundary: each property run records a deterministic seed and a bounded `MaxTest` with the default of `100`, runs in under one second per property (`< 1s`), and a failure shrinks to a readable case. Property tests never replace `CalculationExamplesTests` rows synced from records or withheld cases, which stay exact.
2. **`WireMock.Net` (2.x) for external HTTP adapters.** Activation: a module owns an adapter that calls an external HTTP system. Home: `{Module}/Adapters/{ExternalSystem}/{ExternalSystem}AdapterTests.cs` in the Integration project. Boundary: one loopback server per test class proves the request shape, the mapped response, error mapping, timeout handling, and retry behavior. The tests reach no real internet address, so a run stays deterministic off the network.
3. **Hand-written port stubs, with optional `NSubstitute` (6.x) for outside ports.** The default is a `{ExternalSystem}PortStub` in `Support/Ports/`, hand-written against the outside port interface. Activation for `NSubstitute`: a narrow single-test check where no shared stub exists. A large outside port surface does not by itself permit `NSubstitute`. Boundary: substitution covers outside ports only, never own handlers, repositories, `DbContext` instances, or document sessions, and `LS4004` reports substitution of a type ending in `Handler`, `Repository`, `DbContext`, or `DocumentSession`.
4. **`LightBDD.XUnit3` (3.x) for stakeholder flow reports.** Activation: a cross-layer flow needs readable Gherkin text or an HTML report for people outside the team. Home: `WebApi.Tests/Flows/{Flow}/`, with `{Flow}FlowFeatureTests.cs` and `{Flow}FlowSteps.cs`. Boundary: LightBDD stays inside `Flows/`, and routine behavior stays in plain xUnit tests at the narrower tier.
5. **`Testcontainers.PostgreSql` (4.x) for PostgreSQL consumers.** Activation: the product stores its data in PostgreSQL. Home: the `[AssemblyFixture]` in the integration and HTTP Contract projects starts one container and migrates one template database. Boundary: each test class clones its database inside that container with `CREATE DATABASE ... TEMPLATE`, so classes run in parallel with no shared rows and no database reset between tests.
6. **`dotnet-stryker` (5.x) for mutation auditing.** Activation: a periodic or nightly run audits Domain and rulebook tests by mutating production code and checking that tests fail. Boundary: the run is a scheduled audit, not a pull-request gate, and its report guides new tests. Money-risk rules carry a mutation score of at least 85%, and a rule below that bound gains tests before the next audit.
7. **Test kit split for a large integration project.** Activation: a `size: large` integration project grows past 400 test files or a 20s incremental compile time. Home: a shared `{Product}.Application.TestKit` holds the composed host, fixtures, and harness; per-module `{Product}.{Module}.Application.Tests` projects hold module tests; and `{Product}.CrossModule.Application.Tests` holds seam and cross-module tests. Boundary: below both thresholds, the single `{Product}.Application.Tests` project stays.

The stack excludes four library choices, each for a stated reason:

1. **`Verify` and snapshot approval libraries stay out.** An approval step lets a run accept a new snapshot as correct, so an agent can accept a buggy snapshot and the suite passes on its own word. That breaks the separation between the code author and the oracle that states the expected value. Persistence compatibility stays with `litespec verify persistence-compat`, which reads earlier snapshots through the product serializer.
2. **`AutoFixture` and random `Bogus` generators stay out.** Random object generation hides the business edge cases a scenario exists to prove, varies between runs, and leaves a cold reader unable to reconstruct the input from the test text. A world builder that states each value in words keeps the input readable and repeatable.
3. **`FluentAssertions` 8.x and `Shouldly` stay out.** `FluentAssertions` 8.x carries a commercial license, and a second assertion dialect splits one suite into two reading styles. The single assertion dialect is `AwesomeAssertions` 9.x, so a reader learns one assertion vocabulary for every test project.
4. **`Respawn` stays out.** Resetting one shared database between tests serializes the suite and couples tests to a reset order. Per-class template database cloning gives each class its own rows, keeps lock-free parallelism, and drops the clone when its owner finishes.

### Optional LightBDD Scenarios

A project uses LightBDD only where business language improves shared understanding of cross-layer behavior, and at either project size the choice stays optional. A business scenario is then a C# method on a LightBDD feature class: its steps are calls to step methods, and its readable text is the scenario method, the step method names, and the generated report. LightBDD binds steps at compile time, so a step that no longer exists, or whose parameters changed, fails the build rather than the run. Routine behavior stays in plain xUnit tests at the narrower tier, where a failure points at the exact rule in milliseconds.

Each scenario carries one `proves` claim naming the scenario record it proves, written as a mark on the scenario method in the declared style. The example below traces a cancellation scenario:

```csharp
/// <proves>scenario/cancel-order.canceling-twice-is-refused</proves>
```

A plain `[Fact]` or `[Theory]` test proves the same way, with the same mark on the test method and a direct call through the mediator, the endpoint, or the domain entry point its tier names. The claim names the scenario, the steps call the proved use case through a public boundary, and the assertion checks its result. Without the claim, the model builder does not know which scenario the class proves.

Where a project uses LightBDD, the feature class and its steps live in the HTTP Contract project under `Flows/{Flow}/`, as `{Flow}FlowFeatureTests.cs` and `{Flow}FlowSteps.cs`. The `[Scenario]` methods carry no `// Arrange`, `// Act`, or `// Assert` comments, because each step call already names its phase in business words.

### Step Boundaries and Assertions

Each LightBDD step calls the HTTP API or another declared public system boundary, and each plain test calls the boundary its tier names: domain inputs, the mediator message, or the HTTP endpoint. A test reaching past the boundary depends on implementation detail, so a refactoring breaks the scenario without breaking the behavior. Each step definition translates its business phrase into a typed test-driver call, keeping HTTP mechanics, JSON shapes, and assertion mechanics in the driver while the scenario stays readable. Step definitions resolve no repositories, handlers, sessions, or the production service provider.

Each scenario asserts an observable outcome: a response, a later read, a durable event, an audit record, or another observable outcome. A run asserting nothing proves only that nothing threw. Direct database assertions appear only for a documented durable boundary, such as an outbox row, where the stored row is itself the promised evidence.

### Scenario Ownership and Isolation

Each scenario owns its identifiers, actor context, requests, responses, and expected state. A scenario borrowing identifiers or state prepared elsewhere breaks when that other setup changes. Owning everything keeps each scenario self-contained and runnable alone.

The suite resets database state between scenarios and avoids order dependencies. State left by one scenario becomes a hidden precondition of the next, and the suite then passes only in one order. Hooks await asynchronous setup and cleanup without replacing the original scenario failure, so the evidence stays trustworthy.

### Suite Layout

Plain test classes group under the closed folders for their project kind: aggregate and use case folders in Domain projects, module, seam, and plumbing folders in Integration projects, and module, flow, security, and surface folders in HTTP Contract projects. A test filed by business module and aggregate sits beside the vocabulary it exercises, so a reader finds every example of one aggregate in one folder.

Reusable step definitions stay narrow and serve one business vocabulary. A step reused across vocabularies, such as a generic success step, means something subtly different in each place and couples unrelated modules to one definition. Each scenario context object holds only scenario state; resolving services from it turns it into a service locator hiding what the scenario depends on.

The small pull-request subset carries a critical test trait on the test, separate from the `proves` claim, whether the test is plain xUnit or a LightBDD scenario. The trait selects the small subset whose failure stops a release, for fast pull-request feedback. The subset keeps a stated size bound and an owner keeping it within that bound.

Every .NET test project runs xUnit v3 4.x (`xunit.v3`) on `Microsoft.Testing.Platform` with `Microsoft.Testing.Extensions.TrxReport`, each pinned in the manifest. A project adding LightBDD takes `LightBDD.XUnit3` beside the same host, so plain tests and feature classes share one test host and one result format.

### Persistence Snapshot Harness

A .NET consumer proves its stored documents still read by keeping one snapshot per release and a small console project that reads and writes them. On record the harness serializes one canonical instance of each stored aggregate root and outbox envelope through the product serializer and writes the snapshots; on check it deserializes every snapshot and prints one JSON object per line with the snapshot file, whether it reads, and why not.

In Claimwick, the harness holds one submitted expense and one payout outbox envelope. After the team changes how the expense stores its amount, the check run prints a failed line for the earlier release, and `litespec verify persistence-compat` reports the snapshot as incompatible until the team adds the converter that reads the earlier shape. The harness prints only the JSON lines, one object per line, such as `{"file": ".litespec/proof/persistence-snapshots/v1/expense.json", "status": "ok", "message": ""}`. It serializes through the product serializer, not a test copy, and it holds one canonical instance of each stored document, so a passing check proves the current code reads what the earlier release stored.

### Synced Calculation Examples, Aggregate Transitions, and Scenario Tests

A calculation scenario table, an aggregate transition table, and executable scenario tests reach their xUnit suites directly from the records through `litespec sync`. Declaring a `calculation-examples` sync target emits `<Module>CalculationExamples.generated.cs` with one strongly typed row record and `TheoryData` factory per scenario carrying `examples`, rendering numeric money outputs as exact `decimal` literals so tests bind `[MemberData]` straight to the specification rather than copying expected values by hand.

Declaring an `aggregate-transitions` sync target emits `<Module>AggregateTransitions.generated.cs` with `States`, `AllowedTransitions()`, `DisallowedTransitions()`, and `IsAllowed(...)` per stateful aggregate so model-based lifecycle tests stay locked to the aggregate record. Declaring a `scenario-tests` sync target emits continuous partial xUnit classes (`<Module>ScenarioTests.generated.cs`) from `scenario.probe`, typed `examples`, and `competesWith` concurrency race declarations (running competing commands against a cloned store and asserting one winner, the exact concurrency refusal, and final state). Each `proves` mark carries an optional proof-plane facet (`#domain`, `#integration`, `#http`, or `#live`) matching the tier and `scenarioEntry.minPlane` where declared, and `LS5016` rejects any other plane word.

### LiteBus Testing Host, LightBDD, and Test Results

A .NET test project that needs the mediator pipeline references `LiteBus.Testing.Hosting` at `8.2` or later. LightBDD scenarios use `LightBDD.XUnit3` delegate step tracing, and the `proves-unreached` finding reports a step no test reaches. Unified test-support exemptions cover `Support/`, `*Steps`, `*Fixture`, `*Harness`, `*WorldBuilder`, `*Factory`, `PlumbingTests`, `ParityTests`, `ConcurrencyTests`, and `AuditAppendOnlyTriggerTests`. When `TestResults/` holds no `.trx` files, `model check` emits one summary `test-results-missing` finding instead of one finding per scenario.

## Standards

### Keep Closed Test Folder Sets

**ID:** `litespec/packs/dotnet/testing#keep-closed-test-folder-sets`

**Strength:** required

**Statement:** Every .NET test project MUST place files and directories only inside the closed folder sets defined for its test project kind and declared records.

**Rationale:** A closed set gives each file one predictable home, so a reader finds tests for a module, aggregate, trigger, seam, flow, or adapter in the folder that states that relationship. An unlisted folder hides tests where no listing expects them, and a misplaced file reads as proof of a different claim.

**Example:** In Claimwick, the expense approval tests live under the spending module folder, the schedule payout reaction tests live under `Reactions/OnExpenseApproved/`, and a cross-module deposit proof lives under the seam folder that names its producer and consumer. A payout test filed at the project root sits outside every listed folder.

**Checked by:** `litespec model check` reports `code-placement-drift` (level S) for unlisted test folders or misplaced trigger, flow, seam, adapter, generated, or withheld files, and `folder-ungrouped` (level S) when a `Support/` folder exceeds 12 files directly; `litespec model review` reports `test-class-oversized` (level R) when a non-generated test file exceeds 500 lines or proves multiple triggers or use cases outside `Flows/` and `Seams/`.

### Keep Support Folders Free of Tests

**ID:** `litespec/packs/dotnet/testing#keep-support-folders-free-of-tests`

**Strength:** required

**Statement:** A `Support/` folder in a .NET test project MUST NOT declare any `[Fact]`, `[Theory]`, or `[Scenario]` test method.

**Rationale:** `Support/` holds the harness, fixtures, builders, and drivers every other test uses, so a test declared there runs beside its own helpers with no module home. Keeping tests in business folders keeps each proof beside the vocabulary it exercises and keeps helpers reusable in both directions.

**Example:** In Claimwick, the outbox drain helper lives in `Support/Outbox/` and the expense world builder lives in `Support/World/`, while the approval scenario test lives in the spending module folder. A `[Fact]` moved into `Support/` to sit beside its builder draws a build error.

**Checked by:** `dotnet build` reports `LS4008` when any `[Fact]`, `[Theory]`, or `[Scenario]` test method is declared inside a `Support/` folder.

### Use Test and Support Role Suffixes

**ID:** `litespec/packs/dotnet/testing#use-test-and-support-role-suffixes`

**Strength:** required

**Statement:** Every test class and test support type MUST carry its closed role suffix, match its file name, and avoid banned batch or vague name fragments.

**Rationale:** The suffix states the role before a reader opens the file, and file-name parity lets that reader find the type from its name alone. A batch fragment such as `Part1` states storage order instead of the subject, and a vague fragment such as `Helpers` states no role, so both hide what the type proves or holds.

**Example:** In the library product, a loan test class carries the test role suffix its table assigns and matches its file name, and the catalog world builder carries its support suffix in `Support/World/`. A class named with `Part1` or `Helpers` draws a build error even when its tests pass.

**Checked by:** `dotnet build` reports `LS4009` for a test or support type violating the closed role suffixes, banned name fragments, or file-name parity, and `litespec model check` reports `code-placement-drift` (level S) for test or support files with banned or non-canonical names.

### Mark Arrange, Act, and Assert in Every Test

**ID:** `litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test`

**Strength:** required

**Statement:** Every non-generated `[Fact]` or `[Theory]` test method outside LightBDD `[Scenario]` methods MUST mark its phases with `// Arrange`, `// Act`, and `// Assert` comments in ascending order.

**Rationale:** The three comments let a reader see the setup, the one proved act, and the checks in order, without reading each line to tell them apart. An assertion placed in setup or a second act placed after the first breaks that reading order, and the phase boundary is where the analyzer and the reader both look.

**Example:** In Claimwick, an approval test marks `// Arrange` before it builds the pending expense, `// Act` before it sends the approve command, and `// Assert` before it checks the approved result and the staged payout events. The same three marks wrap the `Given`, `When`, and `Then` calls of a `ScenarioRunner` test.

**Checked by:** `dotnet build` reports `LS4010` when a non-generated `[Fact]` or `[Theory]` test method omits or reorders `// Arrange`, `// Act`, or `// Assert`.

### Use One Pinned Testing Library Stack

**ID:** `litespec/packs/dotnet/testing#use-one-pinned-testing-library-stack`

**Strength:** required

**Statement:** Every .NET test project MUST use the manifest-pinned testing stack centered on `xunit.v3`, `AwesomeAssertions`, `FakeTimeProvider`, and deterministic outbox draining, without `FluentAssertions`, `Shouldly`, `Verify`, `AutoFixture`, `Bogus`, or `Respawn`.

**Rationale:** One pinned stack gives every project one host, one assertion dialect, and one clock, so a test written in one project reads the same in each other project. The excluded libraries weaken that result in different ways: a second dialect splits the reading style, snapshot approval accepts output as its own oracle, random generators vary between runs, and a shared database reset serializes the suite.

**Example:** In Claimwick, the test projects reference `AwesomeAssertions` for assertions and the durable messaging test packages for drains, with `FakeTimeProvider` advancing retry waits by hand. Adding a second assertion library for one test class splits the dialect, so the project keeps the one pinned set.

**Reviewed for:** Do every test `.csproj` file and `Directory.Packages.props` reference only the pinned testing libraries (`xunit.v3`, `AwesomeAssertions`, `Microsoft.Extensions.TimeProvider.Testing`, and documented optional packages) with zero references to rejected assertion, snapshot, random-data, or database-reset libraries? Inspect `Directory.Packages.props` and `apps/api/tests/**/*.csproj`.

## Conventions

### Split Domain Tests by Module at Large Size

**ID:** `litespec/packs/dotnet/testing#split-domain-tests-by-module-at-large-size`

**Strength:** default

**Default:** Split Domain tests at `size: large` into one `{Product}.{Module}.Domain.Tests` project per declared module beside `{Product}.Kernel.Domain.Tests` and any `{Product}.{Rulebook}.Domain.Tests` project, while keeping `{Product}.Application.Tests` and `{Product}.WebApi.Tests` as single composed-host assemblies until integration scale warrants `{Product}.Application.TestKit`.

**Replacement:** A consumer can replace this default with an explicit local convention.

**Rationale:** A per-module Domain project keeps the compile and the failure for one module apart from each other module, and a reader finds that module's Domain tests in one assembly. Integration and HTTP Contract tests compose the whole host, so they stay single projects until their own file count or compile time warrants the test kit split.

**Example:** In a large library product solution, each module carries its own Domain test project beside the Kernel Domain tests, while checkout integration tests stay in the one Application test project that composes the lending and catalog modules into a host.

**Reviewed for:** Does a `size: large` solution split Domain tests into per-module test projects beside `Kernel` and any rulebook test project, or record a local convention? Inspect `apps/api/tests/` and the solution file.

### Name Scenario Methods from Scenario Slugs

**ID:** `litespec/packs/dotnet/testing#name-scenario-methods-from-scenario-slugs`

**Strength:** default

**Default:** Name every test method proving `scenario/<home>.<slug>` in PascalCase directly from `<slug>` without repeating the enclosing class's use-case or aggregate name, and name non-scenario tests `{Subject}_{Condition}_{ExpectedOutcome}`.

**Replacement:** A consumer can replace this default with an explicit local convention.

**Rationale:** The class already states the use case or aggregate, so a method name taken from the scenario slug alone states the condition and outcome with no repeated words. A reader who follows the `proves` mark from a scenario record lands on a method whose name restates that scenario, and a non-scenario name states its subject, condition, and outcome in one pattern.

**Example:** A test proving `scenario/cancel-order.canceling-twice-is-refused` from its enclosing feature class is named `CancelingTwiceIsRefused`, with no repetition of the class name. In Claimwick, a plain approval test follows the non-scenario pattern as `ApproveExpense_PendingExpense_ReturnsApprovedResult`.

**Reviewed for:** Do scenario test methods derive their PascalCase names from their `<proves>` scenario slug without repeating the enclosing class name? Inspect test methods carrying `<proves>` marks in `apps/api/tests/`.
