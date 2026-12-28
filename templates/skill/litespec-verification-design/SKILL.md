---
name: litespec-verification-design
description: Design and author a LiteVerify verification suite for a LiteSpec .NET module using the Contract-to-Primitive Proof Model (Z3 theorems, paired PCG64 properties, real-aggregate state-machine simulations, pre-baked PostgresTemplate savepoints, cloned-database concurrency races, OutboxDriver, and thin HTTP wire proofs). Load before adding or restructuring *.Verification code.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# Verification Design Skill

This skill governs every `<Product>.<Module>.Verification` project in a LiteSpec .NET backend. LiteSpec does not treat `LiteVerify` as a faster xUnit runner for mocked unit tests; every `.litespec/` contract selects the verification primitive capable of falsifying violations of that contract.

## Contract-to-Primitive Matrix

Choose the verification primitive from the contract kind before writing code.

| Specification Contract | Required Primitive | Enforcement |
|:---|:---|:---|
| `rule` (`kind: calculation`) | Z3 `[Theorem]` + paired real-code `[Property(Cases >= 100)]` | `calculation-proof-weak`, `LS4003` |
| `rule` (`kind: invariant`) + stateful `aggregate` | `[Property]` or `[Simulation]` (`StateMachine<TState>`) over real Domain types | `invariant-proof-example-only`, `LS4003` |
| `rule` (`kind: atomicity` or `reservation`), `scenario.competesWith` | `[Test]` with `IsolationMode.ClonedDatabase` + `Verify.RaceAsync` | `concurrency-proof-sequential` |
| `reaction`, `job`, `process` | `[Simulation]` or `[Test]` with `OutboxDriver` / `RecurringJobDriver` + `SimulatedClock` | `proves-unreached`, `LS4004` |
| `use-case` refusals, queries, LitePersist codecs | `[Test]` on `PostgresTemplate<TState>` (`IsolationMode.Savepoint`) | `LS4002`, `LS4005` |
| HTTP / Webhook / UI boundary | Thin HTTP wire `[Test]` + Playwright route and accessibility checks | `LS4007`, `proof-missing` |

## Canonical Directory Layout

Place every proof plane inside one co-located executable beside the module under `apps/api/Modules/<Module>/<Product>.<Module>.Verification/`:

```text
apps/api/Modules/Spending/Claimwick.Spending.Verification/
  Claimwick.Spending.Verification.csproj
  Program.cs
  Theorems/          # Z3 [Theorem] arithmetic, VAT, threshold, and cap proofs
  Properties/        # PCG64 [Property(Cases >= 100)] proofs executing real Domain types
  Simulations/       # [Simulation] StateMachine<TState> lifecycles over real Domain aggregates
  Harness/           # Shared PostgresTemplate<TState> seeding one baseline once per run
  Contracts/         # Savepoint refusal/query/codec proofs + ClonedDatabase Verify.RaceAsync races
  WebApi/            # Thin HTTP wire proofs (auth, Idempotency-Key, ProblemDetails, webhooks)
```

## Plane 1: Formal Z3 `[Theorem]` Paired With Real-Code `[Property]`

Use `[Theorem]` with `SmtSolver` to prove arithmetic, tax, threshold, and allocation equations across all integer minor units without hand-maintained YAML `examples:` tables. Pair every theorem with a `[Property(Cases = 200)]` test executing the real production Domain type (`Money`, `ExpenseClaim`, `VatPolicy`) so code drift cannot hide behind an uncoupled formula (`LS4003`).

```csharp
/// <proves>rule/expense-claim.receipt-required-above-threshold</proves>
[Theorem]
public void ReceiptThreshold_MatchesStrictInequality(SmtSolver solver)
{
    var amountCents = solver.Variable("amount_cents");
    var thresholdCents = solver.Variable("threshold_cents");
    var hasReceipt = solver.Variable("has_receipt");

    solver.Assume(amountCents >= 1 & thresholdCents >= 0);
    solver.Assume(hasReceipt.Eq(0) | hasReceipt.Eq(1));

    var allowed = (amountCents <= thresholdCents) | hasReceipt.Eq(1);
    var refused = (amountCents > thresholdCents) & hasReceipt.Eq(0);
    solver.Prove((allowed & !refused) | (!allowed & refused));
}

/// <proves>rule/expense-claim.receipt-required-above-threshold</proves>
[Property(Cases = 200)]
public void ReceiptThreshold_RealAggregateMatchesTheorem(PropertyContext property)
{
    var cents = property.Random.NextInt(1, 50_000);
    var hasReceipt = property.Random.NextBool(0.5);
    var claim = ExpenseClaim.Draft(
        ExpenseClaimId.New(),
        ExpenseClaimTitle.Create("Property check"),
        Money.Create(cents / 100m, Currency.Euro),
        hasReceipt ? ExpenseClaimReceipt.Attached("rcpt-001") : ExpenseClaimReceipt.Absent(),
        FixedUtcNow);

    if (cents > 2500 && !hasReceipt)
    {
        var ex = Expect.Throws<ExpenseClaimReceiptRequiredDomainException>(
            () => claim.Submit(Money.Create(25m, Currency.Euro), FixedUtcNow));
        Expect.That(ex.Code).IsEqualTo(SpendingRefusalCodes.ClaimReceiptRequired);
    }
    else
    {
        claim.Submit(Money.Create(25m, Currency.Euro), FixedUtcNow);
        Expect.That(claim.State is ExpenseClaimSubmittedState).IsTrue();
    }
}
```

