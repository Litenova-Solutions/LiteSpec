using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.SubmitExpenseClaim;

/// <summary>
///     Validates structural inputs for <see cref="SubmitExpenseClaimCommand" />.
/// </summary>
/// <implements>use-case/spending.submit-expense-claim#validation</implements>
internal sealed class SubmitExpenseClaimCommandValidator : ICommandValidator<SubmitExpenseClaimCommand>
{
    /// <inheritdoc />
    public Task<Validity> ValidateAsync(SubmitExpenseClaimCommand message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.ClaimId.Value == Guid.Empty)
        {
            return Task.FromResult(Validity.Invalid(new ValidationFailure("Claim identifier is required.", nameof(message.ClaimId), "required")));
        }

        return Task.FromResult(Validity.Valid);
    }
}
