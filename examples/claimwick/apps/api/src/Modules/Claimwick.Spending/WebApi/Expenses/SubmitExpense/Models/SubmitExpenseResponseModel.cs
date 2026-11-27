namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense.Models;

/// <summary>The answer to a submit request: the new expense's identity.</summary>
internal sealed record SubmitExpenseResponseModel(Guid ExpenseId);
