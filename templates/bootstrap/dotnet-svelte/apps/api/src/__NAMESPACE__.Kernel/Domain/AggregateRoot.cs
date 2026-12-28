using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Base class for an aggregate root carrying a strongly typed identifier and domain events.
/// </summary>
/// <typeparam name="TId">The aggregate's strongly typed identifier.</typeparam>
public abstract class AggregateRoot<TId> : Entity<TId>, IAggregateRoot
    where TId : struct, ITypedId
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>
    ///     Initializes an aggregate for persistence reconstruction.
    /// </summary>
    protected AggregateRoot()
    {
    }

    /// <summary>
    ///     Initializes a new aggregate with its identity.
    /// </summary>
    /// <param name="id">The aggregate identifier.</param>
    protected AggregateRoot(TId id)
        : base(id)
    {
    }

    /// <inheritdoc />
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <inheritdoc />
    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }

    /// <summary>
    ///     Records a business fact completed by a domain state transition.
    /// </summary>
    /// <param name="domainEvent">The domain event to record.</param>
    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }
}
