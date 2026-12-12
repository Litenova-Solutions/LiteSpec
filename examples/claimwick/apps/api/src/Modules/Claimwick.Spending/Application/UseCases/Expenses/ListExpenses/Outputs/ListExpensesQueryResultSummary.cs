using Claimwick.Kernel.Values;
using Claimwick.Spending.Contracts.Expenses;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;

/// <summary>One row of an employee's expense list, projected by the read session.</summary>
internal sealed record ListExpensesQueryResultSummary(ExpenseId ExpenseId, Guid EmployeeId, string Description, Money Amount, string State, DateTimeOffset SubmittedAt, bool HasReceipt);
