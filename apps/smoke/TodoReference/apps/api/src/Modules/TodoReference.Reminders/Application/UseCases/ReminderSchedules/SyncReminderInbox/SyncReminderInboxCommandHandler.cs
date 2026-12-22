using LiteBus.Commands.Abstractions;
using TodoReference.Reminders.Application.UseCases.ReminderSchedules.SyncReminderInbox.Inputs;
using TodoReference.Reminders.Application.UseCases.ReminderSchedules.SyncReminderInbox.Outputs;
using TodoReference.Reminders.Domain.ReminderSchedules;
using TodoReference.Reminders.Domain.ReminderSchedules.States;

namespace TodoReference.Reminders.Application.UseCases.ReminderSchedules.SyncReminderInbox;

/// <summary>
/// Hand-written handler of Sync Reminder Inbox: sweeps one inbox batch by
/// counting the pending reminder schedules the pass acknowledges, up to the
/// batch limit. Pending schedules stay pending for the send pass; the
/// records define no separate inbox state for an acknowledged entry.
/// </summary>
/// <implements>use-case/reminders.sync-reminder-inbox</implements>
internal sealed class SyncReminderInboxCommandHandler : ICommandHandler<SyncReminderInboxCommand, SyncReminderInboxCommandResult>
{
    /// <summary>The reminder-schedule store the handler reads.</summary>
    private readonly IReminderScheduleRepository _reminderScheduleRepository;

    /// <summary>Initializes a new instance of the <see cref="SyncReminderInboxCommandHandler" /> class.</summary>
    /// <param name="reminderScheduleRepository">The reminder-schedule store the handler reads.</param>
    public SyncReminderInboxCommandHandler(IReminderScheduleRepository reminderScheduleRepository)
    {
        _reminderScheduleRepository = reminderScheduleRepository ?? throw new ArgumentNullException(nameof(reminderScheduleRepository));
    }

    /// <summary>Handles the message: counts the pending inbox entries this pass acknowledges.</summary>
    /// <param name="command">The command to handle.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The command result.</returns>
    public async Task<SyncReminderInboxCommandResult> HandleAsync(SyncReminderInboxCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var schedules = await _reminderScheduleRepository.ListAllAsync(cancellationToken).ConfigureAwait(false);
        var pendingCount = schedules.Count(candidate => candidate.State is ReminderSchedulePendingState);
        return new SyncReminderInboxCommandResult(Math.Min(pendingCount, command.BatchLimit));
    }
}
