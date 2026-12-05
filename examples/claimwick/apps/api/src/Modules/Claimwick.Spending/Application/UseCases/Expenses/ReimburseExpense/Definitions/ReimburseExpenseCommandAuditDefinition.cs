using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ReimburseExpense.Definitions;

/// <summary>Declares the reimburse-expense command exempt from auditing.</summary>
internal sealed class ReimburseExpenseCommandAuditDefinition : IAuditDefinition<ReimburseExpenseCommand>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("Payments leave their trail in the expense states and the payout batch.");
}
