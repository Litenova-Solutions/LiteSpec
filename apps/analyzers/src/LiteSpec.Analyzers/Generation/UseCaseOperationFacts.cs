using System;
using System.Collections.Immutable;
using System.Linq;

namespace LiteSpec.Analyzers.Generation;

/// <summary>Compile-time facts for one use-case operation, emitted into host assemblies so OpenAPI transformers and startup checks need no runtime assembly scan.</summary>
/// <follows>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</follows>
internal sealed class UseCaseOperationFacts : IEquatable<UseCaseOperationFacts>
{
    /// <summary>Initializes a new instance of the <see cref="UseCaseOperationFacts" /> class.</summary>
    /// <param name="operation">The PascalCase operation identifier derived from the use-case name.</param>
    /// <param name="useCaseId">The full use-case record identifier.</param>
    /// <param name="kind">The use-case kind (<c>command</c> or <c>query</c>), or empty when undeclared.</param>
    /// <param name="permissions">The sorted distinct permission identifiers referenced by the access grant.</param>
    /// <param name="refusals">The sorted distinct refusals declared on the use case's results and conflicts.</param>
    /// <param name="invalidates">The sorted distinct query use-case identifiers whose reads intersect this command's writes.</param>
    public UseCaseOperationFacts(
        string operation,
        string useCaseId,
        string kind,
        ImmutableArray<string> permissions,
        ImmutableArray<OperationRefusalFacts> refusals,
        ImmutableArray<string> invalidates)
    {
        Operation = operation;
        UseCaseId = useCaseId;
        Kind = kind;
        Permissions = permissions;
        Refusals = refusals;
        Invalidates = invalidates;
    }

    /// <summary>Gets the PascalCase operation identifier.</summary>
    public string Operation { get; }

    /// <summary>Gets the full use-case record identifier.</summary>
    public string UseCaseId { get; }

    /// <summary>Gets the use-case kind (<c>command</c> or <c>query</c>), or empty.</summary>
    public string Kind { get; }

    /// <summary>Gets the sorted distinct permission identifiers referenced by the access grant.</summary>
    public ImmutableArray<string> Permissions { get; }

    /// <summary>Gets the sorted distinct refusals declared on the use case.</summary>
    public ImmutableArray<OperationRefusalFacts> Refusals { get; }

    /// <summary>Gets the sorted distinct query use-case identifiers invalidated by this command.</summary>
    public ImmutableArray<string> Invalidates { get; }

    /// <inheritdoc />
    public bool Equals(UseCaseOperationFacts? other) =>
        other is not null
        && string.Equals(Operation, other.Operation, StringComparison.Ordinal)
        && string.Equals(UseCaseId, other.UseCaseId, StringComparison.Ordinal)
        && string.Equals(Kind, other.Kind, StringComparison.Ordinal)
        && Permissions.SequenceEqual(other.Permissions)
        && Refusals.SequenceEqual(other.Refusals)
        && Invalidates.SequenceEqual(other.Invalidates);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is UseCaseOperationFacts other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(Operation);
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(UseCaseId);
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(Kind);

            foreach (var permission in Permissions)
            {
                hash = hash * 31 + StringComparer.Ordinal.GetHashCode(permission);
            }

            foreach (var refusal in Refusals)
            {
                hash = hash * 31 + refusal.GetHashCode();
            }

            foreach (var query in Invalidates)
            {
                hash = hash * 31 + StringComparer.Ordinal.GetHashCode(query);
            }

            return hash;
        }
    }
}
