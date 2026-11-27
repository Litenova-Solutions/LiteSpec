using Claimwick.Spending.Contracts.Expenses;

namespace Claimwick.Spending.Contracts.Expenses.ReadExpense;

/// <summary>One expense with its current lifecycle state.</summary>
public sealed record ReadExpenseQueryResult(ExpenseId ExpenseId, string State);
