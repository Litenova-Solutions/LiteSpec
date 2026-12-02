using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses;

internal sealed record ListExpensesQueryResult(IReadOnlyList<ListExpensesQueryResultSummary> Expenses);
