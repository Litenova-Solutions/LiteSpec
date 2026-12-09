namespace Library.Lending.Domain.Holds.Events;

/// <implements>domain-event/hold.hold-canceled</implements>
public sealed record HoldCanceledDomainEvent(Guid HoldId) : IDomainEvent;
