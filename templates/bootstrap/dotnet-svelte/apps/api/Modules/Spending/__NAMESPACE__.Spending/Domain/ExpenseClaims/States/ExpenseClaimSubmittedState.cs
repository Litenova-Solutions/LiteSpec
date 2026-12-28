namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.States;

/// <summary>
///     Expense claim passed receipt checks and is awaiting manager approval.
/// </summary>
internal sealed record ExpenseClaimSubmittedState : ExpenseClaimState
{
    /// <summary>
    ///     Creates a new <see cref="ExpenseClaimSubmittedState" /> instance.
    /// </summary>
    /// <param name="submittedAt">UTC timestamp when the claim was submitted.</param>
    public ExpenseClaimSubmittedState(DateTimeOffset submittedAt)
    {
        SubmittedAt = submittedAt;
    }

    /// <inheritdoc />
    public override string Code => SubmittedCode;

    /// <summary>
    ///     UTC timestamp when the claim was submitted.
    /// </summary>
    public DateTimeOffset SubmittedAt { get; }
}
