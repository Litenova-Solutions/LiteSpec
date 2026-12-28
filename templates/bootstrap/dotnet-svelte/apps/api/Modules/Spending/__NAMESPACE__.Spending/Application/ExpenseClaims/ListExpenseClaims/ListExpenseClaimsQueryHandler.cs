using LiteBus.Queries.Abstractions;
using LitePersist.Abstractions.Sessions;
using __NAMESPACE__.Spending.Domain.ExpenseClaims;
using __NAMESPACE__.Spending.Domain.ExpenseClaims.Receipts;

namespace __NAMESPACE__.Spending.Application.ExpenseClaims.ListExpenseClaims;

/// <summary>
///     Streams expense claims directly through the LitePersist read session ordered newest first.
/// </summary>
/// <implements>use-case/spending.list-expense-claims</implements>
internal sealed class ListExpenseClaimsQueryHandler : IStreamQueryHandler<ListExpenseClaimsQuery, ListExpenseClaimsQueryResult>
{
    private readonly IReadSession _readSession;

    /// <summary>
    ///     Creates a new <see cref="ListExpenseClaimsQueryHandler" /> instance.
    /// </summary>
    /// <param name="readSession">LitePersist read session.</param>
    public ListExpenseClaimsQueryHandler(IReadSession readSession)
    {
        ArgumentNullException.ThrowIfNull(readSession);
        _readSession = readSession;
    }

    /// <inheritdoc />
    public IAsyncEnumerable<ListExpenseClaimsQueryResult> StreamAsync(
        ListExpenseClaimsQuery query,
        CancellationToken cancellationToken = default) =>
        _readSession.Query<ExpenseClaim>()
            .OrderByDescending(static c => c.DraftedAt)
            .StreamAsync(cancellationToken)
            .Select(static c => new ListExpenseClaimsQueryResult
            {
                ClaimId = c.Id,
                Title = c.Title.Value,
                Amount = c.Amount,
                ReceiptReference = c.Receipt is ExpenseClaimReceiptAttached attached ? attached.Reference : string.Empty,
                State = c.State.Code,
                DraftedAt = c.DraftedAt,
            });
}
