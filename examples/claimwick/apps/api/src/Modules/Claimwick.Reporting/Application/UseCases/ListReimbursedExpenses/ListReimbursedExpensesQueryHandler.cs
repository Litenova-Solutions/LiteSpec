using Claimwick.Reporting.ReadModels.ReimbursedExpenses;
using Claimwick.Spending.Contracts.Expenses.ReadExpense;
using LiteBus.Queries.Abstractions;

namespace Claimwick.Reporting.Application.UseCases.ListReimbursedExpenses;

/// <implements>use-case/reporting.list-reimbursed-expenses</implements>
/// <follows>litespec/core/backend-architecture#give-each-use-case-its-own-models</follows>
internal sealed class ListReimbursedExpensesQueryHandler : IQueryHandler<ListReimbursedExpensesQuery, ListReimbursedExpensesQueryResult>
{
    private readonly IReimbursedExpenseReader _readModel;
    private readonly IQueryMediator _queries;

    public ListReimbursedExpensesQueryHandler(IReimbursedExpenseReader readModel, IQueryMediator queries)
    {
        _readModel = readModel;
        _queries = queries;
    }

    public async Task<ListReimbursedExpensesQueryResult> HandleAsync(
        ListReimbursedExpensesQuery query,
        CancellationToken cancellationToken)
    {
        var expenses = await _readModel.ListAsync(cancellationToken);
        var confirmed = new List<ReimbursedExpense>();

        foreach (var expense in expenses)
        {
            if (await _queries.QueryAsync(new ReadExpenseQuery(expense.Id), cancellationToken) is not null)
            {
                confirmed.Add(expense);
            }
        }

        return new ListReimbursedExpensesQueryResult(confirmed);
    }
}
