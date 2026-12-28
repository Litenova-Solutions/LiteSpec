using __NAMESPACE__.Kernel.Domain;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.States;

/// <summary>
///     Closed lifecycle state hierarchy for an <see cref="ExpenseClaim" /> carrying
///     state-specific submission and approval timestamps.
/// </summary>
internal abstract record ExpenseClaimState : IDomainState
{
    /// <summary>
    ///     Stable code for the draft state.
    /// </summary>
    public const string DraftCode = "draft";

    /// <summary>
    ///     Stable code for the submitted state.
    /// </summary>
    public const string SubmittedCode = "submitted";

    /// <summary>
    ///     Stable code for the approved state.
    /// </summary>
    public const string ApprovedCode = "approved";

    /// <inheritdoc />
    public abstract string Code { get; }
}
