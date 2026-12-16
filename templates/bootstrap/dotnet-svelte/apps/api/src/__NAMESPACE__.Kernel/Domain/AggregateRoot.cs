using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
/// The root of an aggregate. Carries the typed identifier and the domain events
/// the last domain call raised; the handler drains them after staging.
/// </summary>
/// <typeparam name="TId">The aggregate's identifier type.</typeparam>
public abstract class AggregateRoot<TId> : IAggregateRootEvents
    where TId : struct, ITypedId
{
    private List<IDomainEvent>? _domainEvents;

    /// <summary>Creates a root with its identifier.</summary>
    protected AggregateRoot(TId id)
    {
        Id = id;
    }

    /// <summary>Creates a root the store materializes without a constructor call.</summary>
    protected AggregateRoot()
    {
    }

    /// <summary>The aggregate identifier.</summary>
    public TId Id { get; protected set; }

    /// <summary>The domain events the last domain call raised, not yet translated.</summary>
    public IReadOnlyCollection<IDomainEvent> StagedDomainEvents => Events;

    /// <summary>
    /// The staged events, created on first use: a store that materializes the
    /// root without running a constructor leaves the backing field unset, and
    /// the first read or raise initializes it instead of failing.
    /// </summary>
    private List<IDomainEvent> Events => _domainEvents ??= [];

    /// <summary>
    /// Removes and returns every staged domain event. Called by the outbox harvester,
    /// which stages them into the same commit as the aggregate change.
    /// </summary>
    public IReadOnlyList<IDomainEvent> DrainDomainEvents()
    {
        var drained = Events.ToList();
        Events.Clear();
        return drained;
    }

    /// <summary>Raises a domain event from a domain method that already validated.</summary>
    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        Events.Add(domainEvent);
    }
}
