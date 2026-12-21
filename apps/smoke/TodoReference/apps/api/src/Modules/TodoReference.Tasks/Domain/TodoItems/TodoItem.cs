using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TodoReference.Kernel.Domain;
using TodoReference.Tasks.Domain.TodoItems.Events;
using TodoReference.Tasks.Domain.TodoItems.Identifiers;
using TodoReference.Tasks.Domain.TodoLists.Identifiers;

namespace TodoReference.Tasks.Domain.TodoItems;

/// <summary>
/// Hand-written behavior of the todo-item aggregate: the add and complete
/// bodies the generated part declares, holding the item fields and raising the
/// added event the integration translation consumes.
/// </summary>
internal sealed partial class TodoItem
{
    /// <summary>The parent todo list identifier.</summary>
    public TodoListId TodoListId { get; private set; }

    /// <summary>The todo item title.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Numeric priority from 1 to 5.</summary>
    public int Priority { get; private set; }

    /// <summary>Optional tags attached to the task.</summary>
    public IReadOnlyList<string>? Tags { get; private set; }

    /// <summary>Optional member identifier recorded on completion; null when omitted or empty.</summary>
    public Guid? AssignedMemberId { get; private set; }

    /// <summary>The UTC timestamp persisted when the item enters the Completed state.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Creates the refusal for a todo item identifier no todo item carries.</summary>
    /// <param name="id">The identifier no todo item carries.</param>
    /// <returns>The refusal.</returns>
    internal static TodoItemNotFoundDomainException NotFound(TodoItemId id) => new(id);

    /// <summary>Adds the todo item: holds its fields and raises the added domain event.</summary>
    /// <param name="todoListId">The target todo list identifier.</param>
    /// <param name="todoItemId">The new todo item identifier.</param>
    /// <param name="title">The todo item title.</param>
    /// <param name="priority">Numeric priority from 1 to 5.</param>
    /// <param name="tags">Optional list of tags for grouping items.</param>
    private partial void AddTodoItemBody(TodoListId todoListId, TodoItemId todoItemId, string title, int priority, IReadOnlyList<string>? tags)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("A todo item title is required.", nameof(title));
        }

        if (priority < 1 || priority > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(priority), "The todo item priority must be between 1 and 5.");
        }

        TodoListId = todoListId;
        Title = title;
        Priority = priority;
        Tags = tags is null ? null : [.. tags];
        // The generated factory passes no clock reading; the persistence adapter stamps the dispatch time.
        RaiseDomainEvent(new TodoItemAddedDomainEvent(
            todoItemId.Value,
            todoListId.Value,
            title,
            priority,
            default));
    }

    /// <summary>Stamps the dispatch time onto an added event raised without a clock reading.</summary>
    /// <param name="added">The staged added domain event.</param>
    /// <param name="occurredAt">The UTC timestamp from the host clock.</param>
    /// <returns>The added event carrying the dispatch timestamp.</returns>
    internal static TodoItemAddedDomainEvent StampOccurredAt(TodoItemAddedDomainEvent added, DateTimeOffset occurredAt) =>
        new(
            added.TodoItemId,
            added.TodoListId,
            added.Title,
            added.Priority,
            occurredAt);

    /// <summary>Completes the todo item: holds the optional assigned member and the completion timestamp.</summary>
    /// <param name="assignedMemberId">Optional member identifier recorded on completion; may be omitted or empty.</param>
    /// <param name="completedAt">The completion UTC timestamp from the host clock.</param>
    private partial void CompleteTodoItemBody(Guid? assignedMemberId, DateTimeOffset completedAt)
    {
        AssignedMemberId = assignedMemberId is null || assignedMemberId == Guid.Empty ? null : assignedMemberId;
        CompletedAt = completedAt;
    }
}

/// <summary>Loads and stages todo items.</summary>
internal interface ITodoItemRepository
{
    /// <summary>Loads a todo item by its identifier, or refuses when the item is unknown.</summary>
    /// <param name="id">The todo item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored todo item.</returns>
    /// <exception cref="TodoItemNotFoundDomainException">No todo item carries the identifier.</exception>
    Task<TodoItem> GetByIdAsync(TodoItemId id, CancellationToken cancellationToken = default);

    /// <summary>Stages a todo item into the current commit.</summary>
    /// <param name="todoItem">The todo item.</param>
    void Store(TodoItem todoItem);

    /// <summary>Lists the todo items of one todo list at or above a priority, carrying every requested tag.</summary>
    /// <param name="todoListId">The parent todo list identifier.</param>
    /// <param name="minPriority">The minimum priority to include.</param>
    /// <param name="tags">The requested tags, or null for no tag filter.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The matching todo items in priority then title order.</returns>
    Task<IReadOnlyList<TodoItem>> ListByTodoListAsync(
        TodoListId todoListId,
        int minPriority,
        IReadOnlyList<string>? tags,
        CancellationToken cancellationToken = default);
}

/// <summary>The todo-item-not-found refusal: no todo item carries the identifier.</summary>
internal sealed class TodoItemNotFoundDomainException : DomainException
{
    /// <summary>Creates the refusal for one todo item identifier.</summary>
    /// <param name="todoItemId">The identifier no todo item carries.</param>
    public TodoItemNotFoundDomainException(TodoItemId todoItemId)
        : base("tasks.todo-item-not-found", $"Todo item '{todoItemId}' was not found.")
    {
    }
}
