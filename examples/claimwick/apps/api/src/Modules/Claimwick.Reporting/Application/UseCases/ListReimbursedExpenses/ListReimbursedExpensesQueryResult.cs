using Claimwick.Reporting.ReadModels.ReimbursedExpenses;

namespace Claimwick.Reporting.Application.UseCases.ListReimbursedExpenses;

internal sealed record ListReimbursedExpensesQueryResult(IReadOnlyList<ReimbursedExpense> Expenses);
