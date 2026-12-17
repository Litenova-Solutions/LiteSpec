using LiteBus.Commands.Abstractions;
using __NAMESPACE__.Health.Application.Notifications.CheckInRecordedMail;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Outputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn;

/// <summary>
/// Records the check-in: loads nothing, calls record on a new aggregate,
/// stages it, sends the check-in recorded notification, and returns the identifier with its state.
/// </summary>
/// <implements>use-case/health.record-check-in</implements>
internal sealed class RecordCheckInCommandHandler : ICommandHandler<RecordCheckInCommand, RecordCheckInCommandResult>
{
    private readonly IHealthCheckRepository _healthCheckRepository;
    private readonly CheckInRecordedMailNotificationDispatcher _dispatcher;

    /// <summary>Creates the handler over the check-in repository and notification dispatcher.</summary>
    /// <param name="healthCheckRepository">The check-in repository.</param>
    /// <param name="dispatcher">The dispatcher that sends the check-in recorded notification.</param>
    public RecordCheckInCommandHandler(
        IHealthCheckRepository healthCheckRepository,
        CheckInRecordedMailNotificationDispatcher dispatcher)
    {
        _healthCheckRepository = healthCheckRepository ?? throw new ArgumentNullException(nameof(healthCheckRepository));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    /// <inheritdoc />
    public async Task<RecordCheckInCommandResult> HandleAsync(RecordCheckInCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var checkIn = HealthCheck.Record(command.CheckInId, command.RecordedAt, command.Note);
        _healthCheckRepository.Store(checkIn);
        await _dispatcher.SendAsync(
            new CheckInRecordedMailNotification(
                checkIn.Id,
                checkIn.RecordedAt,
                checkIn.Note,
                [HealthVisitorId.From(checkIn.Id.Value)],
                "en"),
            cancellationToken).ConfigureAwait(false);
        return new RecordCheckInCommandResult(checkIn.Id, checkIn.State.Code);
    }
}
