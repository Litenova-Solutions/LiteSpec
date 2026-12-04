using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Outputs;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Inputs;

namespace Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Definitions;

/// <summary>Declares that change receipt threshold needs no idempotency key: the command recognizes a repeat by state, since a stored key would outlive that state.</summary>
internal sealed class ChangeReceiptThresholdCommandIdempotencyDefinition : IIdempotencyDefinition<ChangeReceiptThresholdCommand>
{
    public IdempotencyDeclaration Idempotency =>
        IdempotencyDeclaration.Exempt("recognized by state: the aggregate state already holds the outcome this command sets");
}
