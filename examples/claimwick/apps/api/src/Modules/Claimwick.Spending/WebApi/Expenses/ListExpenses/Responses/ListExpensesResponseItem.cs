using Claimwick.Kernel.Values;

namespace Claimwick.Spending.WebApi.Expenses.ListExpenses.Responses;

/// <summary>One expense row: its identity, description, amount with its currency, state, submission time and receipt mark.</summary>
internal sealed record ListExpensesResponseItem(Guid ExpenseId, string Description, Money Amount, string State, DateTimeOffset SubmittedAt, bool HasReceipt);
