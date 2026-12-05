using Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Outputs;
using LiteBus.Queries.Abstractions;

namespace Claimwick.Reporting.Application.UseCases.Module.ListReimbursedExpenses.Inputs;

internal sealed record ListReimbursedExpensesQuery : IQuery<ListReimbursedExpensesQueryResult>;
