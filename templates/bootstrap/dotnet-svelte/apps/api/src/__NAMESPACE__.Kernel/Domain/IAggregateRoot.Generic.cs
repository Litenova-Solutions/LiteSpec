using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Identifies an aggregate root carrying a strongly typed identifier and domain events.
/// </summary>
/// <typeparam name="TId">The aggregate's strongly typed identifier.</typeparam>
public interface IAggregateRoot<out TId> : IAggregateRoot, IEntity<TId>
    where TId : struct, ITypedId;
