using Claimwick.Kernel.Values;
using Claimwick.Spending.Domain.Receipts.Values;

namespace Claimwick.Spending.Domain.Expenses;

/// <summary>The details one submit-expense call carries: who spent, how much, the receipt when one is attached, and the threshold the policy holds.</summary>
internal sealed record SubmitExpenseInput(Guid EmployeeId, Money Total, ReceiptId? ReceiptId, Money ReceiptThreshold);
