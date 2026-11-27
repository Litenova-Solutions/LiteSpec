namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense.Models;

/// <summary>The body of a submit request: the amount, its currency and the receipt, if one is attached.</summary>
internal sealed record SubmitExpenseRequestModel(decimal Amount, string Currency, Guid? ReceiptId);
