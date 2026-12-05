using Claimwick.Spending.WebApi.Expenses.ExportExpenses.Responses;

namespace Claimwick.Spending.WebApi.Expenses.ExportExpenses.Responses;

/// <summary>The answer to an export request: one row per approved expense.</summary>
internal sealed record ExportExpensesResponse(IReadOnlyList<ExportExpensesResponseItem> Rows);
