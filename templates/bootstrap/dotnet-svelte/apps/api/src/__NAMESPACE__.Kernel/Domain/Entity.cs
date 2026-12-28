using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Base type for domain entities carrying a strongly typed identifier.
/// </summary>
/// <typeparam name="TId">The entity's strongly typed identifier.</typeparam>
public abstract class Entity<TId> : IEntity
    where TId : struct, ITypedId
{
    /// <summary>
    ///     Initializes an entity for persistence reconstruction.
    /// </summary>
    protected Entity()
    {
    }

    /// <summary>
    ///     Initializes an entity with its identity.
    /// </summary>
    /// <param name="id">The entity identifier.</param>
    protected Entity(TId id)
    {
        Id = id;
    }

    /// <summary>
    ///     Strongly typed identifier of the entity.
    /// </summary>
    public TId Id { get; protected set; }
}
