using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Outputs;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Inputs;

namespace Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Definitions;

/// <summary>Declares the change-receipt-threshold command exempt from auditing.</summary>
internal sealed class ChangeReceiptThresholdCommandAuditDefinition : IAuditDefinition<ChangeReceiptThresholdCommand>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("The policy holds its threshold; the change trails nothing further.");
}
