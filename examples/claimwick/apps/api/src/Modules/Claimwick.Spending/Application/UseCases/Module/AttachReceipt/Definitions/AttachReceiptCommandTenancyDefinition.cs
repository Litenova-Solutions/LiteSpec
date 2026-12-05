using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Outputs;
using Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Inputs;

namespace Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Definitions;

/// <summary>Declares the attach-receipt command single-tenant.</summary>
internal sealed class AttachReceiptCommandTenancyDefinition : ITenancyDefinition<AttachReceiptCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
