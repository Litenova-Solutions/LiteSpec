namespace LiteSpec.Maintain.Rules;

/// <summary>
///     Curated compact before/after C# snippets attached to key Roslyn rules in
///     <c>RoslynRuleCatalog.generated.cs</c> and <c>docs/reference/rules.json</c>.
/// </summary>
internal static class RuleExamples
{
    /// <summary>One invalid/valid example pair for a rule.</summary>
    /// <param name="Invalid">Compact code that violates the rule.</param>
    /// <param name="Valid">Compact code that satisfies the rule.</param>
    internal sealed record Pair(string Invalid, string Valid);

    /// <summary>Curated Claimwick examples keyed by Roslyn rule ID.</summary>
    private static readonly Dictionary<string, Pair> ById = new(StringComparer.Ordinal)
    {
        ["LS1002"] = new(
            """
            public enum ClaimStatus { Draft, Submitted, Approved }
            """,
            """
            internal abstract record ClaimState : IDomainState
            {
                public abstract string Code { get; }
            }

            internal sealed record ClaimDraftState : ClaimState
            {
                public override string Code => "draft";
            }
            """),
        ["LS1008"] = new(
            """
            internal sealed record ExpenseAmount { public double Total { get; init; } }
            """,
            """
            internal sealed record ExpenseAmount : IValueObject
            {
                private ExpenseAmount(decimal value) { Value = value; }
                public decimal Value { get; }
                public static ExpenseAmount Create(decimal value) => new(value);
            }
            """),
        ["LS1009"] = new(
            """
            public void Submit() => SubmittedAt = DateTimeOffset.UtcNow;
            """,
            """
            public void Submit(DateTimeOffset submittedAt) => SubmittedAt = submittedAt;
            """),
        ["LS1012"] = new(
            """
            public record struct ClaimId(Guid Value);
            """,
            """
            public readonly record struct ClaimId : ITypedId, IParsable<ClaimId>
            {
                private ClaimId(Guid value) { Value = value; }
                public Guid Value { get; }
                public static ClaimId New() => new(Guid.CreateVersion7());
                public static ClaimId From(Guid value) =>
                    value == Guid.Empty ? throw new ArgumentException("Empty id.", nameof(value)) : new(value);
            }
            """),
        ["LS1015"] = new(
            """
            internal sealed record ReceiptReference : IValueObject
            {
                public ReceiptReference(string code) { Code = code; }
                public string Code { get; set; }
            }
            """,
            """
            internal sealed record ReceiptReference : IValueObject
            {
                private ReceiptReference(string code) { Code = code; }
                public string Code { get; }
                public static ReceiptReference Create(string code) => new(code.Trim());
            }
            """),
        ["LS2001"] = new(
            """
            public class SubmitClaimCommandHandler : ICommandHandler<SubmitClaimCommand, SubmitClaimCommandResult> { }
            """,
            """
            internal sealed class SubmitClaimCommandHandler : ICommandHandler<SubmitClaimCommand, SubmitClaimCommandResult> { }
            """),
        ["LS2003"] = new(
            """
            [ApiController]
            public sealed class ClaimsController : ControllerBase { }
            """,
            """
            internal sealed class SubmitClaimEndpoint : IEndpoint
            {
                public void Map(IEndpointRouteBuilder endpoints) =>
                    endpoints.MapPost("/api/claims", HandleAsync).WithName("SubmitClaim");
            }
            """),
        ["LS2004"] = new(
            """
            internal sealed class SubmitClaimCommandHandler(IDocumentSession session)
            {
                public Task HandleAsync(SubmitClaimCommand command, CancellationToken ct) =>
                    session.StoreAsync(claim, ct);
            }
            """,
            """
            internal sealed class SubmitClaimCommandHandler(IClaimRepository claims)
            {
                public Task HandleAsync(SubmitClaimCommand command, CancellationToken ct) =>
                    claims.StoreAsync(claim, ct);
            }
            """),
        ["LS2018"] = new(
            """
            // In Application/Claims/SubmitClaim/SubmitClaimCommandHandler.cs
            using Microsoft.AspNetCore.Http;
            """,
            """
            // Keep HTTP binding in WebApi/Claims/SubmitClaim/SubmitClaimEndpoint.cs
            // and pass a pure SubmitClaimCommand into Application.
            """),
        ["LS2022"] = new(
            """
            await _eventMediator.PublishAsync(new ClaimSubmittedIntegrationEvent(claim.Id), cancellationToken);
            """,
            """
            // Raise the domain event inside the aggregate root;
            // the outbox pipeline stages and publishes integration events on commit.
            claim.Submit(submittedAt);
            """),
        ["LS2076"] = new(
            """
            var label = state switch
            {
                ClaimDraftState => "draft",
                _ => throw new InvalidOperationException("Unexpected state."),
            };
            """,
            """
            var label = state switch
            {
                ClaimDraftState => "draft",
                _ => throw new UnreachableException($"Unexpected state {state.GetType().Name}."),
            };
            """),
        ["LS2098"] = new(
            """
            // Application/Claims/SubmitClaim/SubmitClaimCommandHandler.cs
            internal sealed class SubmitClaimCommandHandler { }
            file static class SubmitClaimHelper { }
            """,
            """
            // Keep one primary type per file and move business logic into Domain.
            internal sealed class SubmitClaimCommandHandler { }
            """),
        ["LS2099"] = new(
            """
            internal interface IClaimRepository
            {
                internal sealed record LookupFilter(string Status);
            }
            """,
            """
            internal interface IClaimRepository
            {
                Task<Claim?> FindByIdAsync(ClaimId id, CancellationToken cancellationToken);
            }
            """),
        ["LS2100"] = new(
            """
            public async Task<ApproveClaimCommandResult> HandleAsync(ApproveClaimCommand cmd, CancellationToken ct)
            {
                var total = 0m;
                foreach (var line in cmd.Lines) { total += line.Amount; }
                // ...
            }
            """,
            """
            public async Task<ApproveClaimCommandResult> HandleAsync(ApproveClaimCommand cmd, CancellationToken ct)
            {
                var claim = await _claims.GetByIdAsync(cmd.ClaimId, ct);
                claim.Approve(cmd.ApproverId, _clock.UtcNow);
                await _claims.StoreAsync(claim, ct);
                return new ApproveClaimCommandResult(claim.Id);
            }
            """),
        ["LS2101"] = new(
            """
            internal sealed class ListClaimsQueryHandler(IClaimRepository claims) { }
            """,
            """
            internal sealed class ListClaimsQueryHandler(IReadSession readSession) { }
            """),
        ["LS2102"] = new(
            """
            internal sealed class ApproveClaimCommandHandler(IMessageContext<ApproveContext> context) { }
            """,
            """
            internal sealed class ApproveClaimCommandHandler(IClaimRepository claims, TimeProvider clock) { }
            """),
        ["LS2103"] = new(
            """
            // Domain/Claims/ValueObjects/ReceiptReference.cs
            // Application/Settings/SpendingOptions.cs
            // Infrastructure/Persistence/Maps/ClaimDocumentMap.cs
            """,
            """
            // Domain/Claims/ReceiptReference.cs
            // Options/SpendingOptions.cs
            // Infrastructure/Persistence/Claims/ClaimDocumentMap.cs
            """),
        ["LS2104"] = new(
            """
            namespace Claimwick.Spending.Options;

            internal class SpendingOptions
            {
                public decimal ReceiptThresholdEur { get; init; } = 25m;
            }
            """,
            """
            namespace Claimwick.Spending.Options;

            public sealed class SpendingOptions
            {
                public const string SectionName = "Spending";
                public decimal ReceiptThresholdEur { get; init; } = 25m;
            }
            """),
        ["LS2105"] = new(
            """
            // Domain/Payouts/StripePayoutReference.cs
            internal sealed record StripePayoutReference { public string TransferId { get; init; } = string.Empty; }
            """,
            """
            // Domain/Payouts/PayoutExternalReference.cs
            internal sealed record PayoutExternalReference : IValueObject
            {
                public PaymentProvider Provider { get; }
                public string ExternalId { get; }
            }
            """),
        ["LS3011"] = new(
            """
            // Placeholder file with comments only and zero type declarations.
            """,
            """
            // Delete unused files rather than leaving empty comment husks in source trees.
            """),
        ["LS4001"] = new(
            """
            [Test]
            public void SubmitClaimRuns()
            {
                var claim = ExpenseClaim.Draft(ExpenseClaimId.New(), "Train ticket", Money.Create(15m, Currency.Euro));
            }
            """,
            """
            [Test]
            public void DraftClaimStartsInDraftState()
            {
                var claim = ExpenseClaim.Draft(ExpenseClaimId.New(), "Train ticket", Money.Create(15m, Currency.Euro));
                Expect.That(claim.State.Code).IsEqualTo("draft");
            }
            """),
        ["LS4002"] = new(
            """
            using Moq;

            internal sealed class InMemoryExpenseClaimRepository : IExpenseClaimRepository { }
            """,
            """
            [Test]
            [UseFixture<SpendingDatabaseFixture>(Isolation = IsolationMode.Savepoint)]
            public async ValueTask SubmitsAgainstRealPostgresAsync(FixtureLease<SpendingDbState> db, CancellationToken ct)
            {
                await using var host = SpendingHostFactory.CreateHost(db.State.ConnectionString);
                // Exercise real LiteBus + LitePersist + PostgreSQL 18
            }
            """),
        ["LS4003"] = new(
            """
            [Simulation(Runs = 100, MaxSteps = 100)]
            public ValueTask SimulatesPrivateFake(SimulationContext sim, CancellationToken ct)
            {
                var fake = new PrivateFakeClaim();
                Expect.That(fake.Total).IsAtLeast(0);
                return ValueTask.CompletedTask;
            }
            """,
            """
            [Simulation(Runs = 100, MaxSteps = 100)]
            public ValueTask SimulatesRealExpenseClaimAggregate(SimulationContext sim, CancellationToken ct)
            {
                var machine = new StateMachine<ExpenseClaimSimState>(
                    createInitialState: static () => new ExpenseClaimSimState(),
                    actions: RealExpenseClaimActions(),
                    invariants: RealExpenseClaimInvariants());
                return machine.RunAsync(sim, ct);
            }
            """),
        ["LS4004"] = new(
            """
            [Test]
            public async ValueTask WaitsOnRealClockAsync()
            {
                var now = DateTimeOffset.UtcNow;
                await Task.Delay(250);
                Expect.That(now.Year).IsGreaterThan(2020);
            }
            """,
            """
            [Test]
            public async ValueTask AdvancesDeterministicClockAsync(CancellationToken ct)
            {
                var clock = new DeterministicClock(new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero));
                clock.Advance(TimeSpan.FromMinutes(5));
                await outbox.DrainToSettledAsync(cancellationToken: ct);
                Expect.That(clock.GetUtcNow().Minute).IsEqualTo(5);
            }
            """),
        ["LS4005"] = new(
            """
            [Test]
            public async ValueTask SpinsUpPerTestContainerAsync()
            {
                await using var container = new PostgreSqlBuilder().Build();
                await container.StartAsync();
            }
            """,
            """
            public sealed class SpendingDatabaseFixture(PostgresServer server)
                : PostgresTemplate<SpendingDbState>(server) { }
            """),
        ["LS4007"] = new(
            """
            [Test]
            public void NegatedRefusalCheck(string code)
            {
                Expect.That(code).IsNotEqualTo(SpendingRefusalCodes.ReceiptRequired);
            }
            """,
            """
            [Test]
            public void PositiveRefusalCheck(string code)
            {
                Expect.That(code).IsEqualTo(SpendingRefusalCodes.ReceiptRequired);
            }
            """),
    };

    /// <summary>Looks up a curated invalid/valid example pair for <paramref name="ruleId" />.</summary>
    /// <param name="ruleId">The Roslyn rule ID.</param>
    /// <returns>The example pair, or null when no example is registered.</returns>
    public static Pair? Find(string ruleId) => ById.TryGetValue(ruleId, out var pair) ? pair : null;
}
