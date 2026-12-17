using System;

namespace LiteSpec.Analyzers.Generation;

/// <summary>One declared refusal on an operation, carrying its wire code, HTTP status, and category.</summary>
/// <follows>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</follows>
internal sealed class OperationRefusalFacts : IEquatable<OperationRefusalFacts>
{
    /// <summary>Initializes a new instance of the <see cref="OperationRefusalFacts" /> class.</summary>
    /// <param name="code">The stable refusal wire code, such as <c>spending.receipt-missing</c>.</param>
    /// <param name="status">The HTTP status code declared on the refusal entry, or 422 when none is declared.</param>
    /// <param name="category">The refusal category declared on the refusal entry, or <c>business</c> when none is declared.</param>
    public OperationRefusalFacts(string code, int status, string category)
    {
        Code = code;
        Status = status;
        Category = category;
    }

    /// <summary>Gets the stable refusal wire code.</summary>
    public string Code { get; }

    /// <summary>Gets the HTTP status code.</summary>
    public int Status { get; }

    /// <summary>Gets the refusal category.</summary>
    public string Category { get; }

    /// <inheritdoc />
    public bool Equals(OperationRefusalFacts? other) =>
        other is not null
        && string.Equals(Code, other.Code, StringComparison.Ordinal)
        && Status == other.Status
        && string.Equals(Category, other.Category, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is OperationRefusalFacts other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(Code);
            hash = hash * 31 + Status.GetHashCode();
            hash = hash * 31 + StringComparer.Ordinal.GetHashCode(Category);
            return hash;
        }
    }
}
