using __NAMESPACE__.Kernel.Values;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.ListExpenseClaims;

/// <summary>
///     Single expense claim item yielded by <see cref="ListExpenseClaimsQuery" />.
/// </summary>
internal sealed class ListExpenseClaimsQueryResult
{
    /// <summary>
    ///     Expense claim identifier.
    /// </summary>
    public required ExpenseClaimId ClaimId { get; init; }

    /// <summary>
    ///     Claim title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    ///     Monetary claim amount.
    /// </summary>
    public required Money Amount { get; init; }

    /// <summary>
    ///     Attached receipt reference, or empty string when absent.
    /// </summary>
    public required string ReceiptReference { get; init; }

    /// <summary>
    ///     Lifecycle state code (<c>draft</c>, <c>submitted</c>, or <c>approved</c>).
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was drafted.
    /// </summary>
    public required DateTimeOffset DraftedAt { get; init; }
}
