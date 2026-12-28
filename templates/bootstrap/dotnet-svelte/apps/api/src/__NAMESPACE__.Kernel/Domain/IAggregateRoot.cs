namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Marker interface identifying an aggregate root that guards its own invariants
///     and records domain events during state transitions.
/// </summary>
public interface IAggregateRoot
{
    /// <summary>
    ///     Domain events raised during the current unit of work.
    /// </summary>
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    /// <summary>
    ///     Clears all recorded domain events after persistence stages them.
    /// </summary>
    void ClearDomainEvents();
}
