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
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        if (type != typeof(decimal) && Nullable.GetUnderlyingType(type) != typeof(decimal))
        {
            return Task.CompletedTask;
        }

        schema.Type = JsonSchemaType.Number;
        schema.Format = "decimal";
        return Task.CompletedTask;
    }
}
