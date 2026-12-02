using LiteBus.Queries.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses;

internal sealed record ExportExpensesQuery : IQuery<ExportExpensesQueryResult>;
