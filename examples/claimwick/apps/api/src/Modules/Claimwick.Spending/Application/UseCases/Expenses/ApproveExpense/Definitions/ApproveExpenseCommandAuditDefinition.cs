using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Definitions;

/// <summary>Declares the approve-expense command exempt from auditing.</summary>
internal sealed class ApproveExpenseCommandAuditDefinition : IAuditDefinition<ApproveExpenseCommand>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("Approvals leave their trail in the expense states and events.");
}
