using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Inputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Definitions;

/// <summary>Declares that erase personal data needs no idempotency key: the command recognizes a repeat by state, since a stored key would outlive that state.</summary>
internal sealed class ErasePersonalDataCommandIdempotencyDefinition : IIdempotencyDefinition<ErasePersonalDataCommand>
{
    public IdempotencyDeclaration Idempotency =>
        IdempotencyDeclaration.Exempt("recognized by state: the aggregate state already holds the outcome this command sets");
}
