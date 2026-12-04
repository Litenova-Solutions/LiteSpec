using Claimwick.Reporting.ReadModels.ReimbursedExpenses;

namespace Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Outputs;

internal sealed record ListReimbursedExpensesQueryResult(IReadOnlyList<ReimbursedExpenseReadModel> Expenses);
