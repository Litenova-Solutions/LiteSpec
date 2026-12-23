using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// Stores one optional typed identifier as its nullable bare GUID column value.
/// A stored database null reads back as no identifier, while the empty GUID reads
/// back as the default identifier, the absent value the optional identifier
/// carries. Entity configurations apply this converter to every optional typed
/// identifier property.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</follows>
public sealed class TypedIdNullableValueConverter<TId> : ValueConverter<TId?, Guid?>
    where TId : struct, ITypedId
{
    /// <summary>Creates the converter between an optional typed identifier and its stored GUID.</summary>
    public TypedIdNullableValueConverter()
        : base(
            id => id.HasValue ? id.Value.Value : null,
            stored => stored.HasValue ? TypedIdValueConverter<TId>.FromDatabaseValue(stored.Value) : null)
    {
    }

    /// <summary>Creates the converter, for configurations that resolve converters through <c>Create</c>.</summary>
    /// <returns>The converter for the optional typed identifier.</returns>
    public static TypedIdNullableValueConverter<TId> Create() => new();
}
