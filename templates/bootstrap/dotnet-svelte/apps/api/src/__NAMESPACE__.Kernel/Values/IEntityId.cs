namespace __NAMESPACE__.Kernel.Values;

/// <summary>
///     Contract for a strongly typed, span-parsable entity identifier backed by a single non-empty UUID.
/// </summary>
/// <typeparam name="TSelf">The concrete identifier value type.</typeparam>
public interface IEntityId<TSelf> : ITypedId, ISpanParsable<TSelf>, IEquatable<TSelf>
    where TSelf : struct, IEntityId<TSelf>
{
    /// <summary>
    ///     Allocates a new time-ordered UUIDv7 identifier.
    /// </summary>
    /// <returns>The newly created identifier.</returns>
    static abstract TSelf New();

    /// <summary>
    ///     Reconstructs an identifier from an existing non-empty UUID.
    /// </summary>
    /// <param name="value">The non-empty UUID value.</param>
    /// <returns>The validated identifier.</returns>
    static abstract TSelf From(Guid value);
}
