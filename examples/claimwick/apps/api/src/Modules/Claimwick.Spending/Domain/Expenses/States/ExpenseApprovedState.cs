namespace Claimwick.Spending.Domain.Expenses.States;

/// <summary>The expense was approved.</summary>
internal sealed record ExpenseApprovedState(Guid ApprovedBy, DateTimeOffset DecidedAt) : ExpenseState;
