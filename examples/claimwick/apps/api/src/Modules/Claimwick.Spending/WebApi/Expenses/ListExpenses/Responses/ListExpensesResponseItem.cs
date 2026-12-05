namespace Claimwick.Spending.WebApi.Expenses.ListExpenses.Responses;

/// <summary>One expense row: its identity, amount, currency, state, submission time and receipt mark.</summary>
internal sealed record ListExpensesResponseItem(Guid ExpenseId, decimal Amount, string Currency, string State, DateTimeOffset SubmittedAt, bool HasReceipt);
