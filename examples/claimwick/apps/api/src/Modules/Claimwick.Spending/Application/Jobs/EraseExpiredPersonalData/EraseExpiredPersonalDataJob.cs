using Claimwick.Spending.Application.UseCases.Expenses.ErasePersonalData.Inputs;
using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Domain.Expenses;
using Claimwick.Spending.Domain.Expenses.States;
using LiteBus.Commands.Abstractions;
using Marten;
using Microsoft.Extensions.Hosting;

namespace Claimwick.Spending.Application.Jobs.EraseExpiredPersonalData;

/// <implements>job/spending.erase-expired-personal-data</implements>
/// <follows>litespec/core/automation#run-at-most-one-use-case-from-a-reaction-or-job</follows>
internal sealed class EraseExpiredPersonalDataJob : BackgroundService
{
    private readonly ICommandMediator _mediator;
    private readonly IQuerySession _session;

    public EraseExpiredPersonalDataJob(ICommandMediator mediator, IQuerySession session)
    {
        _mediator = mediator;
        _session = session;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        foreach (var expenseId in await FindExpiredAsync(stoppingToken))
        {
            await _mediator.SendAsync(new ErasePersonalDataCommand(expenseId), stoppingToken);
        }
    }

    private async Task<IReadOnlyList<ExpenseId>> FindExpiredAsync(CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow.AddYears(-7);
        return await _session.Query<Expense>()
            .Where(expense => expense.State is ExpenseApprovedState && ((ExpenseApprovedState)expense.State).DecidedAt < cutoff
                || expense.State is ExpenseRefusedState && ((ExpenseRefusedState)expense.State).DecidedAt < cutoff
                || expense.State is ExpenseReimbursedState && ((ExpenseReimbursedState)expense.State).ReimbursedAt < cutoff)
            .Select(expense => expense.Id)
            .ToListAsync(cancellationToken);
    }
}
