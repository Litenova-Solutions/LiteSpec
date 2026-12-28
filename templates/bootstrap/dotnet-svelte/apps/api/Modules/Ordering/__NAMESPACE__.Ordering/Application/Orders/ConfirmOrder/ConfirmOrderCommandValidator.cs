using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Ordering.Application.Orders.ConfirmOrder;

/// <summary>
///     Validates structural inputs for <see cref="ConfirmOrderCommand" /> before Domain runs.
/// </summary>
/// <implements>use-case/ordering.confirm-order#validation</implements>
internal sealed class ConfirmOrderCommandValidator : ICommandValidator<ConfirmOrderCommand>
{
    /// <inheritdoc />
    public Task<Validity> ValidateAsync(ConfirmOrderCommand message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.OrderId.Value == Guid.Empty)
        {
            return Task.FromResult(Validity.Invalid([new ValidationFailure("OrderId is required.", nameof(message.OrderId), "required")]));
        }

        return Task.FromResult(Validity.Valid);
    }
}
