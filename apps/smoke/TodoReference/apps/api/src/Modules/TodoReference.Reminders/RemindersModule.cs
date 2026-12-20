using LiteBus.Commands;
using LiteBus.Outbox.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TodoReference.Reminders.Application.Jobs.SendDueReminders;
using TodoReference.Reminders.Application.Jobs.SyncReminderInbox;
using TodoReference.Reminders.Domain.ReminderSchedules;
using TodoReference.Reminders.Infrastructure.Persistence.ReminderSchedules;

namespace TodoReference.Reminders;

/// <summary>
/// Hand-written adapter wiring of the reminders module: the in-memory store and
/// repository, the fan-out worker registration, the recurring send job, and
/// the generated outbox decisions the generated module root calls through its
/// custom adapter hook.
/// </summary>
public sealed partial class RemindersModule
{
    /// <summary>Registers the in-memory store, the repository, and the sync worker.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddSingleton<InMemoryReminderScheduleRepository.ReminderScheduleStore>();
        services.AddScoped<IReminderScheduleRepository, InMemoryReminderScheduleRepository>();
        SyncReminderInboxSchedule.Register<SyncReminderInboxJob>(services);
    }

    /// <summary>Registers the send-due-reminders recurring job (now registered automatically by generated RemindersModuleWiring.AddRecurringJobs).</summary>
    /// <param name="commands">The command module builder.</param>
    public void ContributeRecurringJobs(CommandModuleBuilder commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
    }

    /// <summary>Applies the generated outbox decisions: reaction retry policies.</summary>
    /// <param name="outbox">The outbox builder.</param>
    public void ContributeOutboxDecisions(OutboxModuleBuilder outbox)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        RemindersOutboxWiring.ConfigureGeneratedOutbox(outbox);
    }
}
