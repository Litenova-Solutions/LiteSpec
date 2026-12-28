using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.ApproveExpenseClaim;

/// <summary>
///     Validates structural inputs for <see cref="ApproveExpenseClaimCommand" />.
/// </summary>
/// <implements>use-case/spending.approve-expense-claim#validation</implements>
internal sealed class ApproveExpenseClaimCommandValidator : ICommandValidator<ApproveExpenseClaimCommand>
{
    /// <inheritdoc />
    public Task<Validity> ValidateAsync(ApproveExpenseClaimCommand message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.ClaimId.Value == Guid.Empty)
        {
            return Task.FromResult(Validity.Invalid(new ValidationFailure("Claim identifier is required.", nameof(message.ClaimId), "required")));
        }

        return Task.FromResult(Validity.Valid);
    }
}
