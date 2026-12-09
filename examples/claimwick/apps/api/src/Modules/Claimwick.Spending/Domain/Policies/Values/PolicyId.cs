using Claimwick.Kernel.Values;

namespace Claimwick.Spending.Domain.Policies.Values;

/// <summary>One policy identity: a version 7 Guid the caller supplies.</summary>
internal readonly record struct PolicyId : IStronglyTypedId, IParsable<PolicyId>
{
    private PolicyId(Guid value)
    {
        Value = value;
    }

    /// <summary>The Guid value.</summary>
    public Guid Value { get; }

    /// <summary>Builds the identity from a Guid, refusing an empty one.</summary>
    public static PolicyId From(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A policy identity must not be empty.", nameof(value));
        }

        return new PolicyId(value);
    }

    /// <summary>Parses the identity from route or query text.</summary>
    public static PolicyId Parse(string value, IFormatProvider? provider) =>
        From(Guid.Parse(value));

    /// <summary>Tries to parse the identity from route or query text.</summary>
    public static bool TryParse(
        string? value,
        IFormatProvider? provider,
        out PolicyId result)
    {
        if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
        {
            result = new PolicyId(parsed);
            return true;
        }

        result = default;
        return false;
    }

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}
