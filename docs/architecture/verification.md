# Verification

LiteSpec uses `LiteVerify` (`LiteVerify`, `LiteVerify.Abstractions`, `LiteVerify.Harnesses.LiteBus`, `LiteVerify.Fixtures.PostgreSql`, `LiteVerify.Theorems.Z3`, `LiteVerify.SourceGen`, `LiteVerify.TestingPlatform`) for every backend verification suite, co-located directly beside each module. Verification follows a Contract-to-Primitive Proof Model where every `.litespec/` record requires the proof primitive capable of falsifying violations of that contract rather than mocked unit tests or manual example tables.

## Co-Located Verification Projects

Place each module's verification project directly under `apps/api/Modules/<Module>/` and organize it by proof plane:

```text
apps/api/Modules/Ordering/
  Storefront.Ordering.Contracts/
  Storefront.Ordering/
  Storefront.Ordering.Verification/
    Storefront.Ordering.Verification.csproj
    Program.cs
    Theorems/
      OrderMathTheorems.cs
    Properties/
      OrderMathProperties.cs
    Simulations/
      OrderLifecycleSimulation.cs
    Domain/
      OrderBoundaryVerification.cs
```

Any assembly ending in `.Verification` classifies natively as the `Test` architecture layer in `LiteSpec.Analyzers` and `litespec check`. Keep one verification executable per module rather than separate unit, integration, and acceptance test projects.

## Contract-to-Primitive Proof Model

Each contract kind maps directly to the LiteVerify primitive required to prove it.

| Specification Contract | Required Primitive | Rejection Rule |
|:---|:---|:---|
| `rule` (`kind: calculation`) | Z3 `[Theorem]` + paired real-code `[Property(Cases >= 100)]` | `calculation-proof-weak`, `LS4003` |
| `rule` (`kind: invariant`) + stateful `aggregate` | `[Property]` or `[Simulation]` (`StateMachine<TState>`) over real Domain types | `invariant-proof-example-only`, `LS4003` |
| `rule` (`kind: atomicity` or `reservation`), `scenario.competesWith` | `[Test]` on `IsolationMode.ClonedDatabase` + `Verify.RaceAsync` | `concurrency-proof-sequential` |
| `reaction`, `job`, `process` | `[Simulation]` or `[Test]` with `OutboxDriver` / `RecurringJobDriver` + `SimulatedClock` | `proves-unreached`, `LS4004` |
| `use-case` refusals, queries, persistence codecs | `[Test]` on `PostgresTemplate<TState>` (`IsolationMode.Savepoint`) | `LS4002`, `LS4005` |
| HTTP / Webhook / UI boundary | Thin HTTP wire `[Test]` + Playwright route and accessibility checks | `LS4007`, `proof-missing` |

## Four Proof Planes in One Suite

1. **Formal Theorems Paired With Real-Code Properties (`Theorems/` and `Properties/`):** Use `[Theorem]` with `SmtSolver` to prove arithmetic, tax, threshold, and cap equations over all integer minor units without hand-maintained YAML `examples:` tables. Pair every theorem with a PCG64 `[Property(Cases >= 100)]` executing the real production Domain type (`Money`, `Order`, `OrderTotals`) so implementation drift cannot hide behind an uncoupled formula.
2. **Real-Aggregate Deterministic Simulations (`Simulations/`):** Run `StateMachine<TState>` (`[Simulation]`) directly over real production aggregates and `SimulatedClock` across hundreds of seeded universes. When an invariant fails, LiteVerify's delta-debugging shrinker reduces multi-hundred-step traces to the minimal causal sequence and prints a deterministic replay `--seed`.
3. **Pre-Baked PostgreSQL 18 Savepoints and Concurrency Races (`Harness/` and `Contracts/`):** Provision PostgreSQL 18 once per suite inside a `PostgresTemplate<TState>` subclass and seed canonical baseline rows in `SeedTemplateAsync`. Run single-connection refusal, query, and LitePersist codec proofs under `IsolationMode.Savepoint` (1 to 5 ms per test). Run true multi-connection races (`atomicity`, `reservation`, `competesWith`) under `IsolationMode.ClonedDatabase` with `Verify.RaceAsync`. Drive async reactions and scheduled jobs deterministically with `OutboxDriver` and `RecurringJobDriver`.
4. **Thin HTTP Wire and Rendered UI Boundaries (`WebApi/` and Playwright):** Reserve HTTP tests for wire contracts (`401`/`403` auth, `Idempotency-Key`, RFC 9457 ProblemDetails refusal codes, streaming, seek pagination, HMAC webhooks) and run Playwright with axe-core for rendered UI routes.

## Disjoint Compile-Time Analyzers (`LV1xxx` vs `LS4xxx`)

Compile-time verification enforcement is partitioned cleanly between `LiteVerify.SourceGen` and `LiteSpec.Analyzers` with zero overlap:

- **`LiteVerify.SourceGen` (`LV1001`-`LV1004`):** Generic framework integrity, rejecting nondeterministic calls inside `[Simulation]` (`LV1001`), verification methods with no `Expect`, `SmtSolver`, `StateMachine.RunAsync`, or `OutboxDriver` assertion (`LV1002`), missing production references when enabled (`LV1003`), and tautological expectations (`LV1004`).
- **`LiteSpec.Analyzers` (`LS4001`-`LS4007`):** LiteSpec architectural proof discipline across `*.Verification`, enforcing real LiteVerify assertions (`LS4001`), banning mocking frameworks (`Moq`, `NSubstitute`, `FakeItEasy`) and hand-rolled `InMemory*`/`Fake*` repositories (`LS4002`), banning shadow-model simulations and unpaired orphan theorems (`LS4003`), banning wall-clock time, sleeps, and `Random.Shared` (`LS4004`), banning ad-hoc Testcontainers outside `PostgresTemplate<TState>` (`LS4005`), and rejecting negated refusal assertions (`LS4007`).

## Structured JSON Reports and `litespec check`

Pass `--report-json <path>` to any `*.Verification` executable to emit a zero-reflection NativeAOT JSON report capturing outcomes (`Passed`, `Failed`, `Skipped`, `Falsified`, `Refuted`), primitive kinds, fixture isolation modes, run counts, seeds, and shrink traces:

```bash
dotnet run --project apps/api/Modules/Ordering/Storefront.Ordering.Verification -- --report-json TestResults/ordering.liteverify.json --output Detailed
```

`litespec check` reads `*.liteverify.json` from `paths.testResults` and `.litespec/verify/` first (falling back to TRX for legacy runs and JUnit XML for Playwright), confirms every `/// <proves>` claim against the real proof primitive, and flags weak proofs (`calculation-proof-weak`, `concurrency-proof-sequential`, `invariant-proof-example-only`, `proof-missing`, `proof-stale`).
