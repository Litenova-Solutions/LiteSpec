using LiteBus.Commands.Abstractions;
using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.DraftExpenseClaim;

/// <summary>
///     Handles <see cref="DraftExpenseClaimCommand" /> by drafting an <see cref="ExpenseClaim" />
///     and staging it in the active write session.
/// </summary>
/// <implements>use-case/spending.draft-expense-claim</implements>
internal sealed class DraftExpenseClaimCommandHandler : ICommandHandler<DraftExpenseClaimCommand, DraftExpenseClaimCommandResult>
{
    private readonly IExpenseClaimRepository _claims;
    private readonly TimeProvider _clock;

    /// <summary>
    ///     Creates a new <see cref="DraftExpenseClaimCommandHandler" /> instance.
    /// </summary>
    /// <param name="claims">Expense claim write repository.</param>
    /// <param name="clock">Time provider for draft timestamps.</param>
    public DraftExpenseClaimCommandHandler(IExpenseClaimRepository claims, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(claims);
        ArgumentNullException.ThrowIfNull(clock);
        _claims = claims;
        _clock = clock;
    }

    /// <inheritdoc />
    public Task<DraftExpenseClaimCommandResult> HandleAsync(
        DraftExpenseClaimCommand message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var currency = Currency.FromCode(message.CurrencyCode);
        var claim = ExpenseClaim.Draft(
            ExpenseClaimId.New(),
            ExpenseClaimTitle.Create(message.Title),
            Money.Create(message.Amount, currency),
            ExpenseClaimReceipt.FromInput(message.ReceiptReference),
            _clock.GetUtcNow());

        _claims.Store(claim);

        return Task.FromResult(new DraftExpenseClaimCommandResult
        {
            ClaimId = claim.Id,
            Title = claim.Title.Value,
            State = claim.State.Code,
        });
    }
}
