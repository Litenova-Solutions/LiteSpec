using LiteBus.Commands.Abstractions;
using TodoReference.Platform.Modules;
using TodoReference.Reminders.Application.UseCases.ReminderSchedules.SendDueReminders.Inputs;
using TodoReference.Reminders.Application.UseCases.ReminderSchedules.SendDueReminders.Outputs;
using TodoReference.Reminders.Domain.ReminderSchedules;
using TodoReference.Reminders.Domain.ReminderSchedules.States;

namespace TodoReference.Reminders.Application.UseCases.ReminderSchedules.SendDueReminders;

/// <summary>
/// Hand-written handler of Send Due Reminders: admits one paced pass through
/// the background gate, then sends every pending reminder whose scheduled
/// moment has arrived and counts the reminders sent on this pass.
/// </summary>
/// <implements>use-case/reminders.send-due-reminders</implements>
internal sealed class SendDueRemindersCommandHandler : ICommandHandler<SendDueRemindersCommand, SendDueRemindersCommandResult>
{
    /// <summary>The reminder-schedule store the handler loads and stages.</summary>
    private readonly IReminderScheduleRepository _reminderScheduleRepository;

    /// <summary>The background pass gate the handler admits its pass through.</summary>
    private readonly IBackgroundPassGate _gate;

    /// <summary>The clock the handler reads due moments from.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="SendDueRemindersCommandHandler" /> class.</summary>
    /// <param name="reminderScheduleRepository">The reminder-schedule store the handler loads and stages.</param>
    /// <param name="gate">The background pass gate the handler admits its pass through.</param>
    /// <param name="timeProvider">The clock the handler reads due moments from.</param>
    public SendDueRemindersCommandHandler(
        IReminderScheduleRepository reminderScheduleRepository,
        IBackgroundPassGate gate,
        TimeProvider timeProvider)
    {
        _reminderScheduleRepository = reminderScheduleRepository ?? throw new ArgumentNullException(nameof(reminderScheduleRepository));
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>Handles the message: sends every due pending reminder and counts the reminders sent.</summary>
    /// <param name="command">The command to handle.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The command result.</returns>
    public async Task<SendDueRemindersCommandResult> HandleAsync(SendDueRemindersCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!_gate.TryEnter())
        {
            return new SendDueRemindersCommandResult(0);
        }

        var asOf = _timeProvider.GetUtcNow();
        var schedules = await _reminderScheduleRepository.ListAllAsync(cancellationToken).ConfigureAwait(false);
        var updated = new List<ReminderSchedule>();
        foreach (var reminderSchedule in schedules)
        {
            if (reminderSchedule.State is ReminderSchedulePendingState && reminderSchedule.RemindAt <= asOf)
            {
                reminderSchedule.SendDueReminders(asOf);
                updated.Add(reminderSchedule);
            }
        }

        if (updated.Count > 0)
        {
            _reminderScheduleRepository.StoreRange(updated);
        }

        return new SendDueRemindersCommandResult(updated.Count);
    }
}
