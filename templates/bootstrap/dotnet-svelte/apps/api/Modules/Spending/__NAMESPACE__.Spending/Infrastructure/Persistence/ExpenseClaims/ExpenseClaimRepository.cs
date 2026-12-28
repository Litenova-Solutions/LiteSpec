using LitePersist.Abstractions.Sessions;
using __NAMESPACE__.Spending.Contracts.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Exceptions;

namespace __NAMESPACE__.Spending.Infrastructure.Persistence.ExpenseClaims;

/// <summary>
///     LitePersist write-side repository for <see cref="ExpenseClaim" /> aggregates.
/// </summary>
internal sealed class ExpenseClaimRepository : IExpenseClaimRepository
{
    private readonly IWriteSession _session;

    /// <summary>
    ///     Creates a repository over the active LitePersist write session.
    /// </summary>
    /// <param name="session">The active write session.</param>
    public ExpenseClaimRepository(IWriteSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
    }

    /// <inheritdoc />
    public async Task<ExpenseClaim> GetByIdAsync(ExpenseClaimId id, CancellationToken cancellationToken = default) =>
        await _session.FindAsync<ExpenseClaim>(id.Value, cancellationToken).ConfigureAwait(false)
        ?? throw new ExpenseClaimNotFoundDomainException();

    /// <inheritdoc />
    public void Store(ExpenseClaim claim) => _session.Store(claim);
}
