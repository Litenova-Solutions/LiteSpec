using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LiteBus.Queries.Abstractions;
using TodoReference.Tasks.Application.UseCases.TodoItems.ListTodoItems.Inputs;
using TodoReference.Tasks.Application.UseCases.TodoItems.ListTodoItems.Outputs;
using TodoReference.Tasks.Contracts.TodoItems;
using TodoReference.Tasks.Domain.TodoItems;

namespace TodoReference.Tasks.Contracts.TodoItems
{
    /// <summary>Reads the todo items of one todo list for query handlers.</summary>
    internal interface ITodoItemReadSource
    {
        /// <summary>Lists the todo items of one todo list at or above a priority, carrying every requested tag.</summary>
        /// <param name="todoListId">The parent todo list identifier.</param>
        /// <param name="minPriority">The minimum priority to include.</param>
        /// <param name="tags">The requested tags, or null for no tag filter.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The matching todo items in priority then title order.</returns>
        Task<IReadOnlyList<TodoItem>> ListByTodoListAsync(
            TodoReference.Tasks.Domain.TodoLists.Identifiers.TodoListId todoListId,
            int minPriority,
            IReadOnlyList<string>? tags,
            CancellationToken cancellationToken = default);
    }
}

namespace TodoReference.Tasks.Application.UseCases.TodoItems.ListTodoItems
{

/// <summary>
/// Hand-written handler of List Todo Items: reads the stored todo items of one
/// todo list at or above the requested priority, carrying every requested tag,
/// and returns them as result rows.
/// </summary>
/// <implements>use-case/tasks.list-todo-items</implements>
internal sealed class ListTodoItemsQueryHandler : IQueryHandler<ListTodoItemsQuery, ListTodoItemsQueryResult>
{
    /// <summary>The todo-item read source the handler reads.</summary>
    private readonly ITodoItemReadSource _todoItemReadSource;

    /// <summary>Initializes a new instance of the <see cref="ListTodoItemsQueryHandler" /> class.</summary>
    /// <param name="todoItemReadSource">The todo-item read source the handler reads.</param>
    public ListTodoItemsQueryHandler(ITodoItemReadSource todoItemReadSource)
    {
        _todoItemReadSource = todoItemReadSource ?? throw new ArgumentNullException(nameof(todoItemReadSource));
    }

    /// <inheritdoc />
    public async Task<ListTodoItemsQueryResult> HandleAsync(ListTodoItemsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var todoItems = await _todoItemReadSource.ListByTodoListAsync(query.TodoListId, query.MinPriority, query.Tags, cancellationToken).ConfigureAwait(false);

        var rows = new List<ListTodoItemsQueryResultItemRow>(todoItems.Count);
        foreach (var todoItem in todoItems)
        {
            rows.Add(new ListTodoItemsQueryResultItemRow(todoItem.Id, todoItem.Title, todoItem.Priority, todoItem.Tags));
        }

        return new ListTodoItemsQueryResult(rows);
    }
}
}
