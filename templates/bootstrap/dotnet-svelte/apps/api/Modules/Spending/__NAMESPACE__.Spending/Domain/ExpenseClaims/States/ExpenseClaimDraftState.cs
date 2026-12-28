namespace __NAMESPACE__.Spending.Domain.ExpenseClaims.States;

/// <summary>
///     Expense claim is drafted and not yet submitted for approval.
/// </summary>
internal sealed record ExpenseClaimDraftState : ExpenseClaimState
{
    /// <inheritdoc />
    public override string Code => DraftCode;
}
