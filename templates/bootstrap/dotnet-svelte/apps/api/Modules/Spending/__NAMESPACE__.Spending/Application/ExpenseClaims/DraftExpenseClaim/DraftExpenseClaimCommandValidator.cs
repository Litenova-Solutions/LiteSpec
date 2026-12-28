using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.DraftExpenseClaim;

/// <summary>
///     Validates structural inputs for <see cref="DraftExpenseClaimCommand" /> before Domain runs.
/// </summary>
/// <implements>use-case/spending.draft-expense-claim#validation</implements>
internal sealed class DraftExpenseClaimCommandValidator : ICommandValidator<DraftExpenseClaimCommand>
{
    /// <inheritdoc />
    public Task<Validity> ValidateAsync(DraftExpenseClaimCommand message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var failures = new List<ValidationFailure>();

        if (string.IsNullOrWhiteSpace(message.Title))
        {
            failures.Add(new ValidationFailure("Claim title is required.", nameof(message.Title), "required"));
        }

        if (message.Amount <= 0m)
        {
            failures.Add(new ValidationFailure("Claim amount must be greater than zero.", nameof(message.Amount), "range"));
        }

        if (string.IsNullOrWhiteSpace(message.CurrencyCode))
        {
            failures.Add(new ValidationFailure("Currency code is required.", nameof(message.CurrencyCode), "required"));
        }

        return Task.FromResult(failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures));
    }
}
