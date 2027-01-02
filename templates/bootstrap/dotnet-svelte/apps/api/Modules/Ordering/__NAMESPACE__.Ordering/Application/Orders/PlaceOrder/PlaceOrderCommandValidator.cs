using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Ordering.Application.Orders.PlaceOrder;

/// <summary>
///     Validates structural inputs for <see cref="PlaceOrderCommand" /> before Domain runs.
/// </summary>
/// <implements>use-case/ordering.place-order#validation</implements>
internal sealed class PlaceOrderCommandValidator : ICommandValidator<PlaceOrderCommand>
{
    /// <inheritdoc />
    public Task<Validity> ValidateAsync(PlaceOrderCommand message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var failures = new List<ValidationFailure>();

        if (string.IsNullOrWhiteSpace(message.Reference))
        {
            failures.Add(new ValidationFailure("Order reference is required.", nameof(message.Reference), "required"));
        }

        if (message.Subtotal <= 0m)
        {
            failures.Add(new ValidationFailure("Order subtotal must be greater than zero.", nameof(message.Subtotal), "range"));
        }

        if (string.IsNullOrWhiteSpace(message.CurrencyCode))
        {
            failures.Add(new ValidationFailure("Currency code is required.", nameof(message.CurrencyCode), "required"));
        }

        return Task.FromResult(failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures));
    }
}
