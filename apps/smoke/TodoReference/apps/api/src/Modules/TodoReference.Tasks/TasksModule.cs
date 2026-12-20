using LiteBus.Messaging.Abstractions;
using LiteBus.Outbox.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TodoReference.Tasks.Contracts.TodoItems;
using TodoReference.Tasks.Contracts.TodoListSummaries;
using TodoReference.Tasks.Domain.TodoItems;
using TodoReference.Tasks.Domain.TodoItems.Events;
using TodoReference.Tasks.Domain.TodoLists;
using TodoReference.Tasks.Infrastructure.Messaging;
using TodoReference.Tasks.Infrastructure.Persistence;
using TodoReference.Tasks.Infrastructure.Readers.TodoListSummaries;

namespace TodoReference.Tasks;

/// <summary>
/// Hand-written adapter wiring of the tasks module: the in-memory stores and
/// repositories, the summary reader, and the domain event translator the
/// generated module root calls through its custom adapter hook.
/// </summary>
public sealed partial class TasksModule
{
    /// <summary>Registers the in-memory stores, repositories, summary reader, and translator.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The host configuration.</param>
    partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddSingleton<InMemoryTasksStore>();
        services.AddScoped<ITodoListRepository, InMemoryTodoListRepository>();
        services.AddScoped<ITodoItemRepository, InMemoryTodoItemRepository>();
        services.AddScoped<ITodoItemReadSource, InMemoryTodoItemRepository>();
        services.AddScoped<ITodoListSummaryReader, InMemoryTodoListSummaryReader>();
        services.TryAddScoped<IDomainEventTranslator<TodoItemTodoItemAddedDomainEvent>, TodoItemTodoItemAddedTranslator>();
    }

    /// <summary>Applies the generated outbox decisions: harvest, translation, and contract registration.</summary>
    /// <param name="outbox">The outbox builder.</param>
    public void ContributeOutboxDecisions(OutboxModuleBuilder outbox)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        TasksOutboxWiring.ConfigureGeneratedOutbox(outbox);
    }
}
