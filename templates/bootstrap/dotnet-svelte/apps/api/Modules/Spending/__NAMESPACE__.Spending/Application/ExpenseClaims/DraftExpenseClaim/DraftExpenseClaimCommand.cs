using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.DraftExpenseClaim;

/// <summary>
///     Command drafting a new employee expense claim.
/// </summary>
[MessageContract("spending.draft-expense-claim", 1)]
internal sealed class DraftExpenseClaimCommand : ICommand<DraftExpenseClaimCommandResult>
{
    /// <summary>
    ///     Short business description of the expense.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    ///     Positive monetary reimbursement amount.
    /// </summary>
    public required decimal Amount { get; init; }

    /// <summary>
    ///     ISO 4217 currency code (defaults to EUR).
    /// </summary>
    public string CurrencyCode { get; init; } = "EUR";

    /// <summary>
    ///     Optional receipt reference attached at draft time.
    /// </summary>
    public string? ReceiptReference { get; init; }
}
