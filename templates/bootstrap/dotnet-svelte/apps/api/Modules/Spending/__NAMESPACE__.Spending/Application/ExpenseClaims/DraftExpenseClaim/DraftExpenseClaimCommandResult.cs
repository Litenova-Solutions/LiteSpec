using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.DraftExpenseClaim;

/// <summary>
///     Result returned after drafting a new expense claim.
/// </summary>
internal sealed class DraftExpenseClaimCommandResult
{
    /// <summary>
    ///     Identifier allocated for the newly drafted claim.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }

    /// <summary>
    ///     Normalized title of the drafted claim.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    ///     Lifecycle state code of the drafted claim.
    /// </summary>
    public required string State { get; init; }
}
