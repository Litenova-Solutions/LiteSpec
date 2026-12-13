using Claimwick.Kernel.Values;
using Claimwick.Spending.Domain.Receipts.Values;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>The details one submit-expense call carries: who spent, what for, how much, the receipt when one is attached, the threshold the policy holds, and the moment of submission.</summary>
internal sealed record SubmitExpenseInput(Guid EmployeeId, string Description, Money Total, ReceiptId? ReceiptId, Money ReceiptThreshold, DateTimeOffset SubmittedAt);
