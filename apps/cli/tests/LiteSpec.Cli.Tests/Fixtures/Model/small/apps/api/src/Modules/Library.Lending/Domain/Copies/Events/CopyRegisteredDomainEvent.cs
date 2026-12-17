namespace Library.Lending.Domain.Copies.Events;

/// <implements>domain-event/copy.copy-registered</implements>
public sealed record CopyRegisteredDomainEvent(Guid CopyId, string Shelf) : IDomainEvent;
