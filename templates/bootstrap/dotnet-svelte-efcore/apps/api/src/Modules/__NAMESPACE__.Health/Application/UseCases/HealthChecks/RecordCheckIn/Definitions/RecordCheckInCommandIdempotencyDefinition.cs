using LiteBus.Messaging.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Definitions;

/// <summary>
/// Declares the idempotency of recording a check-in: the command keys on its
/// check-in identifier, so a repeated send with the same identifier is
/// recognized as the same command.
/// </summary>
internal sealed class RecordCheckInCommandIdempotencyDefinition : IIdempotencyDefinition<RecordCheckInCommand>
{
    /// <inheritdoc />
    public IdempotencyDeclaration Idempotency =>
        IdempotencyDeclaration.KeyedBy<RecordCheckInCommand>(static command => $"{command.CheckInId.Value}") with
        {
            ReplayResult = true,
        };
}
