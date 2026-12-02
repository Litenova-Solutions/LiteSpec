using LiteBus.Queries.Abstractions;

namespace Claimwick.Reporting.Application.UseCases.ListReimbursedExpenses;

internal sealed record ListReimbursedExpensesQuery : IQuery<ListReimbursedExpensesQueryResult>;
