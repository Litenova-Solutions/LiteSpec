using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.SubmitExpenseClaim;

/// <summary>
///     Command submitting a drafted expense claim for manager approval.
/// </summary>
[MessageContract("spending.submit-expense-claim", 1)]
internal sealed class SubmitExpenseClaimCommand : ICommand<SubmitExpenseClaimCommandResult>
{
    /// <summary>
    ///     Identifier of the drafted expense claim to submit.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }
}
