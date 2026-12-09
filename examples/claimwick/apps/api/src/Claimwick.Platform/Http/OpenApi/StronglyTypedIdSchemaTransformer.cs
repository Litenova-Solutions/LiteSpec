using System.Threading;
using System.Threading.Tasks;
using Claimwick.Kernel.Values;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Claimwick.Platform.Http.OpenApi;

/// <summary>Publishes each strongly typed identity as a string with an explicit format.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class StronglyTypedIdSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>Creates the transformer.</summary>
    public StronglyTypedIdSchemaTransformer()
    {
    }

    /// <summary>Sets the string shape with its format on each identity schema.</summary>
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (!typeof(IStronglyTypedId).IsAssignableFrom(context.JsonTypeInfo.Type))
        {
            return Task.CompletedTask;
        }

        schema.Type = JsonSchemaType.String;
        schema.Format = "uuid";
        return Task.CompletedTask;
    }
}
