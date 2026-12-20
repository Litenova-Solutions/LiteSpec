using TodoReference.Kernel.Values;

namespace TodoReference.Kernel.Domain
{
    /// <summary>
    /// A fact an aggregate root raised about a change it made. The root keeps each raised
    /// event until the outbox stages them into the commit with the change.
    /// </summary>
    public interface IDomainEvent;

    /// <summary>
    /// The domain events an aggregate root holds, readable without its identifier
    /// type. The outbox harvester receives each stored aggregate as an object and
    /// reads and clears its events through this surface.
    /// </summary>
    public interface IAggregateRootEvents
    {
        /// <summary>The domain events the last domain call raised, not yet staged.</summary>
        IReadOnlyCollection<IDomainEvent> StagedDomainEvents { get; }

        /// <summary>Removes and returns every staged domain event.</summary>
        IReadOnlyList<IDomainEvent> DrainDomainEvents();
    }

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

        /// <summary>Removes and returns every staged domain event.</summary>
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

    /// <summary>
    /// A refused domain operation. Each subclass carries exactly one refusal code,
    /// and no two subclasses return one code.
    /// </summary>
    public abstract class DomainException : Exception
    {
        /// <summary>Creates a refusal with its code and a message for logs, never for clients.</summary>
        protected DomainException(string code, string message)
            : base(message)
        {
            Code = code;
        }

        /// <summary>The refusal code, such as tasks.todo-list-already-exists.</summary>
        public string Code { get; }
    }
}

namespace TodoReference.Kernel.Messaging
{
    /// <summary>
    /// An integration event published across a module boundary with primitive
    /// fields. Each event carries the message identity the publisher minted and
    /// the published name of its contract, so transports and reactions agree on
    /// both without reading the concrete event type.
    /// </summary>
    public interface IIntegrationEvent
    {
        /// <summary>The message identity the integration event carries across the boundary.</summary>
        Guid MessageId { get; }

        /// <summary>The name the integration event publishes.</summary>
        string PublishedName { get; }
    }
}
