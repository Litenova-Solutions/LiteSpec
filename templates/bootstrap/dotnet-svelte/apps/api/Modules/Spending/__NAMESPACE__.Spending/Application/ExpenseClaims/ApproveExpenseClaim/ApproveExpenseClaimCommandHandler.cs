using LiteBus.Commands.Abstractions;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.ApproveExpenseClaim;

/// <summary>
///     Handles <see cref="ApproveExpenseClaimCommand" /> by loading the submitted claim,
///     approving it via <see cref="ExpenseClaim.Approve" />, and staging the update.
/// </summary>
/// <implements>use-case/spending.approve-expense-claim</implements>
internal sealed class ApproveExpenseClaimCommandHandler : ICommandHandler<ApproveExpenseClaimCommand, ApproveExpenseClaimCommandResult>
{
    private readonly IExpenseClaimRepository _claims;
    private readonly TimeProvider _clock;

    /// <summary>
    ///     Creates a new <see cref="ApproveExpenseClaimCommandHandler" /> instance.
    /// </summary>
    /// <param name="claims">Expense claim write repository.</param>
    /// <param name="clock">Time provider for approval timestamps.</param>
    public ApproveExpenseClaimCommandHandler(IExpenseClaimRepository claims, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(claims);
        ArgumentNullException.ThrowIfNull(clock);
        _claims = claims;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<ApproveExpenseClaimCommandResult> HandleAsync(
        ApproveExpenseClaimCommand message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var approvedAt = _clock.GetUtcNow();
        var claim = await _claims.GetByIdAsync(message.ClaimId, cancellationToken).ConfigureAwait(false);
        claim.Approve(approvedAt);
        _claims.Store(claim);

        return new ApproveExpenseClaimCommandResult
        {
            ClaimId = claim.Id,
            State = claim.State.Code,
            ApprovedAt = approvedAt,
        };
    }
}
