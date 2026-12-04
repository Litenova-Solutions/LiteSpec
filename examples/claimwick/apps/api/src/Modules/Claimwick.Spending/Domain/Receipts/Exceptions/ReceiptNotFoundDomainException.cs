using Claimwick.Kernel.Domain;
using Claimwick.Spending.Domain.Receipts.Values;

namespace Claimwick.Spending.Domain.Receipts.Exceptions;

/// <summary>One receipt lookup found nothing for its identity.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-repository-interfaces-in-domain</follows>
internal sealed class ReceiptNotFoundDomainException : DomainException
{
    /// <summary>Creates the rejection for one unknown receipt identity.</summary>
    public ReceiptNotFoundDomainException(ReceiptId id)
        : base($"No receipt with id '{id}'.")
    {
    }

    /// <summary>The stable failure code.</summary>
    public override string Code => "spending.not-found";
}
