using System.Reflection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Stores one typed identifier as its bare GUID column value, the form a query
/// compares when it filters on the identifier member. The empty GUID reads back
/// as the default identifier, the absent value an optional typed identifier
/// carries, instead of failing the materialization. Entity configurations apply
/// this converter to every required typed identifier property, as
/// <see cref="MoneyValueConverter" /> applies to every money property.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</follows>
public sealed class TypedIdValueConverter<TId> : ValueConverter<TId, Guid>
    where TId : struct, ITypedId
{
    /// <summary>Builds the typed identifier from its GUID value.</summary>
    private static readonly Func<Guid, TId> CreateId = CreateFactory();

    /// <summary>Creates the converter between a typed identifier and its stored GUID.</summary>
    public TypedIdValueConverter()
        : base(
            id => id.Value,
            stored => FromDatabaseValue(stored))
    {
    }

    /// <summary>Creates the converter, for configurations that resolve converters through <c>Create</c>.</summary>
    /// <returns>The converter for the typed identifier.</returns>
    public static TypedIdValueConverter<TId> Create() => new();

    /// <summary>Creates the converter for an optional typed identifier property.</summary>
    /// <returns>The converter between a nullable typed identifier and its stored GUID.</returns>
    public static TypedIdNullableValueConverter<TId> CreateNullable() => new();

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
