using LiteBus.Commands.Abstractions;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using __NAMESPACE__.Health.Application.Notifications.CheckInRecordedMail;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Outputs;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn;

/// <summary>
/// Hand-written handler of Record Check-in: recording also sends the
/// check-in recorded mail after the aggregate is staged, which the sealed
/// generated handler cannot express.
/// </summary>
/// <implements>use-case/health.record-check-in</implements>
internal sealed class RecordCheckInCommandHandler : ICommandHandler<RecordCheckInCommand, RecordCheckInCommandResult>
{
    /// <summary>The health-check store the handler loads and stages.</summary>
    private readonly IHealthCheckRepository _healthCheckRepository;

    /// <summary>The TimeProvider the handler stamps act timestamps from.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>The dispatcher that sends the check-in recorded mail.</summary>
    private readonly CheckInRecordedMailNotificationDispatcher _notificationDispatcher;

    /// <summary>Initializes a new instance of the <see cref="RecordCheckInCommandHandler"/> class.</summary>
    /// <param name="healthCheckRepository">The health-check store the handler loads and stages.</param>
    /// <param name="timeProvider">The TimeProvider the handler stamps act timestamps from.</param>
    /// <param name="notificationDispatcher">The dispatcher that sends the check-in recorded mail.</param>
    public RecordCheckInCommandHandler(
        IHealthCheckRepository healthCheckRepository,
        TimeProvider timeProvider,
        CheckInRecordedMailNotificationDispatcher notificationDispatcher)
    {
        _healthCheckRepository = healthCheckRepository;
        _timeProvider = timeProvider;
        _notificationDispatcher = notificationDispatcher;
    }

    /// <summary>Handles the message: records the check-in, stages it, and sends the recorded mail.</summary>
    /// <param name="command">The command to handle.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The command result.</returns>
    public async Task<RecordCheckInCommandResult> HandleAsync(RecordCheckInCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var recordedAt = _timeProvider.GetUtcNow();
        var healthCheck = HealthCheck.Record(HealthCheckId.New(), recordedAt, command.Note);

        _healthCheckRepository.Store(healthCheck);

        await _notificationDispatcher.SendAsync(
            new CheckInRecordedMailNotification(healthCheck.Id, recordedAt, command.Note, [], "en"),
            cancellationToken).ConfigureAwait(false);

        return new RecordCheckInCommandResult(healthCheck.Id, healthCheck.State.Code);
    }
}
