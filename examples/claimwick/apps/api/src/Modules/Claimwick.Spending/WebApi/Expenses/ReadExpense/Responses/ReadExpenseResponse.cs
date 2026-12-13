using Claimwick.Kernel.Values;

namespace Claimwick.Spending.WebApi.Expenses.ReadExpense.Responses;

/// <summary>One expense: its identity, description, current state, amount with its currency, submission time and approval once a manager approves it.</summary>
internal sealed record ReadExpenseResponse(Guid ExpenseId, string Description, string State, Money Amount, DateTimeOffset SubmittedAt, ReadExpenseResponseApproval? Approval);

/// <summary>The approval of the expense: when a manager approved it and who did.</summary>
internal sealed record ReadExpenseResponseApproval(DateTimeOffset ApprovedAt, Guid ApprovedBy);
