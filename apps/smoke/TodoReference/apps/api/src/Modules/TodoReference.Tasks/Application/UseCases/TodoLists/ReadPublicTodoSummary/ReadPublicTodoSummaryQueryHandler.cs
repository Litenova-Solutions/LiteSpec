using System.Threading;
using System.Threading.Tasks;
using LiteBus.Queries.Abstractions;
using TodoReference.Tasks.Application.UseCases.TodoLists.ReadPublicTodoSummary.Inputs;
using TodoReference.Tasks.Application.UseCases.TodoLists.ReadPublicTodoSummary.Outputs;
using TodoReference.Tasks.Contracts.TodoListSummaries;
using TodoReference.Tasks.Domain.TodoLists;

namespace TodoReference.Tasks.Application.UseCases.TodoLists.ReadPublicTodoSummary;

/// <summary>
/// Hand-written handler of Read Public Todo Summary: reads the projected
/// summary of one todo list through the summary reader, refusing a todo list
/// no store carries.
/// </summary>
/// <implements>use-case/tasks.read-public-todo-summary</implements>
internal sealed class ReadPublicTodoSummaryQueryHandler : IQueryHandler<ReadPublicTodoSummaryQuery, ReadPublicTodoSummaryQueryResult>
{
    /// <summary>The summary reader the handler reads through.</summary>
    private readonly ITodoListSummaryReader _summaryReader;

    /// <summary>Initializes a new instance of the <see cref="ReadPublicTodoSummaryQueryHandler" /> class.</summary>
    /// <param name="summaryReader">The summary reader the handler reads through.</param>
    public ReadPublicTodoSummaryQueryHandler(ITodoListSummaryReader summaryReader)
    {
        _summaryReader = summaryReader ?? throw new ArgumentNullException(nameof(summaryReader));
    }

    /// <inheritdoc />
    public async Task<ReadPublicTodoSummaryQueryResult> HandleAsync(ReadPublicTodoSummaryQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var summary = await _summaryReader.FindByIdAsync(query.TodoListId, cancellationToken).ConfigureAwait(false);
        if (summary is null)
        {
            throw TodoList.NotFound(query.TodoListId);
        }

        return new ReadPublicTodoSummaryQueryResult(summary.TodoListId, summary.Title, summary.TotalItems);
    }
}
