using System.Threading;
using System.Threading.Tasks;
using TodoReference.Tasks.Domain.TodoLists.Exceptions;
using TodoReference.Tasks.Domain.TodoLists.Identifiers;

namespace TodoReference.Tasks.Domain.TodoLists;

/// <summary>
/// Hand-written behavior of the todo-list aggregate: the create body the
/// generated part declares, holding the acting account and the display title.
/// </summary>
internal sealed partial class TodoList
{
    /// <summary>The account that created the todo list.</summary>
    public Guid ActingAccountId { get; private set; }

    /// <summary>The display title of the todo list.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Creates the todo-list-already-exists refusal.</summary>
    /// <returns>The refusal.</returns>
    internal static TodoListAlreadyExistsDomainException AlreadyExists() => new();

    /// <summary>Creates the todo-list-not-found refusal.</summary>
    /// <returns>The refusal.</returns>
    internal static TodoListNotFoundDomainException NotFound() => new();

    /// <summary>Creates the todo-list: holds the acting account and the display title.</summary>
    /// <param name="todoListId">The client-supplied or generated todo list identifier.</param>
    /// <param name="actingAccountId">The authenticated caller account resolved from the HTTP session.</param>
    /// <param name="title">The display title of the todo list.</param>
    private partial void CreateTodoListBody(TodoListId todoListId, Guid actingAccountId, string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("A todo list title is required.", nameof(title));
        }

        ActingAccountId = actingAccountId;
        Title = title;
    }
}

/// <summary>Loads and stages todo lists.</summary>
internal interface ITodoListRepository
{
    /// <summary>Loads a todo list by its identifier, or null when no todo list carries it.</summary>
    /// <param name="id">The todo list identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored todo list, or null when missing.</returns>
    Task<TodoList?> FindByIdAsync(TodoListId id, CancellationToken cancellationToken = default);

    /// <summary>Stages a todo list into the current commit.</summary>
    /// <param name="todoList">The todo list.</param>
    void Store(TodoList todoList);
}
