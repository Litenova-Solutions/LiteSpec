using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TodoReference.Platform.Modules;
using TodoReference.Reminders.Application.UseCases.ReminderSchedules.SyncReminderInbox.Inputs;

namespace TodoReference.Reminders.Application.Jobs.SyncReminderInbox;

/// <summary>
/// The hand-written fan-out worker of the sync-reminder-inbox job: on each
/// generated interval it admits one paced pass through the background gate and
/// dispatches the Sync Reminder Inbox command under the system identity.
/// </summary>
internal sealed class SyncReminderInboxJob : BackgroundService
{
    /// <summary>The batch limit one worker pass acknowledges.</summary>
    private const int BatchLimit = 100;

    private readonly ICommandMediator _commands;
    private readonly IBackgroundPassGate _gate;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SyncReminderInboxJob> _logger;

    /// <summary>Creates the worker over the command mediator, gate, clock, and logger.</summary>
    /// <param name="commands">The command mediator each pass dispatches through.</param>
    /// <param name="gate">The background pass gate each pass admits through.</param>
    /// <param name="timeProvider">The clock the interval timer reads.</param>
    /// <param name="logger">The logger the worker reports failed passes to.</param>
    public SyncReminderInboxJob(
        ICommandMediator commands,
        IBackgroundPassGate gate,
        TimeProvider timeProvider,
        ILogger<SyncReminderInboxJob> logger)
    {
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SyncReminderInboxSchedule.Interval, _timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            if (!_gate.TryEnter())
            {
                continue;
            }

            try
            {
                var settings = new CommandMediationSettings
                {
                    Identity = ExecutionIdentity.System,
                };
                await _commands.SendAsync(new SyncReminderInboxCommand(BatchLimit), settings, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (InvalidOperationException exception)
            {
                _logger.LogError(exception, "Sync reminder inbox pass failed.");
            }
        }
    }
}
