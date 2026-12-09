using Claimwick.Kernel.Values;

namespace Claimwick.Spending.Domain.ReminderPreferences.Values;

/// <summary>One reminder preference identity: the manager the preference belongs to. Each manager holds at most one preference, so the preference carries its manager as its identity, a version 7 Guid the caller supplies.</summary>
internal readonly record struct ReminderPreferenceId : IStronglyTypedId, IParsable<ReminderPreferenceId>
{
    private ReminderPreferenceId(Guid value)
    {
        Value = value;
    }

    /// <summary>The Guid value.</summary>
    public Guid Value { get; }

    /// <summary>Builds the identity from a Guid, refusing an empty one.</summary>
    public static ReminderPreferenceId From(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A reminder preference identity must not be empty.", nameof(value));
        }

        return new ReminderPreferenceId(value);
    }

    /// <summary>Parses the identity from route or query text.</summary>
    public static ReminderPreferenceId Parse(string value, IFormatProvider? provider) =>
        From(Guid.Parse(value));

    /// <summary>Tries to parse the identity from route or query text.</summary>
    public static bool TryParse(
        string? value,
        IFormatProvider? provider,
        out ReminderPreferenceId result)
    {
        if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
        {
            result = new ReminderPreferenceId(parsed);
            return true;
        }

        result = default;
        return false;
    }

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}
