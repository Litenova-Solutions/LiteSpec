# .NET Testing

**Stack:** dotnet
**Concern:** tests

This page states how a .NET 11 backend verifies its modules with `LiteVerify` and PostgreSQL Testcontainers. It is for developers who write co-located verification suites covering Domain invariants, LitePersist persistence maps, and Minimal API endpoints.

## Concepts

### Co-Located Verification Suites

Each module pairs its implementation and contracts projects with a co-located `{Product}.{Module}.Verification` console test project next to the module:

```text
apps/api/Modules/Spending/
  Claimwick.Spending/
  Claimwick.Spending.Contracts/
  Claimwick.Spending.Verification/
    Program.cs
    Expenses/
      ExpenseDomainTests.cs
      ExpenseEndpointTests.cs
```

Verification suites run on `LiteVerify` using `[Test]` methods and fluent `Expect.That(...)` assertions. Integration and endpoint tests run against real PostgreSQL databases via `Testcontainers.PostgreSql` with background outbox polling disabled and deterministic draining so tests assert settled state without `Task.Delay` loops or mocking frameworks.

### Test Analyzers LS4001 and LS4007

The analyzer package enforces two test-quality rules at error severity under `litespec/quality/testing#prove-each-scenario-through-the-public-boundary`:

| Rule | Reports |
|:---|:---|
| `LS4001` | A test method with no real assertion, including empty helpers or literal tautologies |
| `LS4007` | A tautological assertion or a refusal code asserted only by negation |

## Standards

### Use One Pinned Testing Library Stack

**ID:** `litespec/packs/dotnet/testing#use-one-pinned-testing-library-stack`

**Strength:** required

**Statement:** Every .NET module verification project MUST run `LiteVerify` with `Expect.That(...)` assertions, real PostgreSQL via `Testcontainers.PostgreSql` for persistence and HTTP suites, and hand-written port stubs for external systems, without mocking frameworks or competing assertion libraries.

**Rationale:** One verification stack keeps every module suite readable, deterministic, and fast to run directly with `dotnet run`. Hand-written stubs restrict test doubles strictly to external ports instead of mocking own repositories or handlers.

**Example:** `Claimwick.Spending.Verification` runs `LiteVerify` `[Test]` suites directly against PostgreSQL Testcontainers, exercising Domain factories, `ExpenseDocumentMap` persistence round-trips, and Minimal API endpoints end to end.

**Checked by:** `dotnet build` reports `LS4001` for assertion-free tests and `LS4007` for tautological assertions.

## Conventions

None.