## Plane 2: Real-Aggregate Deterministic `[Simulation]`

Drive `StateMachine<TState>` directly over real production aggregates (`ExpenseClaim`, `Plan`, `Subscription`, `Invoice`, `CreditNote`) and `sim.Clock`, never over private test-local shadow records (`LS4003`). Check universal invariants after every step; when any step fails, LiteVerify's delta-debugging shrinker reduces hundreds of steps to the minimal causal sequence and prints the exact replay `--seed`.

```csharp
/// <proves>rule/expense-claim.claim-state-transition-invalid</proves>
[Simulation(Runs = 100, MaxSteps = 120)]
public ValueTask Lifecycle_NeverRegressesOrReapproves(SimulationContext sim, CancellationToken ct)
{
    var machine = new StateMachine<ClaimUniverse>(
        createInitialState: static () => new ClaimUniverse(),
        actions:
        [
            new StateAction<ClaimUniverse>("draft", static (u, s, _) => u.Draft(s)),
            new StateAction<ClaimUniverse>("submit", static (u, s, _) => u.Submit(s)),
            new StateAction<ClaimUniverse>("approve", static (u, s, _) => u.Approve(s)),
        ],
        invariants:
        [
            new StateInvariant<ClaimUniverse>("monotonic-events", static u => u.AssertInvariants()),
        ]);

    return machine.RunAsync(sim, ct);
}
```

## Plane 3: Pre-Baked `PostgresTemplate<TState>` Savepoints and True Concurrency Races

Provision PostgreSQL 18 once per suite through a `PostgresTemplate<TState>` subclass (`LS4005`) and seed canonical baseline rows inside `SeedTemplateAsync`.

- **Single-connection contracts (`IsolationMode.Savepoint`, 1 to 5 ms):** Use `[UseFixture<SpendingTemplate>(Isolation = IsolationMode.Savepoint)]` for use-case refusals, query projections, and LitePersist round-trip codec checks. Each test runs inside a savepoint and rolls back cleanly without cloning or truncating tables.
- **Multi-connection concurrency races (`IsolationMode.ClonedDatabase` + `Verify.RaceAsync`):** Any `rule` of `kind: atomicity` or `reservation` and any `scenario` with `competesWith` must use `[UseFixture<SpendingTemplate>(Isolation = IsolationMode.ClonedDatabase)]` and release competing database connections simultaneously through `Verify.RaceAsync` (`concurrency-proof-sequential`).
- **Async messaging and scheduled jobs:** Drive reactions, retries, duplicate delivery, and dead letters deterministically with `OutboxDriver` (`DrainToSettledAsync`, `DeliverOneHopAsync`, `RequeueDeadLetterAsync`, `AssertNoDeadLettersAsync`), `RecurringJobDriver`, and `SimulatedClock` (`sim.Clock.Advance`). Never call `DateTime.UtcNow`, `DateTimeOffset.UtcNow`, `Task.Delay`, `Thread.Sleep`, or `Random.Shared` (`LS4004`).

## Plane 4: Thin HTTP Wire and Structured JSON Reporting

Keep `WebApi/` verification focused strictly on HTTP wire concerns: `401`/`403` authentication and authorization, `Idempotency-Key` headers, RFC 9457 ProblemDetails refusal codes (asserted positively, never negated via `LS4007`), streaming endpoints, seek pagination, and HMAC webhook signature and replay checks. Do not re-test domain math or aggregate state machines through slow HTTP chains when Theorems, Properties, and Simulations already prove them.

Emit a structured report during CI or local verification so `litespec check` reads exact outcomes, primitive kinds, isolation modes, and shrink counts directly:

```bash
dotnet run --project apps/api/Modules/Spending/Claimwick.Spending.Verification -- --report-json TestResults/spending.liteverify.json --output Detailed
```

## Refuse Five Shortcuts

Do not mock repositories, handlers, sessions, or gateways with `Moq`, `NSubstitute`, `FakeItEasy`, or hand-rolled `InMemory*` / `Fake*` classes (`LS4002`). Execute real Domain aggregates in memory and real LitePersist repositories against `PostgresTemplate<TState>`.

Do not simulate private test-local shadow records instead of real production aggregates (`LS4003`). Every `[Simulation]` and `[Property]` must execute production types from the module assembly.

Do not write standalone `[Theorem]` methods without companion `[Property]` methods over real production code (`LS4003`). An SMT formula proves math; the paired property proves your C# implementation obeys that math.

Do not instantiate `PostgreSqlBuilder` or `ContainerBuilder` inside test classes (`LS4005`). Centralize container startup and baseline seeding inside one `PostgresTemplate<TState>` fixture.

Do not verify `atomicity`, `reservation`, or `competesWith` contracts with sequential calls or assert refusals with negated checks like `IsNotEqualTo` (`concurrency-proof-sequential`, `LS4007`). Release competing transactions through `Verify.RaceAsync` on `IsolationMode.ClonedDatabase` and assert exact expected refusal codes positively.
