using LiteBus.Queries.Abstractions;
using Claimwick.Spending.Contracts.Expenses.ReadExpense.Outputs;

namespace Claimwick.Spending.Contracts.Expenses.ReadExpense.Inputs;

/// <summary>Reads one expense with its current state.</summary>
public sealed record ReadExpenseQuery(ExpenseId ExpenseId) : IQuery<ReadExpenseQueryResult?>;
