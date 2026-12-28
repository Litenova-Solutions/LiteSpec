using LiteVerify.Abstractions.Attributes;
using LiteVerify.Abstractions.Determinism;
using LiteVerify.Simulation;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Spending.Contracts;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.States;

namespace __NAMESPACE__.Spending.Verification.Simulations;

/// <summary>
///     Deterministic state-machine simulation driving real <see cref="ExpenseClaim" /> aggregates across
///     valid and adversarial transition sequences with <c>SimulatedClock</c>.
/// </summary>
[Tag("spending")]
[Tag("simulation")]
public sealed class ExpenseClaimLifecycleSimulation
{
    /// <summary>
    ///     Proves that no sequence of valid or adversarial draft, submit, and approve calls ever regresses
    ///     lifecycle state, skips submission, or permits re-approval.
    /// </summary>
    /// <proves>rule/expense-claim.claim-state-transition-invalid</proves>
    [Simulation(Runs = 100, MaxSteps = 120)]
    public ValueTask Lifecycle_NeverRegressesOrViolatesStateGuards(
        SimulationContext sim,
        CancellationToken cancellationToken)
    {
        var threshold = Money.Create(25m, Currency.Euro);

        var machine = new StateMachine<ExpenseClaimUniverse>(
            createInitialState: () => new ExpenseClaimUniverse(threshold),
            actions:
            [
                new StateAction<ExpenseClaimUniverse>("draft", static (u, s, _) => u.Draft(s)),
                new StateAction<ExpenseClaimUniverse>("submit-random", static (u, s, _) => u.SubmitRandom(s)),
                new StateAction<ExpenseClaimUniverse>("approve-random", static (u, s, _) => u.ApproveRandom(s)),
                new StateAction<ExpenseClaimUniverse>("advance-clock", static (_, s, _) =>
                {
                    s.Clock.Advance(TimeSpan.FromMinutes(s.Random.NextInt(1, 180)));
                    return ValueTask.CompletedTask;
                }),
            ],
            invariants:
            [
                new StateInvariant<ExpenseClaimUniverse>("monotonic-states-and-events", static u => u.AssertInvariants()),
            ]);

        return machine.RunAsync(sim, cancellationToken);
    }

    private sealed class ExpenseClaimUniverse
    {
        private readonly Money _threshold;
        private readonly List<(ExpenseClaim Claim, int HighWaterStage)> _claims = [];

        public ExpenseClaimUniverse(Money threshold)
        {
            _threshold = threshold;
        }

        public ValueTask Draft(SimulationContext sim)
        {
            if (_claims.Count >= 16)
            {
                return ValueTask.CompletedTask;
            }

            var cents = sim.Random.NextInt(100, 10_000);
            var hasReceipt = sim.Random.NextBool(0.6);
            var claim = ExpenseClaim.Draft(
                ExpenseClaimId.New(),
                ExpenseClaimTitle.Create($"Claim {_claims.Count + 1}"),
                Money.Create(cents / 100m, Currency.Euro),
                hasReceipt ? ExpenseClaimReceipt.Attached($"rcpt-{_claims.Count + 1}") : ExpenseClaimReceipt.Absent(),
                sim.Clock.GetUtcNow());

            _claims.Add((claim, 0));
            return ValueTask.CompletedTask;
        }

        public ValueTask SubmitRandom(SimulationContext sim)
        {
            if (_claims.Count == 0)
            {
                return ValueTask.CompletedTask;
            }

            var index = sim.Random.NextInt(0, _claims.Count);
            var (claim, _) = _claims[index];

            if (claim.State is not ExpenseClaimDraftState)
            {
                var ex = Expect.Throws<ExpenseClaimStateTransitionInvalidDomainException>(
                    () => claim.Submit(_threshold, sim.Clock.GetUtcNow()));
                Expect.That(ex.Code).IsEqualTo(SpendingRefusalCodes.ClaimStateTransitionInvalid);
                return ValueTask.CompletedTask;
            }

            if (claim.Amount > _threshold && claim.Receipt is ExpenseClaimReceiptAbsent)
            {
                var ex = Expect.Throws<ExpenseClaimReceiptRequiredDomainException>(
                    () => claim.Submit(_threshold, sim.Clock.GetUtcNow()));
                Expect.That(ex.Code).IsEqualTo(SpendingRefusalCodes.ClaimReceiptRequired);
                return ValueTask.CompletedTask;
            }

            claim.Submit(_threshold, sim.Clock.GetUtcNow());
            _claims[index] = (claim, 1);
            return ValueTask.CompletedTask;
        }

        public ValueTask ApproveRandom(SimulationContext sim)
        {
            if (_claims.Count == 0)
            {
                return ValueTask.CompletedTask;
            }

            var index = sim.Random.NextInt(0, _claims.Count);
            var (claim, _) = _claims[index];

            if (claim.State is not ExpenseClaimSubmittedState)
            {
                var ex = Expect.Throws<ExpenseClaimStateTransitionInvalidDomainException>(
                    () => claim.Approve(sim.Clock.GetUtcNow()));
                Expect.That(ex.Code).IsEqualTo(SpendingRefusalCodes.ClaimStateTransitionInvalid);
                return ValueTask.CompletedTask;
            }

            claim.Approve(sim.Clock.GetUtcNow());
            _claims[index] = (claim, 2);
            return ValueTask.CompletedTask;
        }

        public void AssertInvariants()
        {
            foreach (var (claim, highWaterStage) in _claims)
            {
                var stage = claim.State switch
                {
                    ExpenseClaimDraftState => 0,
                    ExpenseClaimSubmittedState => 1,
                    ExpenseClaimApprovedState => 2,
                    _ => -1,
                };

                Expect.That(stage).IsAtLeast(highWaterStage);
                Expect.That(claim.Amount.IsPositive()).IsTrue();
                Expect.That(claim.DomainEvents.Count).IsEqualTo(stage + 1);
            }
        }
    }
}
