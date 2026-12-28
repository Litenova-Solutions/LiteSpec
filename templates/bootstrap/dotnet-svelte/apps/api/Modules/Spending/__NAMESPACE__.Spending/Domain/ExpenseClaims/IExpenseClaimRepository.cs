using __NAMESPACE__.Spending.Contracts.ExpenseClaims;

namespace __NAMESPACE__.Spending.Domain.ExpenseClaims;

/// <summary>
///     Write-side persistence contract for <see cref="ExpenseClaim" /> aggregates.
/// </summary>
internal interface IExpenseClaimRepository
{
    /// <summary>
    ///     Loads an expense claim by its identifier or throws when absent.
    /// </summary>
    /// <param name="id">The expense claim identifier.</param>
    /// <param name="cancellationToken">Cancellation token for the database call.</param>
    /// <returns>The loaded <see cref="ExpenseClaim" /> aggregate.</returns>
    Task<ExpenseClaim> GetByIdAsync(ExpenseClaimId id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Stages an inserted or mutated <see cref="ExpenseClaim" /> in the active unit of work.
    /// </summary>
    /// <param name="claim">The aggregate to stage.</param>
    void Store(ExpenseClaim claim);
}
