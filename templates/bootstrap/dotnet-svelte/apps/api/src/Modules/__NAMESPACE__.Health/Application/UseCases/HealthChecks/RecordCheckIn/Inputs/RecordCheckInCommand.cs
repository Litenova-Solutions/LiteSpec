using LiteBus.Commands.Abstractions;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Outputs;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;

/// <summary>
/// Records a check-in with the moment and note the caller gives.
/// </summary>
/// <param name="CheckInId">The check-in identifier.</param>
/// <param name="RecordedAt">The moment the check-in was recorded.</param>
/// <param name="Note">The note recorded with the check-in, if any.</param>
/// <implements>use-case/health.record-check-in#inputs</implements>
internal sealed record RecordCheckInCommand(HealthCheckId CheckInId, DateTimeOffset RecordedAt, string? Note)
    : ICommand<RecordCheckInCommandResult>;
