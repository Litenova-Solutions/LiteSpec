using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;

internal sealed record ExportExpensesQueryResult(IReadOnlyList<ExportExpensesQueryResultRow> Rows);
