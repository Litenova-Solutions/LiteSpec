using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes each decimal as a strict number with decimal format.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class DecimalSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>Creates the transformer.</summary>
    public DecimalSchemaTransformer()
    {
    }

    /// <summary>Sets the strict number shape with decimal format on each decimal schema.</summary>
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
        if (type is null || (type != typeof(decimal) && Nullable.GetUnderlyingType(type) != typeof(decimal)))
        {
            return Task.CompletedTask;
        }

        // Assigning the lone number type strips any string alternative beside it.
        schema.Type = JsonSchemaType.Number;
        schema.Format = "decimal";
        return Task.CompletedTask;
    }
}
