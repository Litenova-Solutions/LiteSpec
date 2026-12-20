using LiteBus.Auditing.Abstractions;
using LiteBus.Commands.Abstractions;
using TodoReference.Platform.Http;
using TodoReference.Tasks.Application.UseCases.TodoLists.CreateTodoList.Inputs;
using TodoReference.Tasks.Application.UseCases.TodoLists.CreateTodoList.Outputs;
using TodoReference.Tasks.Domain.TodoLists;

namespace TodoReference.Tasks.Application.UseCases.TodoLists.CreateTodoList;

/// <summary>
/// Hand-written handler of Create Todo List: refuses a duplicate todo list
/// identifier, creates the list for the verified session account, and supplies
/// the runtime audit reason the declaration leaves to the handler.
/// </summary>
/// <implements>use-case/tasks.create-todo-list</implements>
internal sealed class CreateTodoListCommandHandler : ICommandHandler<CreateTodoListCommand, CreateTodoListCommandResult>
{
    /// <summary>The todo-list store the handler loads and stages.</summary>
    private readonly ITodoListRepository _todoListRepository;

    /// <summary>The verified session the endpoint binder supplied.</summary>
    private readonly VerifiedSession _session;

    /// <summary>The audit scope the handler pushes the runtime reason onto.</summary>
    private readonly IAuditScope _audit;

    /// <summary>Initializes a new instance of the <see cref="CreateTodoListCommandHandler" /> class.</summary>
    /// <param name="todoListRepository">The todo-list store the handler loads and stages.</param>
    /// <param name="session">The verified session the endpoint binder supplied.</param>
    /// <param name="audit">The audit scope the handler pushes the runtime reason onto.</param>
    public CreateTodoListCommandHandler(ITodoListRepository todoListRepository, VerifiedSession session, IAuditScope audit)
    {
        _todoListRepository = todoListRepository ?? throw new ArgumentNullException(nameof(todoListRepository));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
    }

    /// <summary>Handles the message: refuses a duplicate identifier, creates the todo list, and stages it.</summary>
    /// <param name="command">The command to handle.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The command result.</returns>
    public async Task<CreateTodoListCommandResult> HandleAsync(CreateTodoListCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await _todoListRepository.FindByIdAsync(command.TodoListId, cancellationToken).ConfigureAwait(false) is not null)
        {
            throw TodoList.AlreadyExists(command.TodoListId);
        }

        var todoList = TodoList.CreateTodoList(command.TodoListId, _session.ActingAccountId, command.Title);
        _todoListRepository.Store(todoList);
        _audit.WithReason($"Todo list '{command.Title}' created by '{_session.ActingAccountId}'.");

        return new CreateTodoListCommandResult(todoList.Id, todoList.State.Code);
    }
}
