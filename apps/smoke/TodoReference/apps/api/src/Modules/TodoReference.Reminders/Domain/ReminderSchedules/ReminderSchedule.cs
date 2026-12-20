using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TodoReference.Kernel.Domain;
using TodoReference.Reminders.Domain.ReminderSchedules.Identifiers;

namespace TodoReference.Reminders.Domain.ReminderSchedules;

/// <summary>
/// Hand-written behavior of the reminder-schedule aggregate: the schedule and
/// send bodies the generated part declares, holding the linked todo item, the
/// scheduled moment, and the sent moment once dispatched.
/// </summary>
internal sealed partial class ReminderSchedule
{
    /// <summary>The todo item identifier the reminder is scheduled for.</summary>
    public Guid TodoItemId { get; private set; }

    /// <summary>The scheduled UTC delivery timestamp.</summary>
    public DateTimeOffset RemindAt { get; private set; }

    /// <summary>The UTC timestamp recorded when the reminder was sent, or null while pending.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Schedules the reminder: holds the linked todo item and the scheduled moment.</summary>
    /// <param name="reminderScheduleId">The new reminder schedule identifier.</param>
    /// <param name="todoItemId">The todo item identifier from the Tasks integration event.</param>
    /// <param name="remindAt">The scheduled UTC reminder timestamp.</param>
    private partial void ScheduleReminderBody(ReminderScheduleId reminderScheduleId, Guid todoItemId, DateTimeOffset remindAt)
    {
        if (todoItemId == Guid.Empty)
        {
            throw new ArgumentException("A todo item id is required.", nameof(todoItemId));
        }

        if (remindAt == default)
        {
            throw new ArgumentOutOfRangeException(nameof(remindAt), "The scheduled reminder moment is unset.");
        }

        TodoItemId = todoItemId;
        RemindAt = remindAt;
    }

    /// <summary>Sends the reminder: holds the moment the reminder was dispatched.</summary>
    /// <param name="asOf">The UTC reference timestamp from the host clock.</param>
    private partial void SendDueRemindersBody(DateTimeOffset asOf)
    {
        SentAt = asOf;
    }

    /// <summary>Creates the reminder-schedule-not-found refusal for one reminder schedule identifier.</summary>
    /// <param name="reminderScheduleId">The identifier no reminder schedule carries.</param>
    /// <returns>The refusal.</returns>
    internal static ReminderScheduleNotFoundDomainException NotFound(ReminderScheduleId reminderScheduleId) =>
        new ReminderScheduleNotFoundDomainException(reminderScheduleId);
}

/// <summary>Loads and stages reminder schedules.</summary>
internal interface IReminderScheduleRepository
{
    /// <summary>Loads a reminder schedule by its identifier, or refuses when the schedule is unknown.</summary>
    /// <param name="id">The reminder schedule identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored reminder schedule.</returns>
    /// <exception cref="ReminderScheduleNotFoundDomainException">No reminder schedule carries the identifier.</exception>
    Task<ReminderSchedule> GetByIdAsync(ReminderScheduleId id, CancellationToken cancellationToken = default);

    /// <summary>Stages a reminder schedule into the current commit.</summary>
    /// <param name="reminderSchedule">The reminder schedule.</param>
    void Store(ReminderSchedule reminderSchedule);

    /// <summary>Stages a batch of reminder schedules into the current commit.</summary>
    /// <param name="reminderSchedules">The reminder schedules to stage.</param>
    void StoreRange(IReadOnlyList<ReminderSchedule> reminderSchedules);

    /// <summary>Lists every stored reminder schedule.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Every stored reminder schedule.</returns>
    Task<IReadOnlyList<ReminderSchedule>> ListAllAsync(CancellationToken cancellationToken = default);
}

/// <summary>The reminder-schedule-not-found refusal: no reminder schedule carries the identifier.</summary>
internal sealed class ReminderScheduleNotFoundDomainException : DomainException
{
    /// <summary>Creates the refusal for one reminder schedule identifier.</summary>
    /// <param name="reminderScheduleId">The identifier no reminder schedule carries.</param>
    public ReminderScheduleNotFoundDomainException(ReminderScheduleId reminderScheduleId)
        : base("reminders.reminder-schedule-not-found", $"Reminder schedule '{reminderScheduleId}' was not found.")
    {
    }
}
