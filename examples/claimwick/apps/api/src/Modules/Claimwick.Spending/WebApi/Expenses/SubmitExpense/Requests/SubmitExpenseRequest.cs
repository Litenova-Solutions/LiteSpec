namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense.Requests;

/// <summary>The body of a submit request: the description, the amount, its currency and the receipt, if one is attached.</summary>
internal sealed record SubmitExpenseRequest(string Description, decimal Amount, string Currency, Guid? ReceiptId);
