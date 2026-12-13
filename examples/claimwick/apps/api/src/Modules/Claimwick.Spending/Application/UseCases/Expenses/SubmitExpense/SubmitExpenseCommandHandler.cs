using Claimwick.Kernel.Values;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;
using Claimwick.Spending.Domain.Expenses;
using Claimwick.Spending.Domain.Policies;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense;

/// <implements>use-case/spending.submit-expense</implements>
internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
{
    private readonly IExpenseRepository _expenses;
    private readonly IPolicyRepository _policies;

    public SubmitExpenseCommandHandler(IExpenseRepository expenses, IPolicyRepository policies)
    {
        _expenses = expenses;
        _policies = policies;
    }

    public async Task<SubmitExpenseCommandResult> HandleAsync(
        SubmitExpenseCommand command,
        CancellationToken cancellationToken)
    {
        var policy = await _policies.GetForGuardAsync(cancellationToken);
        var input = new SubmitExpenseInput(
            command.EmployeeId,
            command.Description,
            Money.Create(command.Amount, command.Currency),
            command.ReceiptId,
            policy.ReceiptThreshold,
            command.SubmittedAt);
        var expense = Expense.Submit(command.ExpenseId, input);
        _expenses.Store(expense);
        return new SubmitExpenseCommandResult(expense.Id);
    }
}
