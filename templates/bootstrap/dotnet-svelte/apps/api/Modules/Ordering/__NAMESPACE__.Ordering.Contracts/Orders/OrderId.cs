using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Ordering.Contracts.Orders;

/// <summary>
///     Strongly typed unique identifier for an <c>Order</c> aggregate.
/// </summary>
public readonly record struct OrderId : IEntityId<OrderId>
{
    private OrderId(Guid value)
    {
        Value = value;
    }

    /// <inheritdoc />
    public Guid Value { get; }

    /// <inheritdoc />
    public static OrderId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public static OrderId From(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("OrderId cannot be empty.", nameof(value));
        }

        return new OrderId(value);
    }

    /// <inheritdoc />
    public static OrderId Parse(string s, IFormatProvider? provider) =>
        TryParse(s, provider, out var result)
            ? result
            : throw new FormatException($"'{s}' is not a valid OrderId.");

    /// <inheritdoc />
    public static bool TryParse(string? s, IFormatProvider? provider, out OrderId result) =>
        TryParse(s.AsSpan(), provider, out result);

    /// <inheritdoc />
    public static OrderId Parse(ReadOnlySpan<char> s, IFormatProvider? provider) =>
        TryParse(s, provider, out var result)
            ? result
            : throw new FormatException($"'{s}' is not a valid OrderId.");

    /// <inheritdoc />
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out OrderId result)
    {
        if (Guid.TryParse(s, provider, out var parsed) && parsed != Guid.Empty)
        {
            result = new OrderId(parsed);
            return true;
        }

        result = default;
        return false;
    }

    /// <inheritdoc />
    public override string ToString() => Value.ToString("D");
}
