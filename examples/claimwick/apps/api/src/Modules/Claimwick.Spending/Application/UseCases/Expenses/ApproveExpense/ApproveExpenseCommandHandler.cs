using Claimwick.Spending.Domain.Expenses;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense.Inputs;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ApproveExpense;

/// <implements>use-case/spending.approve-expense</implements>
internal sealed class ApproveExpenseCommandHandler : ICommandHandler<ApproveExpenseCommand, ApproveExpenseCommandResult>
{
    private readonly IExpenseRepository _expenses;

    public ApproveExpenseCommandHandler(IExpenseRepository expenses)
    {
        _expenses = expenses;
    }

    public async Task<ApproveExpenseCommandResult> HandleAsync(
        ApproveExpenseCommand command,
        CancellationToken cancellationToken)
    {
        var expense = await _expenses.GetByIdAsync(command.ExpenseId, cancellationToken);
        expense.Approve(command.ApproverId, command.HandledAt);
        _expenses.Store(expense);
        return new ApproveExpenseCommandResult(expense.Id);
    }
}
