using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.SubmitExpenseClaim;

/// <summary>
///     Result returned after submitting an expense claim.
/// </summary>
internal sealed class SubmitExpenseClaimCommandResult
{
    /// <summary>
    ///     Identifier of the submitted claim.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }

    /// <summary>
    ///     Updated lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was submitted.
    /// </summary>
    public required DateTimeOffset SubmittedAt { get; init; }
}
