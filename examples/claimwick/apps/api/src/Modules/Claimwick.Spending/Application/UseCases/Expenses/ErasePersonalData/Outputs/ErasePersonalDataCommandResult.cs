using Claimwick.Spending.Contracts.Expenses;

namespace Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Outputs;

internal sealed record ErasePersonalDataCommandResult(ExpenseId ExpenseId);
