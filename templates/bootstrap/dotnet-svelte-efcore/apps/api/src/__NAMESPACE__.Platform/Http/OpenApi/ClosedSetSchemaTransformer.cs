using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes each closed set as a string enum of its case codes, naming its record anchor when the host registry declares one.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class ClosedSetSchemaTransformer : IOpenApiSchemaTransformer
{
    /// <summary>The extension that names the closed-set record anchor a schema publishes.</summary>
    private const string ClosedSetExtensionName = "x-litespec-closed-set";

    /// <summary>The binding flags used to locate public or non-public parameterless instance constructors.</summary>
    private const BindingFlags InstanceConstructors = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>Creates the transformer.</summary>
    public ClosedSetSchemaTransformer()
    {
    }

    /// <summary>Replaces the schema of an abstract set carrying a code with its case codes, preferring the compile-time host registry over reflection.</summary>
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
        if (type is null)
        {
            return Task.CompletedTask;
        }

        var targetType = Nullable.GetUnderlyingType(type) ?? type;
        var published = LiteSpecHostOperations.ClosedSets.FirstOrDefault(set =>
            string.Equals(set.TypeFullName, targetType.FullName, StringComparison.Ordinal));
        if (published is not null && published.Values.Count > 0)
        {
            ApplyClosedSetSchema(schema, published.Values, published.Anchor);
            return Task.CompletedTask;
        }

        if (!targetType.IsAbstract)
        {
            return Task.CompletedTask;
        }

        var codeProperty = targetType.GetProperty("Code", BindingFlags.Public | BindingFlags.Instance);
        if (codeProperty is null || !codeProperty.CanRead || codeProperty.PropertyType != typeof(string))
        {
            return Task.CompletedTask;
        }

        var candidates = TypesOf(targetType.Assembly)
            .Where(candidate => candidate.IsSubclassOf(targetType)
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

        ApplyClosedSetSchema(schema, codes, published?.Anchor);
        return Task.CompletedTask;
    }

    /// <summary>Applies the closed-set string enum shape and optional record anchor extension to one schema.</summary>
    /// <param name="schema">The schema to mutate.</param>
    /// <param name="codes">The wire codes of the closed set.</param>
    /// <param name="anchor">The closed-set record anchor, or null when none is declared.</param>
    private static void ApplyClosedSetSchema(OpenApiSchema schema, IReadOnlyList<string> codes, string? anchor)
    {
        var isNullable = schema.Type is { } existing && existing.HasFlag(JsonSchemaType.Null);
        schema.Type = isNullable ? JsonSchemaType.String | JsonSchemaType.Null : JsonSchemaType.String;
        schema.Format = null;
        schema.Properties?.Clear();
        schema.Required?.Clear();
        schema.Enum = codes.Select(code => (JsonNode)JsonValue.Create(code)!).ToList();

        if (anchor is { Length: > 0 })
        {
            schema.Extensions ??= new Dictionary<string, IOpenApiExtension>(StringComparer.Ordinal);
            schema.Extensions[ClosedSetExtensionName] = new JsonNodeExtension(JsonValue.Create(anchor)!);
        }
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
