using System;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes each closed set as a string enum of its case codes.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class ClosedSetSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>Creates the transformer.</summary>
    public ClosedSetSchemaTransformer()
    {
    }

    /// <summary>Replaces the schema of an abstract set carrying a code with its case codes.</summary>
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        if (!type.IsAbstract)
        {
            return Task.CompletedTask;
        }

        var codeProperty = type.GetProperty("Code", BindingFlags.Public | BindingFlags.Instance);
        if (codeProperty is null || !codeProperty.CanRead || codeProperty.PropertyType != typeof(string))
        {
            return Task.CompletedTask;
        }

        var codes = type.Assembly.GetTypes()
            .Where(candidate => candidate.IsSubclassOf(type) && candidate.IsSealed && !candidate.IsAbstract && candidate.GetConstructor(Type.EmptyTypes) is not null)
            .Select(candidate => (string?)codeProperty.GetValue(Activator.CreateInstance(candidate)!))
            .Where(code => code is not null)
            .Select(code => code!)
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToList();
        if (codes.Count == 0)
        {
            return Task.CompletedTask;
        }

        schema.Type = JsonSchemaType.String;
        schema.Format = null;
        schema.Enum = codes.Select(code => (JsonNode)JsonValue.Create(code)!).ToList();
        return Task.CompletedTask;
    }
}
