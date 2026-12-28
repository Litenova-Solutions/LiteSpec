using LiteBus.Commands.Abstractions;
using Microsoft.Extensions.Options;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;
using __NAMESPACE__.Spending.Options;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.SubmitExpenseClaim;

/// <summary>
///     Handles <see cref="SubmitExpenseClaimCommand" /> by loading the claim, enforcing receipt rules
///     through <see cref="ExpenseClaim.Submit" />, and staging the updated aggregate.
/// </summary>
/// <implements>use-case/spending.submit-expense-claim</implements>
internal sealed class SubmitExpenseClaimCommandHandler : ICommandHandler<SubmitExpenseClaimCommand, SubmitExpenseClaimCommandResult>
{
    private readonly IExpenseClaimRepository _claims;
    private readonly IOptions<SpendingOptions> _options;
    private readonly TimeProvider _clock;

    /// <summary>
    ///     Creates a new <see cref="SubmitExpenseClaimCommandHandler" /> instance.
    /// </summary>
    /// <param name="claims">Expense claim write repository.</param>
    /// <param name="options">Startup-validated spending policy options.</param>
    /// <param name="clock">Time provider for submission timestamps.</param>
    public SubmitExpenseClaimCommandHandler(
        IExpenseClaimRepository claims,
        IOptions<SpendingOptions> options,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(claims);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);
        _claims = claims;
        _options = options;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<SubmitExpenseClaimCommandResult> HandleAsync(
        SubmitExpenseClaimCommand message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var submittedAt = _clock.GetUtcNow();
        var claim = await _claims.GetByIdAsync(message.ClaimId, cancellationToken).ConfigureAwait(false);
        claim.Submit(_options.Value.ToReceiptThreshold(), submittedAt);
        _claims.Store(claim);

        return new SubmitExpenseClaimCommandResult
        {
            ClaimId = claim.Id,
            State = claim.State.Code,
            SubmittedAt = submittedAt,
        };
    }
}
