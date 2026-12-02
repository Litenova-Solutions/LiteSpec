namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

/// <summary>The answer to a submit request: the new expense's identity.</summary>
internal sealed record SubmitExpenseResponse(Guid ExpenseId);
