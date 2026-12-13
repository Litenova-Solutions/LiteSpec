using Claimwick.Spending.Contracts.Expenses.ReadExpense.Inputs;
using Claimwick.Spending.Contracts.Expenses.ReadExpense.Outputs;
using Claimwick.Spending.Domain.Expenses;
using Claimwick.Spending.Domain.Expenses.States;
using LiteBus.Queries.Abstractions;
using Marten;

namespace Claimwick.Spending.Application.UseCases.Expenses.ReadExpense;

/// <implements>use-case/spending.read-expense</implements>
internal sealed class ReadExpenseQueryHandler : IQueryHandler<ReadExpenseQuery, ReadExpenseQueryResult?>
{
    private readonly IQuerySession _session;

    public ReadExpenseQueryHandler(IQuerySession session)
    {
        _session = session;
    }

    public async Task<ReadExpenseQueryResult?> HandleAsync(
        ReadExpenseQuery query,
        CancellationToken cancellationToken)
    {
        var expense = await _session.Query<Expense>()
            .Where(expense => expense.Id == query.ExpenseId)
            .FirstOrDefaultAsync(cancellationToken);
        return expense is null
            ? null
            : new ReadExpenseQueryResult(expense.Id, expense.Description, StateName(expense.State), expense.Total, expense.SubmittedAt, ApprovalOf(expense.State));
    }

    private static ReadExpenseQueryResultApproval? ApprovalOf(ExpenseState state) => state switch
    {
        ExpenseApprovedState approved => new(approved.DecidedAt, approved.ApprovedBy),
        _ => null,
    };

    private static string StateName(ExpenseState state) => state switch
    {
        ExpenseSubmittedState => "Submitted",
        ExpenseApprovedState => "Approved",
        ExpenseRefusedState => "Refused",
        ExpenseReimbursedState => "Reimbursed",
        ExpenseErasedState => "Erased",
        _ => throw new InvalidOperationException($"Unknown expense state '{state.GetType().Name}'."),
    };
}
