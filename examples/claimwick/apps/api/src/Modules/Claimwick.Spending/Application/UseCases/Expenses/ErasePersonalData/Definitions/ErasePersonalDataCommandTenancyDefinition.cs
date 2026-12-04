using LiteBus.Messaging.Abstractions.Tenancy;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Definitions;

/// <summary>Declares the erase-personal-data command single-tenant.</summary>
internal sealed class ErasePersonalDataCommandTenancyDefinition : ITenancyDefinition<ErasePersonalDataCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
