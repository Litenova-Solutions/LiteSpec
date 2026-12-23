using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes each numeric value as a strict number, stripping any string alternative from its schema.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class NumberSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>The CLR types published as numbers.</summary>
    private static readonly HashSet<Type> NumericTypes =
    [
        typeof(byte), typeof(sbyte), typeof(short), typeof(ushort),
        typeof(int), typeof(uint), typeof(long), typeof(ulong),
        typeof(float), typeof(double), typeof(decimal),
    ];

    /// <summary>Creates the transformer.</summary>
    public NumberSchemaTransformer()
    {
    }

    /// <summary>Sets the strict number shape on each numeric schema, removing any string alternative beside it.</summary>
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
        var underlying = type is null ? null : Nullable.GetUnderlyingType(type) ?? type;
        if (underlying is null || !NumericTypes.Contains(underlying))
        {
            return Task.CompletedTask;
        }

        // Assigning the lone number type strips a string alternative the default
        // generation may have published beside it.
        schema.Type = JsonSchemaType.Number;
        if (underlying == typeof(decimal))
        {
            schema.Format = "decimal";
        }

        return Task.CompletedTask;
    }
}
