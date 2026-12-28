using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Ordering.Contracts.Orders;

/// <summary>
///     Strongly typed unique identifier for an <c>Order</c> aggregate.
/// </summary>
public readonly record struct OrderId : ITypedId, IParsable<OrderId>
{
    private OrderId(Guid value)
    {
        Value = value;
    }

    /// <inheritdoc />
    public Guid Value { get; }

    /// <summary>
    ///     Allocates a new time-ordered UUIDv7 order identifier.
    /// </summary>
    /// <returns>The newly created <see cref="OrderId" />.</returns>
    public static OrderId New() => new(Guid.CreateVersion7());

    /// <summary>
    ///     Reconstructs an <see cref="OrderId" /> from an existing non-empty UUID.
    /// </summary>
    /// <param name="value">The non-empty UUID value.</param>
    /// <returns>The validated <see cref="OrderId" />.</returns>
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
    public static bool TryParse(string? s, IFormatProvider? provider, out OrderId result)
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
