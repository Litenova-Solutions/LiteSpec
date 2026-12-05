using Claimwick.Spending.Domain.Receipts.Values;
using Claimwick.Spending.Domain.Receipts;
using Claimwick.Spending.Domain.Receipts.Exceptions;
using Marten;

namespace Claimwick.Spending.Infrastructure.Persistence.Receipts;

/// <summary>Loads and stages receipts through the scoped document session.</summary>
/// <implements>aggregate/spending.receipt</implements>
internal sealed class ReceiptRepository : IReceiptRepository
{
    private readonly IDocumentSession _session;

    public ReceiptRepository(IDocumentSession session)
    {
        _session = session;
    }

    public async Task<Receipt> GetByIdAsync(ReceiptId id, CancellationToken cancellationToken)
    {
        var receipt = await _session.LoadAsync<Receipt>(id, cancellationToken);
        return receipt ?? throw new ReceiptNotFoundDomainException(id);
    }

    public void Store(Receipt receipt)
    {
        _session.Store(receipt);
    }

    public void Remove(Receipt receipt)
    {
        _session.Delete(receipt);
    }
}
