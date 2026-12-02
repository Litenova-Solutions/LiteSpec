using Claimwick.Spending.Contracts.Expenses;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData;

internal sealed record ErasePersonalDataCommand(ExpenseId ExpenseId) : ICommand<ErasePersonalDataCommandResult>;
