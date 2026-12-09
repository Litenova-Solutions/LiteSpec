namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense.Responses;

/// <summary>The answer to a submit request: the new expense's identity.</summary>
internal sealed record SubmitExpenseResponse(Guid ExpenseId);
