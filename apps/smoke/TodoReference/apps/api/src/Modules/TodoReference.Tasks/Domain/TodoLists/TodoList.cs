using System.Threading;
using System.Threading.Tasks;
using TodoReference.Kernel.Domain;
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

    /// <summary>Creates the refusal for a todo list identifier that already exists.</summary>
    /// <param name="id">The identifier a todo list already carries.</param>
    /// <returns>The refusal.</returns>
    internal static TodoListAlreadyExistsDomainException AlreadyExists(TodoListId id) => new(id);

    /// <summary>Creates the refusal for a todo list identifier no todo list carries.</summary>
    /// <param name="id">The identifier no todo list carries.</param>
    /// <returns>The refusal.</returns>
    internal static TodoListNotFoundDomainException NotFound(TodoListId id) => new(id);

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

/// <summary>The todo-list-already-exists refusal: a todo list already carries the identifier.</summary>
internal sealed class TodoListAlreadyExistsDomainException : DomainException
{
    /// <summary>Creates the refusal for one todo list identifier.</summary>
    /// <param name="todoListId">The identifier a todo list already carries.</param>
    public TodoListAlreadyExistsDomainException(TodoListId todoListId)
        : base("tasks.todo-list-already-exists", $"Todo list '{todoListId}' already exists.")
    {
    }
}

/// <summary>The todo-list-not-found refusal: no todo list carries the identifier.</summary>
internal sealed class TodoListNotFoundDomainException : DomainException
{
    /// <summary>Creates the refusal for one todo list identifier.</summary>
    /// <param name="todoListId">The identifier no todo list carries.</param>
    public TodoListNotFoundDomainException(TodoListId todoListId)
        : base("tasks.todo-list-not-found", $"Todo list '{todoListId}' was not found.")
    {
    }
}
