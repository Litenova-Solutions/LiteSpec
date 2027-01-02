namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Identifies an aggregate root that guards its own invariants
///     and records domain events during state transitions.
/// </summary>
public interface IAggregateRoot : IEntity
{
    /// <summary>
    ///     Domain events raised during the current unit of work.
    /// </summary>
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    /// <summary>
    ///     Clears all recorded domain events after persistence stages them.
    /// </summary>
    void ClearDomainEvents();

    /// <summary>
    ///     Returns a snapshot of all recorded domain events and clears the internal buffer.
    /// </summary>
    /// <returns>The drained domain events in the order they were raised.</returns>
    IReadOnlyList<IDomainEvent> DrainDomainEvents();
}
