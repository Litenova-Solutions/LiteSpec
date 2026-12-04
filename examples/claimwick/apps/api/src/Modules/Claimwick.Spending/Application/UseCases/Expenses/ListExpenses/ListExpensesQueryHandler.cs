using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Inputs;
using LiteBus.Queries.Abstractions;
using Marten;

namespace Claimwick.Spending.Application.UseCases.Expenses.ListExpenses;

/// <implements>use-case/spending.list-expenses</implements>
internal sealed class ListExpensesQueryHandler : IQueryHandler<ListExpensesQuery, ListExpensesQueryResult>
{
    private readonly IQuerySession _session;

    public ListExpensesQueryHandler(IQuerySession session)
    {
        _session = session;
    }

    public async Task<ListExpensesQueryResult> HandleAsync(
        ListExpensesQuery query,
        CancellationToken cancellationToken)
    {
        var summaries = _session.Query<ListExpensesQueryResultSummary>()
            .Where(summary => summary.EmployeeId == query.EmployeeId);

        // The state filter narrows the list to one lifecycle state; without it the list holds every state.
        if (query.State is { Length: > 0 } state)
        {
            summaries = summaries.Where(summary => summary.State == state);
        }

        var expenses = await summaries
            .OrderByDescending(summary => summary.SubmittedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
        return new ListExpensesQueryResult(expenses);
    }
}
