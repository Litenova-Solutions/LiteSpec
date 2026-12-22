using Library.Lending.Domain.Holds.Events;

namespace Library.Lending.Domain.Holds;

/// <implements>aggregate/lending.hold</implements>
public sealed partial class Hold : AggregateRoot<Guid>
{
    public Guid Id { get; init; }

    /// <implements>use-case/lending.place-hold</implements>
    public void Place()
    {
        RaiseDomainEvent(new HoldPlacedDomainEvent(Id, Guid.Empty, Guid.Empty));
    }

    /// <implements>use-case/lending.cancel-hold</implements>
    public void Cancel()
    {
        RaiseDomainEvent(new HoldCanceledDomainEvent(Id));
    }
}
