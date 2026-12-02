using Claimwick.Spending.Contracts.Expenses;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;

/// <summary>One approved expense row of the export file.</summary>
internal sealed record ExportExpensesQueryResultRow(ExpenseId ExpenseId, decimal Amount, string Currency, Guid Approver, DateTimeOffset ApprovedAt);
