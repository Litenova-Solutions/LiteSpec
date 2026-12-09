using Claimwick.Spending.Domain.Receipts.Values;

namespace Claimwick.Spending.Domain.Receipts;

/// <summary>Loads and stages receipts; queries read through the read session instead.</summary>
internal interface IReceiptRepository
{
    /// <summary>Loads one receipt by its identity, refusing an unknown one.</summary>
    Task<Receipt> GetByIdAsync(ReceiptId id, CancellationToken cancellationToken);

    /// <summary>Stages a new or changed receipt for the pipeline's one commit.</summary>
    void Store(Receipt receipt);

    /// <summary>Removes one receipt with the personal data it holds.</summary>
    void Remove(Receipt receipt);
}
