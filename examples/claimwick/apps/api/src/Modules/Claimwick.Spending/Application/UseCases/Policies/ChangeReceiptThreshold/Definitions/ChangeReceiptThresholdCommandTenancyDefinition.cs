using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Outputs;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Inputs;

namespace Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Definitions;

/// <summary>Declares the change-receipt-threshold command single-tenant.</summary>
internal sealed class ChangeReceiptThresholdCommandTenancyDefinition : ITenancyDefinition<ChangeReceiptThresholdCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
