using LiteBus.Queries.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Inputs;

internal sealed record ListExpensesQuery(Guid EmployeeId, string? State) : IQuery<ListExpensesQueryResult>;
