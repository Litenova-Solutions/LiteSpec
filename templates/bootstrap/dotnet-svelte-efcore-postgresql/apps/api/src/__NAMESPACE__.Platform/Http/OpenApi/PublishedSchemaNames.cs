using System;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>
/// Names the schemas the OpenAPI document publishes for strongly typed identifiers.
/// A strongly typed identifier publishes under its own type name, with any nullable
/// wrapper removed, so the schema transformer and every consumer of the document
/// agree on the one published name for an identifier type.
/// </summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
public static class PublishedSchemaNames
{
    /// <summary>Answers whether a type is a strongly typed identifier, unwrapping a nullable identifier to its identifier type.</summary>
    /// <param name="type">The type to test, or null when the schema carries no type.</param>
    /// <param name="idType">The strongly typed identifier type when the test succeeds, otherwise null.</param>
    /// <returns>True when the type is a strongly typed identifier or a nullable form of one.</returns>
    public static bool TryGetStronglyTypedId(Type? type, out Type? idType)
    {
        var underlying = type is null ? null : Nullable.GetUnderlyingType(type) ?? type;
        if (underlying is not null && typeof(ITypedId).IsAssignableFrom(underlying))
        {
            idType = underlying;
            return true;
        }

        idType = null;
        return false;
    }

    /// <summary>Gets the published schema name of a type: its own name with any nullable wrapper removed.</summary>
    /// <param name="type">The type to name.</param>
    /// <returns>The published schema name of the type.</returns>
    public static string SchemaNameFor(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return (Nullable.GetUnderlyingType(type) ?? type).Name;
    }

    /// <summary>Answers whether a published schema name names the schema of one type.</summary>
    /// <param name="schemaName">The published schema name to test, or null when the schema carries no name.</param>
    /// <param name="type">The type whose published name applies.</param>
    /// <returns>True when the name is the published schema name of the type.</returns>
    public static bool IsPublishedSchemaName(string? schemaName, Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return string.Equals(schemaName, SchemaNameFor(type), StringComparison.Ordinal);
    }
}
