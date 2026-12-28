# Verification

LiteSpec uses LiteVerify (`LiteVerify`, `LiteVerify.Abstractions`, `LiteVerify.LiteBus`, `LiteVerify.Z3`, `LiteVerify.SourceGen`, `LiteVerify.TestingPlatform`) for every backend verification suite, co-located directly beside each module.

## Co-Located Verification Projects

Place each module's verification project directly under `apps/api/Modules/<Module>/`:

```text
apps/api/Modules/Spending/
  Claimwick.Spending.Contracts/
  Claimwick.Spending/
  Claimwick.Spending.Verification/
    Claimwick.Spending.Verification.csproj
    Program.cs
    ExpenseClaims/
      ExpenseClaimDomainVerification.cs
      ExpenseClaimTheoremVerification.cs
      ExpenseClaimLifecycleVerification.cs
      ExpenseClaimHttpVerification.cs
```

Any assembly ending in `.Verification` classifies natively as the `Test` architecture layer in `LiteSpec.Analyzers` and `litespec check`.

## Proof Planes in One Suite

A single `*.Verification` executable proves all four verification planes cleanly with zero reflection-heavy test framework overhead:

1. **Deterministic Unit and Example Proofs (`[Test]`, `[Case]`):** Verify aggregate transitions, value object boundaries, and domain refusal codes directly through `Expect.That(...)`.
2. **PCG64 Property and State-Machine Proofs (`[Property]`, `[Simulation]`):** Fuzz domain invariants and aggregate state transitions deterministically with reproducible seeds.
3. **Z3 Formal Theorems (`[Theorem]` + `SmtSolver`):** Prove arithmetic, tax, allocation, and state invariants exhaustively across all inputs with `LiteVerify.Z3`.
4. **Real PostgreSQL 18 and ASP.NET Core HTTP Lifecycle Proofs:** Boot the real module through `LitePersist.Testing.PostgreSql` and `LiteBus` against PostgreSQL 18 and execute full HTTP vertical slices through `WebApplicationFactory`.

## Test Quality Analyzers and CLI Proof Checks

- **Real assertions only:** `LS4001` rejects any `[Test]`, `[Case]`, `[Property]`, `[Simulation]`, or `[Theorem]` method containing no assertion (`Expect.That`, `SmtSolver`, `StateMachine`, or `OutboxDriver`).
- **No tautologies or negated refusals:** `LS4007` rejects constant tautologies and negated refusal comparisons; assert concrete outputs and positive refusal codes.
- **Scenario traceability:** Mark proving methods with `/// <proves>scenario/...</proves>` (or `[Proves("scenario/...")]`) so `litespec check` confirms every declared scenario has a real passing proof (`proof-missing`, `proof-stale`).
- **Running verification:** Run `litespec verify` across the workspace, or run one module directly with `dotnet run --project apps/api/Modules/Spending/Claimwick.Spending.Verification -- --output Detailed`.
