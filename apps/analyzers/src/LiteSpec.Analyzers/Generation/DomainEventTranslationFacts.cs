using System;
using System.Collections.Immutable;
using System.Linq;

namespace LiteSpec.Analyzers.Generation;

/// <summary>One domain event translated into one or more contract events (module events or integration events).</summary>
/// <follows>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</follows>
internal sealed class DomainEventTranslationFacts : IEquatable<DomainEventTranslationFacts>
{
    /// <summary>Initializes a new instance of the <see cref="DomainEventTranslationFacts" /> class.</summary>
    /// <param name="domainEventId">The source domain-event identifier.</param>
    /// <param name="contractEventIds">The sorted distinct module-event and integration-event identifiers translating this domain event.</param>
    public DomainEventTranslationFacts(string domainEventId, ImmutableArray<string> contractEventIds)
    {
        DomainEventId = domainEventId;
        ContractEventIds = contractEventIds;
    }

    /// <summary>Gets the source domain-event identifier.</summary>
    public string DomainEventId { get; }

    /// <summary>Gets the sorted distinct translated contract-event identifiers.</summary>
    public ImmutableArray<string> ContractEventIds { get; }

    /// <inheritdoc />
    public bool Equals(DomainEventTranslationFacts? other) =>
        other is not null
        && string.Equals(DomainEventId, other.DomainEventId, StringComparison.Ordinal)
        && ContractEventIds.SequenceEqual(other.ContractEventIds);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DomainEventTranslationFacts other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(DomainEventId);

            foreach (var contractId in ContractEventIds)
            {
                hash = hash * 31 + StringComparer.Ordinal.GetHashCode(contractId);
            }

            return hash;
        }
    }
}
