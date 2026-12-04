using LiteBus.Messaging.Abstractions;
using Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Outputs;
using Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Inputs;

namespace Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Definitions;

/// <summary>Keys the attach-receipt command by its receipt identity, returning the first result on a repeat.</summary>
internal sealed class AttachReceiptCommandIdempotencyDefinition : IIdempotencyDefinition<AttachReceiptCommand>
{
    public IdempotencyDeclaration Idempotency { get; } = IdempotencyDeclaration.Idempotent(
        static message => ((AttachReceiptCommand)message).ReceiptId.ToString(),
        scope: "account",
        replayResult: true);
}
