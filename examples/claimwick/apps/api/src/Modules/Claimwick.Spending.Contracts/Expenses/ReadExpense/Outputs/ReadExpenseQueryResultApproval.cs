namespace Claimwick.Spending.Contracts.Expenses.ReadExpense.Outputs;

/// <summary>The approval of the expense, present once a manager approves it.</summary>
public sealed record ReadExpenseQueryResultApproval(DateTimeOffset ApprovedAt, Guid ApprovedBy);
