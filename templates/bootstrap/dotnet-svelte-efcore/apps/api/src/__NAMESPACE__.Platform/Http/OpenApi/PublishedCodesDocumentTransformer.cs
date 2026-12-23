using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Publishes the declared closed sets as named code components and every refusal code as the RefusalCode enum.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class PublishedCodesDocumentTransformer : IOpenApiDocumentTransformer
{
    /// <summary>The extension that names the closed-set record anchor a code component publishes.</summary>
    internal const string ClosedSetExtensionName = "x-litespec-closed-set";

    /// <summary>Creates the transformer.</summary>
    public PublishedCodesDocumentTransformer()
    {
    }

    /// <summary>Adds each published code component to the document and rewrites nullable closed-set references as oneOf unions.</summary>
    /// <param name="document">The document being published.</param>
    /// <param name="context">The transformer context.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>A completed task.</returns>
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var closed = ComponentNamesOf(LiteSpecHostOperations.ClosedSets);
        if (closed.Count == 0 && LiteSpecHostOperations.RefusalCodes.Count == 0)
        {
            return Task.CompletedTask;
        }

        document.Components ??= new OpenApiComponents();
        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal);
        if (closed.Count > 0)
        {
            var lookup = PublishedCodesClosedSetLookup.Create(closed, document.Components.Schemas);
            foreach (var (set, name) in closed)
            {
                document.Components.Schemas[name] = CodeSchemaOf(set);
            }

            if (LiteSpecHostOperations.RefusalCodes.Count > 0)
            {
                document.Components.Schemas["RefusalCode"] = EnumSchemaOf(
                    LiteSpecHostOperations.RefusalCodes.Distinct(StringComparer.Ordinal).OrderBy(code => code, StringComparer.Ordinal));
            }

            var visited = new HashSet<IOpenApiSchema>(ReferenceEqualityComparer.Instance);
            foreach (var key in document.Components.Schemas.Keys.ToList())
            {
                if (!lookup.IsComponentSchema(key))
                {
                    document.Components.Schemas[key] = PublishedCodesSchemaNormalizer.NormalizeSchema(document.Components.Schemas[key], document, lookup, visited);
                }
            }

            VisitPaths(document, lookup, visited);
        }
        else if (LiteSpecHostOperations.RefusalCodes.Count > 0)
        {
            document.Components.Schemas["RefusalCode"] = EnumSchemaOf(
                LiteSpecHostOperations.RefusalCodes.Distinct(StringComparer.Ordinal).OrderBy(code => code, StringComparer.Ordinal));
        }

        return Task.CompletedTask;
    }

    private static void VisitPaths(OpenApiDocument document, PublishedCodesClosedSetLookup lookup, HashSet<IOpenApiSchema> visited)
    {
        if (document.Paths is null)
        {
            return;
        }

        foreach (var pathItem in document.Paths.Values)
        {
            if (pathItem.Operations is null)
            {
                continue;
            }

            foreach (var operation in pathItem.Operations.Values)
            {
                VisitContents(operation.RequestBody?.Content, document, lookup, visited);
                if (operation.Responses is not null)
                {
                    foreach (var response in operation.Responses.Values)
                    {
                        VisitContents(response.Content, document, lookup, visited);
                    }
                }

                foreach (var parameter in operation.Parameters ?? [])
                {
                    if (parameter is OpenApiParameter concreteParameter && concreteParameter.Schema is not null)
                    {
                        concreteParameter.Schema = PublishedCodesSchemaNormalizer.NormalizeSchema(concreteParameter.Schema, document, lookup, visited);
                    }
                    else if (parameter.Schema is not null)
                    {
                        PublishedCodesSchemaNormalizer.NormalizeSchema(parameter.Schema, document, lookup, visited);
                    }
                }
            }
        }
    }

    private static void VisitContents(
        IDictionary<string, IOpenApiMediaType>? content,
        OpenApiDocument document,
        PublishedCodesClosedSetLookup lookup,
        HashSet<IOpenApiSchema> visited)
    {
        if (content is null)
        {
            return;
        }

        foreach (var mediaType in content.Values)
        {
            if (mediaType is OpenApiMediaType concreteMediaType && concreteMediaType.Schema is not null)
            {
                concreteMediaType.Schema = PublishedCodesSchemaNormalizer.NormalizeSchema(concreteMediaType.Schema, document, lookup, visited);
            }
            else if (mediaType.Schema is not null)
            {
                PublishedCodesSchemaNormalizer.NormalizeSchema(mediaType.Schema, document, lookup, visited);
            }
        }
    }

    /// <summary>Each closed set with the component name it publishes.</summary>
    /// <param name="sets">The published closed sets.</param>
    /// <returns>The sets with their component names, in component-name order.</returns>
    private static IReadOnlyList<(LiteSpecClosedSet Set, string Name)> ComponentNamesOf(IReadOnlyList<LiteSpecClosedSet> sets)
    {
        var desired = sets
            .Select(set => (Set: set, Name: CodeNameOf(set)))
            .OrderBy(entry => entry.Name, StringComparer.Ordinal)
            .ThenBy(entry => entry.Set.Anchor, StringComparer.Ordinal)
            .ToList();
        var colliding = desired
            .GroupBy(entry => entry.Name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<(LiteSpecClosedSet Set, string Name)>();

        foreach (var entry in desired)
        {
            var name = colliding.Contains(entry.Name)
                ? PascalCase(entry.Set.Module) + entry.Name
                : entry.Name;
            var candidate = name;
            var suffix = 2;
            while (!taken.Add(candidate))
            {
                candidate = name + suffix++;
            }

            result.Add((entry.Set, candidate));
        }

        return result;
    }

    /// <summary>The component name one closed set publishes.</summary>
    /// <param name="set">The closed set to name.</param>
    /// <returns>The component name.</returns>
    private static string CodeNameOf(LiteSpecClosedSet set)
    {
        var name = PascalCase(set.Name);
        return name.EndsWith("Code", StringComparison.Ordinal) ? name : name + "Code";
    }

    /// <summary>The component schema one closed set publishes.</summary>
    /// <param name="set">The closed set to publish.</param>
    /// <returns>The component schema.</returns>
    private static OpenApiSchema CodeSchemaOf(LiteSpecClosedSet set)
    {
        var schema = EnumSchemaOf(set.Values);
        schema.Extensions = new Dictionary<string, IOpenApiExtension>(StringComparer.Ordinal)
        {
            [ClosedSetExtensionName] = new JsonNodeExtension(JsonValue.Create(set.Anchor)!),
        };
        return schema;
    }

    /// <summary>The string enum schema of one list of codes.</summary>
    /// <param name="values">The codes to publish.</param>
    /// <returns>The enum schema.</returns>
    private static OpenApiSchema EnumSchemaOf(IEnumerable<string> values) => new()
    {
        Type = JsonSchemaType.String,
        Enum = values.Select(value => (JsonNode)JsonValue.Create(value)!).ToList(),
    };

    /// <summary>The PascalCase form of one name.</summary>
    /// <param name="value">The name in kebab-case, snake-case, camelCase or PascalCase.</param>
    /// <returns>The PascalCase name.</returns>
    private static string PascalCase(string value)
    {
        var builder = new StringBuilder();
        var capitalize = true;
        foreach (var current in value)
        {
            if (current is '-' or '_')
            {
                capitalize = true;
                continue;
            }

            builder.Append(capitalize ? char.ToUpperInvariant(current) : current);
            capitalize = false;
        }

        return builder.ToString();
    }
}
