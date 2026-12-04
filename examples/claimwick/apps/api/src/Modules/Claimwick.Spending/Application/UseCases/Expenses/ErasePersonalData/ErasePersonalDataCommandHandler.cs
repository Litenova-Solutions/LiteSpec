using Claimwick.Spending.Domain.Expenses;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Inputs;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData;

/// <implements>use-case/spending.erase-personal-data</implements>
internal sealed class ErasePersonalDataCommandHandler : ICommandHandler<ErasePersonalDataCommand, ErasePersonalDataCommandResult>
{
    private readonly IExpenseRepository _expenses;

    public ErasePersonalDataCommandHandler(IExpenseRepository expenses)
    {
        _expenses = expenses;
    }

    public async Task<ErasePersonalDataCommandResult> HandleAsync(
        ErasePersonalDataCommand command,
        CancellationToken cancellationToken)
    {
        var expense = await _expenses.GetByIdAsync(command.ExpenseId, cancellationToken);
        expense.Erase();
        _expenses.Remove(expense);
        return new ErasePersonalDataCommandResult(expense.Id);
    }
}
