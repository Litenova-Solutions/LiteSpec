using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using LiteBus.Messaging.Abstractions;
using TodoReference.Reminders.Domain.ReminderSchedules;
using TodoReference.Reminders.Domain.ReminderSchedules.Identifiers;

namespace TodoReference.Reminders.Infrastructure.Persistence.ReminderSchedules;

/// <summary>
/// The in-memory reminder-schedule repository of the smoke host: stages reminder
/// schedules into the singleton store and hands the domain events each staged
/// aggregate raised to the mediation collector.
/// </summary>
internal sealed class InMemoryReminderScheduleRepository : IReminderScheduleRepository
{
    private readonly ReminderScheduleStore _store;
    private readonly IDomainEventCollector? _collector;

    /// <summary>Creates the repository over the shared reminder-schedule store.</summary>
    /// <param name="store">The singleton reminder-schedule store.</param>
    /// <param name="collector">The mediation-scoped domain event collector, when a mediation owns this scope.</param>
    public InMemoryReminderScheduleRepository(ReminderScheduleStore store, IDomainEventCollector? collector = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _collector = collector;
    }

    /// <inheritdoc />
    public Task<ReminderSchedule> GetByIdAsync(ReminderScheduleId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _store.Items.TryGetValue(id, out var reminderSchedule)
            ? Task.FromResult(reminderSchedule)
            : throw ReminderSchedule.NotFound(id);
    }

    /// <inheritdoc />
    public void Store(ReminderSchedule reminderSchedule)
    {
        ArgumentNullException.ThrowIfNull(reminderSchedule);
        _store.Items[reminderSchedule.Id] = reminderSchedule;
        foreach (var domainEvent in reminderSchedule.DrainDomainEvents())
        {
            _collector?.Collect(domainEvent);
        }
    }

    /// <inheritdoc />
    public void StoreRange(IReadOnlyList<ReminderSchedule> reminderSchedules)
    {
        ArgumentNullException.ThrowIfNull(reminderSchedules);
        foreach (var reminderSchedule in reminderSchedules)
        {
            Store(reminderSchedule);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ReminderSchedule>> ListAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<ReminderSchedule>>(_store.Items.Values.ToList());
    }

    /// <summary>The singleton store every scoped reminder-schedule repository shares.</summary>
    internal sealed class ReminderScheduleStore
    {
        /// <summary>Creates the store.</summary>
        public ReminderScheduleStore()
        {
        }

        /// <summary>Every stored reminder schedule by its identifier.</summary>
        internal ConcurrentDictionary<ReminderScheduleId, ReminderSchedule> Items { get; } = new();
    }
}
