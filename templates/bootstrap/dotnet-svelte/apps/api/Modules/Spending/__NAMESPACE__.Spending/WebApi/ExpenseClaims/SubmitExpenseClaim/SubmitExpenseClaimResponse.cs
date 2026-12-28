namespace __NAMESPACE__.Spending.WebApi.ExpenseClaims.SubmitExpenseClaim;

/// <summary>
///     Wire response payload returned after submitting an expense claim.
/// </summary>
public sealed class SubmitExpenseClaimResponse
{
    /// <summary>
    ///     Submitted expense claim identifier.
    /// </summary>
    public required Guid ClaimId { get; init; }

    /// <summary>
    ///     Updated lifecycle state code.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    ///     UTC timestamp when the claim was submitted.
    /// </summary>
    public required DateTimeOffset SubmittedAt { get; init; }
}
