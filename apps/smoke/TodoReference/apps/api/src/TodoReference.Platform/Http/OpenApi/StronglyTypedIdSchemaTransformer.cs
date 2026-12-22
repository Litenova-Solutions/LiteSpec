using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using TodoReference.Kernel.Values;

namespace TodoReference.Platform.Http.OpenApi;

/// <summary>
/// Names the schemas the OpenAPI document publishes for strongly typed identifiers.
/// A strongly typed identifier publishes under its own type name, with any nullable
/// wrapper removed, so the schema transformer and every consumer of the document
/// agree on the one published name for an identifier type.
/// </summary>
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

/// <summary>
/// Publishes each strongly typed identity as a uuid string naming its identifier type.
/// A nullable identifier publishes the same string shape under the published schema
/// name of its identifier type, so the schema inlines cleanly instead of surfacing
/// as a generated component the exporter cannot name.
/// </summary>
public sealed class StronglyTypedIdSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>The extension that names the strongly typed identifier a schema publishes.</summary>
    private const string IdExtensionName = "x-litespec-id";

    /// <summary>Creates the transformer.</summary>
    public StronglyTypedIdSchemaTransformer()
    {
    }

    /// <summary>Sets the uuid string shape and the identifier extension on each identity schema.</summary>
    /// <param name="schema">The schema to transform.</param>
    /// <param name="context">The transformer context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the transform is done.</returns>
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (!PublishedSchemaNames.TryGetStronglyTypedId(context.JsonTypeInfo?.Type, out var idType) || idType is null)
        {
            return Task.CompletedTask;
        }

        schema.Type = JsonSchemaType.String;
        schema.Format = "uuid";
        schema.Enum = null;
        schema.Properties?.Clear();
        schema.Required?.Clear();
        schema.AllOf = null;
        schema.AnyOf = null;
        schema.OneOf = null;
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>(StringComparer.Ordinal);
        schema.Extensions[IdExtensionName] = new JsonNodeExtension(JsonValue.Create(PublishedSchemaNames.SchemaNameFor(idType))!);
        return Task.CompletedTask;
    }
}
