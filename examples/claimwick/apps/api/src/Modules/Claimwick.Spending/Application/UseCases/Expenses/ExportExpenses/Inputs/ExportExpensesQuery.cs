using LiteBus.Queries.Abstractions;
using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Inputs;

internal sealed record ExportExpensesQuery : IQuery<ExportExpensesQueryResult>;
