using Claimwick.Spending.Contracts.Expenses;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;

/// <summary>One row of an employee's expense list, projected by the read session.</summary>
internal sealed record ListExpensesQueryResultSummary(ExpenseId ExpenseId, Guid EmployeeId, decimal Amount, string Currency, string State, DateTimeOffset SubmittedAt, bool HasReceipt);
