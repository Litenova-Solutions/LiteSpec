using Claimwick.Kernel.Values;
using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Contracts.Expenses.ReadExpense.Outputs;

namespace Claimwick.Spending.Contracts.Expenses.ReadExpense.Outputs;

/// <summary>One expense with its description, its current lifecycle state, its amount, its submission time and its approval once a manager approves it.</summary>
public sealed record ReadExpenseQueryResult(ExpenseId ExpenseId, string Description, string State, Money Amount, DateTimeOffset SubmittedAt, ReadExpenseQueryResultApproval? Approval);
