using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses;

internal sealed record ExportExpensesQueryResult(IReadOnlyList<ExportExpensesQueryResultRow> Rows);
