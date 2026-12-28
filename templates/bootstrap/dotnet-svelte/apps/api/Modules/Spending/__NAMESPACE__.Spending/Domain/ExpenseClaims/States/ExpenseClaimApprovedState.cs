namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.States;

/// <summary>
///     Expense claim was approved by a manager for reimbursement.
/// </summary>
internal sealed record ExpenseClaimApprovedState : ExpenseClaimState
{
    /// <summary>
    ///     Creates a new <see cref="ExpenseClaimApprovedState" /> instance.
    /// </summary>
    /// <param name="submittedAt">UTC timestamp when the claim was originally submitted.</param>
    /// <param name="approvedAt">UTC timestamp when the claim was approved.</param>
    public ExpenseClaimApprovedState(DateTimeOffset submittedAt, DateTimeOffset approvedAt)
    {
        SubmittedAt = submittedAt;
        ApprovedAt = approvedAt;
    }

    /// <inheritdoc />
    public override string Code => ApprovedCode;

    /// <summary>
    ///     UTC timestamp when the claim was submitted.
    /// </summary>
    public DateTimeOffset SubmittedAt { get; }

    /// <summary>
    ///     UTC timestamp when the claim was approved.
    /// </summary>
    public DateTimeOffset ApprovedAt { get; }
}
