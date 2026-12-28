using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;

namespace __NAMESPACE__.Ordering.Application.Orders.RefundOrder;

/// <summary>
///     Validates structural inputs for <see cref="RefundOrderCommand" /> before Domain runs.
/// </summary>
/// <implements>use-case/ordering.refund-order#validation</implements>
internal sealed class RefundOrderCommandValidator : ICommandValidator<RefundOrderCommand>
{
    /// <inheritdoc />
    public Task<Validity> ValidateAsync(RefundOrderCommand message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var failures = new List<ValidationFailure>();

        if (message.OrderId.Value == Guid.Empty)
        {
            failures.Add(new ValidationFailure("OrderId is required.", nameof(message.OrderId), "required"));
        }

        if (message.Amount <= 0m)
        {
            failures.Add(new ValidationFailure("Refund amount must be greater than zero.", nameof(message.Amount), "range"));
        }

        return Task.FromResult(failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures));
    }
}
