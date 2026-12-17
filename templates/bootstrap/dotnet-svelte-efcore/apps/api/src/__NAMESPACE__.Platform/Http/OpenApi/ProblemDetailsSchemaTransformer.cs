using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes problem details with its standard members typed and its extension members open.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class ProblemDetailsSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>Creates the transformer.</summary>
    public ProblemDetailsSchemaTransformer()
    {
    }

    /// <summary>Sets the standard problem members on each problem details schema.</summary>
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
        if (type is null || !typeof(ProblemDetails).IsAssignableFrom(type))
        {
            return Task.CompletedTask;
        }

        schema.Type = JsonSchemaType.Object;
        schema.Format = null;
        schema.Enum = null;
        schema.Properties ??= new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal);
        schema.Properties.Clear();
        schema.Properties["type"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uri" };
        schema.Properties["title"] = new OpenApiSchema { Type = JsonSchemaType.String };
        schema.Properties["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int32" };
        schema.Properties["detail"] = new OpenApiSchema { Type = JsonSchemaType.String };
        schema.Properties["instance"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uri" };
        schema.Required ??= new HashSet<string>(StringComparer.Ordinal);
        schema.Required.Clear();
        schema.Required.Add("type");
        schema.Required.Add("title");
        schema.Required.Add("status");
        schema.AdditionalPropertiesAllowed = true;
        schema.AdditionalProperties ??= new OpenApiSchema();
        return Task.CompletedTask;
    }
}
