using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Base type for domain entities carrying a strongly typed identifier with identity equality.
/// </summary>
/// <typeparam name="TId">The entity's strongly typed identifier.</typeparam>
public abstract class Entity<TId> : IEntity<TId>, IEquatable<Entity<TId>>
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
    /// <param name="id">The non-empty entity identifier.</param>
    protected Entity(TId id)
    {
        if (id.Value == Guid.Empty || id.Equals(default(TId)))
        {
            throw new ArgumentException("Entity identifier cannot be empty.", nameof(id));
        }

        Id = id;
    }

    /// <summary>
    ///     Strongly typed identifier of the entity.
    /// </summary>
    public TId Id { get; protected init; }

    /// <inheritdoc />
    public bool Equals(Entity<TId>? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (GetType() != other.GetType())
        {
            return false;
        }

        return EqualityComparer<TId>.Default.Equals(Id, other.Id);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is Entity<TId> other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(GetType(), Id);

    /// <summary>Returns true when both entities share the same runtime type and identifier.</summary>
    /// <param name="left">The left entity.</param>
    /// <param name="right">The right entity.</param>
    /// <returns>True when equal by identity; otherwise false.</returns>
    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>Returns true when the entities differ by runtime type or identifier.</summary>
    /// <param name="left">The left entity.</param>
    /// <param name="right">The right entity.</param>
    /// <returns>True when not equal by identity; otherwise false.</returns>
    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);
}
