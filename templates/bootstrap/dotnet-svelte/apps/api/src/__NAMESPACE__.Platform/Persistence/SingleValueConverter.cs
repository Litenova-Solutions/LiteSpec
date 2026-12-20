using System.Reflection;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Converts one typed identifier to and from one database value, the single-value
/// shape generated store configuration applies to identifier columns and to outbox
/// payload members. The GUID form stores the bare GUID a query compares, and the
/// empty GUID reads back as the default identifier: a Marten document or an outbox
/// envelope staged before its identifier exists deserializes cleanly instead of
/// failing the materialization.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</follows>
/// <typeparam name="TId">The typed identifier.</typeparam>
/// <typeparam name="TDbValue">The stored database value.</typeparam>
public sealed class SingleValueConverter<TId, TDbValue>
    where TId : struct, ITypedId
    where TDbValue : struct
{
    /// <summary>Builds the typed identifier from its GUID value.</summary>
    private static readonly Func<Guid, TId> CreateId = CreateFactory();

    private readonly Func<TId, TDbValue> _toDatabase;
    private readonly Func<TDbValue, TId> _fromDatabase;

    /// <summary>Creates the converter between a typed identifier and its stored value.</summary>
    /// <param name="toDatabase">Writes the typed identifier as its stored value.</param>
    /// <param name="fromDatabase">Reads the typed identifier from its stored value.</param>
    public SingleValueConverter(Func<TId, TDbValue> toDatabase, Func<TDbValue, TId> fromDatabase)
    {
        _toDatabase = toDatabase ?? throw new ArgumentNullException(nameof(toDatabase));
        _fromDatabase = fromDatabase ?? throw new ArgumentNullException(nameof(fromDatabase));
    }

    /// <summary>Creates the converter between a typed identifier and its stored GUID.</summary>
    /// <returns>The converter for the typed identifier.</returns>
    public static SingleValueConverter<TId, Guid> Create() =>
        new(id => id.Value, stored => FromDatabaseValue(stored));

    /// <summary>Writes one typed identifier as its stored value.</summary>
    /// <param name="value">The typed identifier.</param>
    /// <returns>The stored database value.</returns>
    public TDbValue ConvertToDatabase(TId value) => _toDatabase(value);

    /// <summary>Reads one typed identifier from its stored value, reading the empty GUID as the default identifier.</summary>
    /// <param name="value">The stored database value.</param>
    /// <returns>The typed identifier, or the default identifier for the empty GUID.</returns>
    public TId ConvertFromDatabase(TDbValue value)
    {
        if (typeof(TDbValue) == typeof(Guid)
            && EqualityComparer<TDbValue>.Default.Equals(value, default))
        {
            return default;
        }

        return _fromDatabase(value);
    }

    /// <summary>Reads one stored GUID as its typed identifier, reading the empty GUID as the default identifier.</summary>
    /// <param name="stored">The stored GUID value.</param>
    /// <returns>The typed identifier, or the default identifier for the empty GUID.</returns>
    internal static TId FromDatabaseValue(Guid stored) =>
        stored == Guid.Empty ? default : CreateId(stored);

    /// <summary>
    /// Finds how to build the typed identifier: its public static <c>From(Guid)</c>
    /// factory when it declares one, otherwise its GUID constructor, public or not.
    /// </summary>
    /// <returns>The builder of the typed identifier.</returns>
    private static Func<Guid, TId> CreateFactory()
    {
        var from = typeof(TId).GetMethod(
            "From",
            BindingFlags.Public | BindingFlags.Static,
            null,
            [typeof(Guid)],
            null);

        if (from is not null && typeof(TId).IsAssignableFrom(from.ReturnType))
        {
            return value =>
            {
                try
                {
                    return (TId)from.Invoke(null, [value])!;
                }
                catch (TargetInvocationException exception) when (exception.InnerException is ArgumentException)
                {
                    throw new InvalidOperationException(
                        $"A stored '{typeof(TId).Name}' holds no usable GUID value.",
                        exception.InnerException);
                }
            };
        }

        var constructor = typeof(TId).GetConstructor(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            [typeof(Guid)],
            null)
            ?? throw new InvalidOperationException(
                $"The typed identifier '{typeof(TId).Name}' has no 'From(Guid)' factory and no constructor taking its GUID value.");

        return value => (TId)constructor.Invoke([value]);
    }
}
