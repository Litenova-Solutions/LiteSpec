using LiteBus.Queries.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses;

internal sealed record ListExpensesQuery(Guid EmployeeId, string? State) : IQuery<ListExpensesQueryResult>;
