using System.Collections.Generic;
using LiteBus.Messaging.Abstractions;
using TodoReference.Tasks.Application.UseCases.TodoItems.AddTodoItem.Inputs;

namespace TodoReference.Tasks.Application.UseCases.TodoItems.AddTodoItem;

/// <summary>
/// Hand-written cross-field rules of Add Todo Item: the route todo list
/// identifier is required, so an empty route value fails validation instead of
/// adding an item to no list.
/// </summary>
internal sealed partial class AddTodoItemCommandValidator
{
    /// <summary>Requires the route todo list identifier.</summary>
    /// <param name="message">The message under validation.</param>
    /// <param name="failures">The failure list to append to.</param>
    partial void ValidateCrossFieldRules(AddTodoItemCommand message, List<ValidationFailure> failures)
    {
        if (message.TodoListId == default)
        {
            failures.Add(new ValidationFailure(
                "A todo list id is required.", nameof(message.TodoListId), "required"));
        }
    }
}
