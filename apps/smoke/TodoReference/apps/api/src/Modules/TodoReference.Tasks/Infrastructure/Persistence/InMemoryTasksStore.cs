using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LiteBus.Messaging.Abstractions;
using TodoReference.Kernel.Domain;
using TodoReference.Tasks.Contracts.TodoItems;
using TodoReference.Tasks.Contracts.TodoListSummaries;
using TodoReference.Tasks.Domain.TodoItems;
using TodoReference.Tasks.Domain.TodoItems.Events;
using TodoReference.Tasks.Domain.TodoItems.Identifiers;
using TodoReference.Tasks.Domain.TodoLists;
using TodoReference.Tasks.Domain.TodoLists.Identifiers;
using TodoReference.Tasks.ReadModels.TodoListSummaries;

namespace TodoReference.Tasks.Infrastructure.Persistence
{
    /// <summary>
    /// The singleton in-memory store of the smoke host: every stored todo list and
    /// todo item, the plain summary projection of each stored todo list, and the
    /// stored-item count each summary reads its total from.
    /// </summary>
    internal sealed class InMemoryTasksStore
    {
        /// <summary>Creates the store.</summary>
        public InMemoryTasksStore()
        {
        }

        /// <summary>Every stored todo list by its identifier.</summary>
        internal ConcurrentDictionary<TodoListId, TodoList> TodoLists { get; } = new();

        /// <summary>Every stored todo item by its identifier.</summary>
        internal ConcurrentDictionary<TodoItemId, TodoItem> TodoItems { get; } = new();

        /// <summary>The plain summary projection of every stored todo list by its identifier.</summary>
        internal ConcurrentDictionary<TodoListId, TodoListSummary> Summaries { get; } = new();

        /// <summary>The stored-item count of every todo list by its identifier.</summary>
        internal ConcurrentDictionary<TodoListId, int> ItemCounts { get; } = new();

        /// <summary>Writes the plain summary projection of one stored todo list.</summary>
        /// <param name="todoList">The todo list that was stored.</param>
        public void RecordTodoListStored(TodoList todoList)
        {
            ArgumentNullException.ThrowIfNull(todoList);
            Summaries[todoList.Id] = new TodoListSummary(
                todoList.Id,
                ItemCounts.GetValueOrDefault(todoList.Id),
                todoList.Title);
        }

        /// <summary>Counts one newly stored todo item and refreshes its todo list summary projection when one exists.</summary>
        /// <param name="todoItem">The todo item that was stored.</param>
        public void RecordTodoItemStored(TodoItem todoItem)
        {
            ArgumentNullException.ThrowIfNull(todoItem);
            var totalItems = ItemCounts.AddOrUpdate(todoItem.TodoListId, 1, (_, count) => count + 1);
            if (Summaries.TryGetValue(todoItem.TodoListId, out var summary))
            {
                Summaries[todoItem.TodoListId] = new TodoListSummary(summary.TodoListId, totalItems, summary.Title);
            }
        }
    }
    /// <summary>
    /// The in-memory todo-list repository of the smoke host: stages todo lists into
    /// the shared store, rejecting an identifier a stored list already carries, and
    /// hands the domain events each staged aggregate raised to the mediation collector.
    /// </summary>
    internal sealed class InMemoryTodoListRepository : ITodoListRepository
    {
        private readonly InMemoryTasksStore _store;
        private readonly IDomainEventCollector? _collector;

        /// <summary>Creates the repository over the shared store.</summary>
        /// <param name="store">The singleton store.</param>
        /// <param name="collector">The mediation-scoped domain event collector, when a mediation owns this scope.</param>
        public InMemoryTodoListRepository(InMemoryTasksStore store, IDomainEventCollector? collector = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _collector = collector;
        }

        /// <inheritdoc />
        public Task<TodoList?> FindByIdAsync(TodoListId id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_store.TodoLists.TryGetValue(id, out var todoList) ? todoList : null);
        }

