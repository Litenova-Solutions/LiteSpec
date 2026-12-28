using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.ApproveExpenseClaim;

/// <summary>
///     Result returned after approving an expense claim.
/// </summary>
internal sealed class ApproveExpenseClaimCommandResult
{
    /// <summary>
    ///     Identifier of the approved claim.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }

    /// <summary>
    ///     Updated lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was approved.
    /// </summary>
    public required DateTimeOffset ApprovedAt { get; init; }
}
