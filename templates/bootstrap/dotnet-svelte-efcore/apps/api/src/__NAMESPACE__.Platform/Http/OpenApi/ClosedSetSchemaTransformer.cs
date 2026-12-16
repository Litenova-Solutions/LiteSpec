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
    private const BindingFlags InstanceConstructors = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>Creates the transformer.</summary>
    public ClosedSetSchemaTransformer()
    {
    }

    /// <summary>Replaces the schema of an abstract set carrying a code with its case codes.</summary>
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var type = context.JsonTypeInfo?.Type;
        if (type is null || !type.IsAbstract)
        {
            return Task.CompletedTask;
        }

        var codeProperty = type.GetProperty("Code", BindingFlags.Public | BindingFlags.Instance);
        if (codeProperty is null || !codeProperty.CanRead || codeProperty.PropertyType != typeof(string))
        {
            return Task.CompletedTask;
        }

        var candidates = TypesOf(type.Assembly)
            .Where(candidate => candidate.IsSubclassOf(type)
                && candidate.IsSealed
                && !candidate.IsAbstract
                && candidate.GetConstructor(InstanceConstructors, null, Type.EmptyTypes, null) is not null)
            .ToList();
        if (candidates.Count == 0 || candidates.Any(candidate => HasPayload(candidate)))
        {
            return Task.CompletedTask;
        }

        var codes = candidates
            .Select(candidate => (string?)codeProperty.GetValue(Activator.CreateInstance(candidate, nonPublic: true)!))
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
        schema.Properties?.Clear();
        schema.Required?.Clear();
        schema.Enum = codes.Select(code => (JsonNode)JsonValue.Create(code)!).ToList();
        return Task.CompletedTask;
    }

    /// <summary>Whether one concrete state declares payload properties beyond its code.</summary>
    /// <param name="candidate">The concrete state type.</param>
    /// <returns>True when the state carries payload a bare code string cannot hold.</returns>
    private static bool HasPayload(Type candidate) =>
        candidate.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Any(property => property.CanRead
                && property.GetIndexParameters().Length == 0
                && !string.Equals(property.Name, "Code", StringComparison.Ordinal)
                && property.DeclaringType != typeof(object));

    /// <summary>Reads every type of one assembly, keeping the types that loaded when some did not.</summary>
    /// <param name="assembly">The assembly to read.</param>
    /// <returns>The loaded types.</returns>
    private static Type[] TypesOf(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(type => type is not null).Cast<Type>().ToArray();
        }
    }
}
