using Claimwick.Reporting.ReadModels.ReimbursedExpenses;
using Marten;

namespace Claimwick.Reporting.Infrastructure.Persistence.ReadModels.ReimbursedExpenses;

/// <summary>Reads the reimbursed expenses from the read session.</summary>
/// <implements>read-model/reporting.reimbursed-expense</implements>
/// <follows>litespec/core/backend-application#read-another-modules-state-through-a-read-model</follows>
internal sealed class ReimbursedExpenseReader : IReimbursedExpenseReader
{
    private readonly IQuerySession _session;

    public ReimbursedExpenseReader(IQuerySession session)
    {
        _session = session;
    }

    public async Task<IReadOnlyList<ReimbursedExpense>> ListAsync(CancellationToken cancellationToken) =>
        await _session.Query<ReimbursedExpense>()
            .OrderByDescending(expense => expense.ReimbursedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
}
