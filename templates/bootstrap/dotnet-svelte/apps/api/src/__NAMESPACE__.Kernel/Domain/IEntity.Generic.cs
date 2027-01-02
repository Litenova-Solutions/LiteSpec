using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Identifies a domain entity carrying a strongly typed identifier.
/// </summary>
/// <typeparam name="TId">The entity's strongly typed identifier.</typeparam>
public interface IEntity<out TId> : IEntity
    where TId : struct, ITypedId
{
    /// <summary>
    ///     Strongly typed identifier of the entity.
    /// </summary>
    TId Id { get; }
}
