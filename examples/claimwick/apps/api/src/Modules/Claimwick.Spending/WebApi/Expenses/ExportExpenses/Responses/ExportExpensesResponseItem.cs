namespace Claimwick.Spending.WebApi.Expenses.ExportExpenses.Responses;

/// <summary>One approved expense row: its identity, amount, currency, approver and approval time.</summary>
internal sealed record ExportExpensesResponseItem(Guid ExpenseId, decimal Amount, string Currency, Guid Approver, DateTimeOffset ApprovedAt);
