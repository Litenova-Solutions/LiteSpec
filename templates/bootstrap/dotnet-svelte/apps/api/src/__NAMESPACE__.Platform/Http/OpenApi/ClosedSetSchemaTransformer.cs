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
    /// <param name="schema">The schema to transform.</param>
    /// <param name="context">The transformer context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the transform is done.</returns>
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);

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

        var candidates = TypesOf(type.Assembly)
            .Where(candidate => candidate.IsSubclassOf(type) && candidate.IsSealed && !candidate.IsAbstract)
            .ToList();

        // A hierarchy whose cases carry payload properties is not a bare code enum:
        // publishing it as one would hide members the wire form carries.
        if (candidates.Any(HasPayload))
        {
            return Task.CompletedTask;
        }

        var codes = candidates
            .Select(candidate => ConstructorOf(candidate))
            .Where(constructor => constructor is not null)
            .Select(constructor => (string?)codeProperty.GetValue(constructor!.Invoke(null)))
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

        // The object members of the replaced schema must not survive beside the enum.
        schema.Properties?.Clear();
        schema.Required?.Clear();
        return Task.CompletedTask;
    }

    /// <summary>Lists the types of one assembly, keeping the loadable ones when its load is partial.</summary>
    /// <param name="assembly">The assembly to list.</param>
    /// <returns>The types the assembly loads.</returns>
    private static IReadOnlyList<Type> TypesOf(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(type => type is not null).Select(type => type!).ToList();
        }
    }

    /// <summary>Finds the parameterless constructor of one case, public or not.</summary>
    /// <param name="type">The case type.</param>
    /// <returns>The constructor, or null when the case declares none.</returns>
    private static ConstructorInfo? ConstructorOf(Type type) =>
        type.GetConstructor(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            binder: null,
            Type.EmptyTypes,
            modifiers: null);

    /// <summary>Whether one case declares readable properties beyond <c>Code</c>.</summary>
    /// <param name="type">The case type.</param>
    /// <returns>True when the case carries payload properties.</returns>
    private static bool HasPayload(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Any(property =>
            property.GetIndexParameters().Length == 0
            && property.GetMethod is not null
            && !string.Equals(property.Name, "Code", StringComparison.Ordinal)
            && !string.Equals(property.Name, "EqualityContract", StringComparison.Ordinal));
}
