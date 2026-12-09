using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;

internal sealed record ListExpensesQueryResult(IReadOnlyList<ListExpensesQueryResultSummary> Expenses);