        /// <inheritdoc />
        public void Store(TodoList todoList)
        {
            ArgumentNullException.ThrowIfNull(todoList);
            if (!_store.TodoLists.TryAdd(todoList.Id, todoList))
            {
                throw TodoList.AlreadyExists(todoList.Id);
            }

            _store.RecordTodoListStored(todoList);
            foreach (var domainEvent in todoList.DrainDomainEvents())
            {
                _collector?.Collect(domainEvent);
            }
        }
    }
    /// <summary>
    /// The in-memory todo-item repository and read source of the smoke host: stages
    /// todo items into the shared store and hands the domain events each staged
    /// aggregate raised to the mediation collector, which the outbox stages into
    /// the commit.
    /// </summary>
    internal sealed class InMemoryTodoItemRepository : ITodoItemRepository, ITodoItemReadSource
    {
        private readonly InMemoryTasksStore _store;
        private readonly IDomainEventCollector? _collector;
        private readonly TimeProvider _timeProvider;

        /// <summary>Creates the repository over the shared store.</summary>
        /// <param name="store">The singleton store.</param>
        /// <param name="timeProvider">The clock that stamps dispatch times onto staged domain events.</param>
        /// <param name="collector">The mediation-scoped domain event collector, when a mediation owns this scope.</param>
        public InMemoryTodoItemRepository(InMemoryTasksStore store, TimeProvider timeProvider, IDomainEventCollector? collector = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
            _collector = collector;
        }

        /// <inheritdoc />
        public Task<TodoItem> GetByIdAsync(TodoItemId id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return _store.TodoItems.TryGetValue(id, out var todoItem)
                ? Task.FromResult(todoItem)
                : throw TodoItem.NotFound(id);
        }

        /// <inheritdoc />
        public void Store(TodoItem todoItem)
        {
            ArgumentNullException.ThrowIfNull(todoItem);
            if (todoItem.StagedDomainEvents.Count > 0 && _collector is null)
            {
                throw new InvalidOperationException("Storing a todo item that raised domain events requires a domain event collector.");
            }

            var isNew = _store.TodoItems.TryAdd(todoItem.Id, todoItem);
            if (!isNew)
            {
                _store.TodoItems[todoItem.Id] = todoItem;
            }

            if (isNew)
            {
                _store.RecordTodoItemStored(todoItem);
            }

            foreach (var domainEvent in todoItem.DrainDomainEvents())
            {
                _collector!.Collect(Stamp(domainEvent));
            }
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<TodoItem>> ListByTodoListAsync(
            TodoListId todoListId,
            int minPriority,
            IReadOnlyList<string>? tags,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = _store.TodoItems.Values
                .Where(candidate => candidate.TodoListId == todoListId && candidate.Priority >= minPriority)
                .Where(candidate => CarriesEveryTag(candidate, tags))
                .OrderBy(candidate => candidate.Priority)
                .ThenBy(candidate => candidate.Title, StringComparer.Ordinal)
                .ToList();
            return Task.FromResult<IReadOnlyList<TodoItem>>(matches);
        }

        /// <summary>Answers whether a todo item carries every requested tag.</summary>
        /// <param name="candidate">The todo item under test.</param>
        /// <param name="tags">The requested tags, or null for no tag filter.</param>
        /// <returns>True when the item carries every requested tag.</returns>
        private static bool CarriesEveryTag(TodoItem candidate, IReadOnlyList<string>? tags)
        {
            if (tags is null || tags.Count == 0)
            {
                return true;
            }

            if (candidate.Tags is null)
            {
                return false;
            }

            return tags.All(tag => candidate.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>Stamps the dispatch time onto a staged added event that carries none.</summary>
        /// <param name="domainEvent">The staged domain event.</param>
        /// <returns>The event to hand to the collector.</returns>
        private IDomainEvent Stamp(IDomainEvent domainEvent) =>
            domainEvent is TodoItemAddedDomainEvent added && added.OccurredAt == default
                ? TodoItem.StampOccurredAt(added, _timeProvider.GetUtcNow())
                : domainEvent;
    }
}

namespace TodoReference.Tasks.Infrastructure.Readers.TodoListSummaries
{
    using TodoReference.Tasks.Infrastructure.Persistence;

    /// <summary>
    /// The in-memory todo-list-summary reader of the smoke host: reads the plain
    /// summary projection the shared store writes when a todo list or one of its
    /// todo items is stored.
    /// </summary>
    internal sealed class InMemoryTodoListSummaryReader : ITodoListSummaryReader
    {
        private readonly InMemoryTasksStore _store;

        /// <summary>Creates the reader over the shared store.</summary>
        /// <param name="store">The singleton store.</param>
        public InMemoryTodoListSummaryReader(InMemoryTasksStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <inheritdoc />
        public Task<TodoListSummary?> FindByIdAsync(TodoListId id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_store.Summaries.TryGetValue(id, out var summary) ? summary : null);
        }
    }
}
