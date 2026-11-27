using Claimwick.Spending.Application.Expenses.ExportExpenses.Models;

namespace Claimwick.Spending.Application.Expenses.ExportExpenses;

internal sealed record ExportExpensesQueryResult(IReadOnlyList<ExportedExpenseRow> Rows);
