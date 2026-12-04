using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Outputs;
using Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses.Inputs;
using Claimwick.Spending.Domain.Expenses;
using Claimwick.Spending.Domain.Expenses.States;
using LiteBus.Queries.Abstractions;
using Marten;

namespace Claimwick.Spending.Application.UseCases.Expenses.ExportExpenses;

/// <implements>use-case/spending.export-expenses</implements>
internal sealed class ExportExpensesQueryHandler : IQueryHandler<ExportExpensesQuery, ExportExpensesQueryResult>
{
    private readonly IQuerySession _session;

    public ExportExpensesQueryHandler(IQuerySession session)
    {
        _session = session;
    }

    public async Task<ExportExpensesQueryResult> HandleAsync(
        ExportExpensesQuery query,
        CancellationToken cancellationToken)
    {
        var approved = await _session.Query<Expense>()
            .Where(expense => expense.State is ExpenseApprovedState)
            .ToListAsync(cancellationToken);
        Expense.RequireApprovedForExport(approved.Count);

        var rows = new List<ExportExpensesQueryResultRow>();

        foreach (var expense in approved)
        {
            var state = (ExpenseApprovedState)expense.State;
            rows.Add(new ExportExpensesQueryResultRow(
                expense.Id,
                expense.Total.Amount,
                expense.Total.Currency,
                state.ApprovedBy,
                state.DecidedAt));
        }

        return new ExportExpensesQueryResult(rows);
    }
}
