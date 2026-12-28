using __NAMESPACE__.Kernel.Domain;
using __NAMESPACE__.Ordering.Domain.Orders.Exceptions;

namespace __NAMESPACE__.Ordering.Domain.Orders;

/// <summary>
///     Validated short customer or catalog summary identifying an order.
/// </summary>
internal readonly record struct OrderReference : IValueObject
{
    /// <summary>
    ///     Maximum permitted character length for an order reference.
    /// </summary>
    public const int MaxLength = 160;

    private OrderReference(string value)
    {
        Value = value;
    }

    /// <summary>
    ///     Trimmed non-blank order reference text.
    /// </summary>
    public string Value { get; }

    /// <summary>
    ///     Creates a validated <see cref="OrderReference" /> from caller input.
    /// </summary>
    /// <param name="value">Raw reference text supplied when placing an order.</param>
    /// <returns>The trimmed <see cref="OrderReference" /> value object.</returns>
    /// <exception cref="OrderReferenceInvalidDomainException">
    ///     Thrown when <paramref name="value" /> is blank or exceeds <see cref="MaxLength" /> characters.
    /// </exception>
    public static OrderReference Create(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Length > MaxLength)
        {
            throw new OrderReferenceInvalidDomainException();
        }

        return new OrderReference(trimmed);
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
