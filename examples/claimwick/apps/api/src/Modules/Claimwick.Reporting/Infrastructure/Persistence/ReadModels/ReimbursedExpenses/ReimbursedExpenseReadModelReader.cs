using Claimwick.Reporting.ReadModels.ReimbursedExpenses;
using Marten;

namespace Claimwick.Reporting.Infrastructure.Persistence.ReadModels.ReimbursedExpenses;

/// <summary>Reads the reimbursed expenses from the read session.</summary>
/// <implements>read-model/reporting.reimbursed-expense</implements>
/// <follows>litespec/core/backend-application#read-another-modules-state-through-a-read-model</follows>
internal sealed class ReimbursedExpenseReadModelReader : IReimbursedExpenseReadModelReader
{
    private readonly IQuerySession _session;

    public ReimbursedExpenseReadModelReader(IQuerySession session)
    {
        _session = session;
    }

    public async Task<IReadOnlyList<ReimbursedExpenseReadModel>> ListAsync(CancellationToken cancellationToken) =>
        await _session.Query<ReimbursedExpenseReadModel>()
            .OrderByDescending(expense => expense.ReimbursedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
}
