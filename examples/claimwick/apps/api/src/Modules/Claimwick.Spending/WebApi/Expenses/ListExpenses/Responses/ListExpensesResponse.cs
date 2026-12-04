using Claimwick.Spending.WebApi.Expenses.ListExpenses.Responses;

namespace Claimwick.Spending.WebApi.Expenses.ListExpenses.Responses;

/// <summary>The answer to a list request: one row per expense, newest first.</summary>
internal sealed record ListExpensesResponse(IReadOnlyList<ListExpensesResponseItem> Expenses);
