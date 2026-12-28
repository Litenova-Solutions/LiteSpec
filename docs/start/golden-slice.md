# Golden Slice

This walkthrough traces one Claimwick use case, `SubmitExpenseClaim`, from its YAML contract to its Domain aggregate, thin Application handler, LitePersist document map, vertical-slice Minimal API endpoint, LiteVerify suite, and Svelte 5 screen.

## 1. Declare the Behavior Record

Every use case lives in `.litespec/behavior/modules/<module>/<plural>/<use-case>.yaml`. For Claimwick `Spending`, `submit-expense-claim.yaml` defines inputs, access grant, outcomes, refusal codes, and scenarios:

```yaml
type: use-case
id: use-case/spending.submit-expense-claim
title: Submit Expense Claim
summary: >-
  Submits a drafted expense claim for manager approval and requires a receipt
  when the total exceeds EUR 25.
kind: command
access:
  grant: permission
  permission: permission/spending.submit-claim
  tenant: own
results:
- id: result/submit-expense-claim.submitted
  title: Submitted
  outcome: success
  meaning: The claim moves to submitted state and records the submission timestamp.
- id: result/submit-expense-claim.receipt-missing
  title: Receipt Missing
  outcome: refusal
  meaning: Claims above EUR 25 require an attached receipt reference.
```

Run `litespec sync` to format the record at 88 columns and regenerate the deterministic refusal and permission constants.

## 2. Model the Domain Aggregate

In `apps/api/Modules/Spending/Claimwick.Spending/Domain/ExpenseClaims/`, place the aggregate root (`ExpenseClaim.cs`), its repository interface (`IExpenseClaimRepository.cs`), sealed lifecycle states in `States/`, immutable domain events in `Events/`, sealed domain exceptions in `Exceptions/`, and supporting value objects beside the root.

```csharp
internal sealed class ExpenseClaim : AggregateRoot<ExpenseClaimId>
{
    public ExpenseClaimState State { get; private set; }

    public void Submit(decimal receiptThresholdEur, DateTimeOffset submittedAt)
    {
        if (State is not ExpenseClaimDraftState)
        {
            throw new ExpenseClaimNotDraftDomainException(Id);
        }

        if (Amount.Value > receiptThresholdEur && Receipt is ReceiptReferenceAbsent)
        {
            throw new ExpenseClaimReceiptMissingDomainException(Id);
        }

        State = new ExpenseClaimSubmittedState(submittedAt);
        Raise(new ExpenseClaimSubmittedDomainEvent { ClaimId = Id, SubmittedAt = submittedAt });
    }
}
```

Roslyn rules `LS1001` through `LS1028` verify purity, private value object constructors, sealed states, typed IDs, and deterministic inputs on every build.

## 3. Write the Thin Application Slice

Place the command, result, validator, and handler together in `Application/ExpenseClaims/SubmitExpenseClaim/`:

```csharp
internal sealed class SubmitExpenseClaimCommandHandler
    : ICommandHandler<SubmitExpenseClaimCommand, SubmitExpenseClaimCommandResult>
{
    private readonly IExpenseClaimRepository _claims;
    private readonly IOptions<SpendingOptions> _options;
    private readonly TimeProvider _clock;

    public SubmitExpenseClaimCommandHandler(
        IExpenseClaimRepository claims,
        IOptions<SpendingOptions> options,
        TimeProvider clock)
    {
        _claims = claims;
        _options = options;
        _clock = clock;
    }

    public async Task<SubmitExpenseClaimCommandResult> HandleAsync(
        SubmitExpenseClaimCommand command,
        CancellationToken cancellationToken = default)
    {
        var claim = await _claims.GetByIdAsync(command.ClaimId, cancellationToken);
        claim.Submit(_options.Value.ReceiptThresholdEur, _clock.GetUtcNow());
        await _claims.StoreAsync(claim, cancellationToken);
        return new SubmitExpenseClaimCommandResult(claim.Id);
    }
}
```

Rules `LS2100`, `LS2062`, and `LS2012` keep handlers thin, free of manual commits, and free of ad-hoc authorization logic.

## 4. Persist with LitePersist

Co-locate `ExpenseClaimDocumentMap` (`IDocumentMap<ExpenseClaim>`) and `ExpenseClaimRepository` inside `Infrastructure/Persistence/ExpenseClaims/`. `LitePersist.SourceGen` generates zero-reflection JSON codecs at compile time and keeps optimistic concurrency enabled (`LS2066`).

## 5. Expose the Minimal API Endpoint

Place `SubmitExpenseClaimEndpoint`, `SubmitExpenseClaimRequest`, and `SubmitExpenseClaimResponse` in `WebApi/ExpenseClaims/SubmitExpenseClaim/`. Dispatch through `LiteBus.Extensions.AspNetCore` (`TrySendAsync` and `ToHttpResult`), returning dedicated transport records rather than internal `CommandResult` types.

## 6. Prove With LiteVerify and Bind the Svelte Screen

Add the four proof planes inside `Claimwick.Spending.Verification/`: a Z3 `[Theorem]` in `Theorems/`, a paired 200-case PCG64 `[Property]` over real `ExpenseClaim` and `Money` in `Properties/`, a real-aggregate `StateMachine<TState>` `[Simulation]` in `Simulations/`, and observable refusal and `Verify.RaceAsync` boundary proofs in `Contracts/` (plus `PostgresTemplate<TState>` savepoint/clone and HTTP wire slices for PostgreSQL-backed modules). Run the suite with `--report-json TestResults/spending.liteverify.json`, regenerate the OpenAPI TypeScript client for `apps/web/`, compose the screen route using UI Registry blocks and TanStack Query mutations, and run `litespec check` plus `litespec verify` to confirm the complete slice passes green.
