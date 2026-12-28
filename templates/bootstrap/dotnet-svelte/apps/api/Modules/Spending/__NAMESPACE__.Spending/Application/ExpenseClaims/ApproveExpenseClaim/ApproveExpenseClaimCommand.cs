using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.ApproveExpenseClaim;

/// <summary>
///     Command approving a submitted expense claim for reimbursement.
/// </summary>
[MessageContract("spending.approve-expense-claim", 1)]
internal sealed class ApproveExpenseClaimCommand : ICommand<ApproveExpenseClaimCommandResult>
{
    /// <summary>
    ///     Identifier of the submitted expense claim to approve.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }
}
