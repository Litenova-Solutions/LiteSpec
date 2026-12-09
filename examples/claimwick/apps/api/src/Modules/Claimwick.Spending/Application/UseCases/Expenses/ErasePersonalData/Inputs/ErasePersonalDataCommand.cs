using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Outputs;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Inputs;

internal sealed record ErasePersonalDataCommand(ExpenseId ExpenseId) : ICommand<ErasePersonalDataCommandResult>;
