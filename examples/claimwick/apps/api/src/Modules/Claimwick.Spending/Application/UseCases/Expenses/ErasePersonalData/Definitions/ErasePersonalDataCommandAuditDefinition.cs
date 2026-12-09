using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Definitions;

/// <summary>Declares the erase-personal-data command exempt from auditing.</summary>
internal sealed class ErasePersonalDataCommandAuditDefinition : IAuditDefinition<ErasePersonalDataCommand>
{
    public AuditDeclaration Audit { get; } = AuditDeclaration.Exempt("Erasure keeps the business facts for the tax file and trails nothing personal.");
}
