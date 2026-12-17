using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using __NAMESPACE__.Kernel.Values;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes each strongly typed identity as a uuid string naming its identifier type.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class TypedIdSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>The extension that names the strongly typed identifier a schema publishes.</summary>
    private const string IdExtensionName = "x-litespec-id";

    /// <summary>Creates the transformer.</summary>
    public TypedIdSchemaTransformer()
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

        var type = context.JsonTypeInfo?.Type;
        if (type is null || !typeof(ITypedId).IsAssignableFrom(type))
        {
            return Task.CompletedTask;
        }

        schema.Type = JsonSchemaType.String;
        schema.Format = "uuid";
        schema.Enum = null;
        schema.Properties?.Clear();
        schema.Required?.Clear();
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>(StringComparer.Ordinal);
        schema.Extensions[IdExtensionName] = new JsonNodeExtension(JsonValue.Create(type.Name)!);
        return Task.CompletedTask;
    }
}
