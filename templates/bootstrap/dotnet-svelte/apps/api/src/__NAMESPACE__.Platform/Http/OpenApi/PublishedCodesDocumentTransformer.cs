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
    private const string ClosedSetExtensionName = "x-litespec-closed-set";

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
            var lookup = ClosedSetLookup.Create(closed, document.Components.Schemas);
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
                if (lookup.IsComponentSchema(key))
                {
                    continue;
                }

                document.Components.Schemas[key] = NormalizeSchema(document.Components.Schemas[key], document, lookup, visited);
            }

            if (document.Paths is not null)
            {
                foreach (var pathItem in document.Paths.Values)
                {
                    if (pathItem.Operations is null)
                    {
                        continue;
                    }

                    foreach (var operation in pathItem.Operations.Values)
                    {
                        VisitContents(operation.RequestBody?.Content, document, lookup, visited);
                        VisitResponses(operation.Responses, document, lookup, visited);
                        foreach (var parameter in operation.Parameters ?? [])
                        {
                            if (parameter is OpenApiParameter concreteParameter && concreteParameter.Schema is not null)
                            {
                                concreteParameter.Schema = NormalizeSchema(concreteParameter.Schema, document, lookup, visited);
                            }
                            else if (parameter.Schema is not null)
                            {
                                NormalizeSchema(parameter.Schema, document, lookup, visited);
                            }
                        }
                    }
                }
            }
        }
        else if (LiteSpecHostOperations.RefusalCodes.Count > 0)
        {
            document.Components.Schemas["RefusalCode"] = EnumSchemaOf(
                LiteSpecHostOperations.RefusalCodes.Distinct(StringComparer.Ordinal).OrderBy(code => code, StringComparer.Ordinal));
        }

        return Task.CompletedTask;
    }

    /// <summary>Each closed set with the component name it publishes: its set name suffixed with Code, module-prefixed when two sets share that name.</summary>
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

    /// <summary>The component name one closed set publishes: its PascalCase set name with the Code suffix.</summary>
    /// <param name="set">The closed set to name.</param>
    /// <returns>The component name.</returns>
    private static string CodeNameOf(LiteSpecClosedSet set)
    {
        var name = PascalCase(set.Name);
        return name.EndsWith("Code", StringComparison.Ordinal) ? name : name + "Code";
    }

    /// <summary>The component schema one closed set publishes: its codes as a string enum naming its record anchor.</summary>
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

    /// <summary>Rewrites each nullable closed-set reference in one content map as a oneOf union with the null type.</summary>
    /// <param name="content">The media-type content map, or null.</param>
    /// <param name="document">The OpenAPI document owning component references.</param>
    /// <param name="lookup">The published closed-set lookup tables.</param>
    /// <param name="visited">The schemas already visited in this pass.</param>
    private static void VisitContents(
        IDictionary<string, IOpenApiMediaType>? content,
        OpenApiDocument document,
        ClosedSetLookup lookup,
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
                concreteMediaType.Schema = NormalizeSchema(concreteMediaType.Schema, document, lookup, visited);
            }
            else if (mediaType.Schema is not null)
            {
                NormalizeSchema(mediaType.Schema, document, lookup, visited);
            }
        }
    }

    /// <summary>Rewrites each nullable closed-set reference in one response map.</summary>
    /// <param name="responses">The responses, or null.</param>
    /// <param name="document">The OpenAPI document owning component references.</param>
    /// <param name="lookup">The published closed-set lookup tables.</param>
    /// <param name="visited">The schemas already visited in this pass.</param>
    private static void VisitResponses(
        OpenApiResponses? responses,
        OpenApiDocument document,
        ClosedSetLookup lookup,
        HashSet<IOpenApiSchema> visited)
    {
        if (responses is null)
        {
            return;
        }

        foreach (var response in responses.Values)
        {
            VisitContents(response.Content, document, lookup, visited);
        }
    }

    /// <summary>Rewrites one schema and every schema nested in it so nullable closed-set references normalize to <c>oneOf</c> with <c>null</c>.</summary>
    /// <param name="schema">The schema to visit.</param>
    /// <param name="document">The OpenAPI document owning component references.</param>
    /// <param name="lookup">The published closed-set lookup tables.</param>
    /// <param name="visited">The schemas already visited in this pass.</param>
    /// <returns>The normalized schema, which may replace a reference schema with a <c>oneOf</c> schema.</returns>
    private static IOpenApiSchema NormalizeSchema(
        IOpenApiSchema schema,
        OpenApiDocument document,
        ClosedSetLookup lookup,
        HashSet<IOpenApiSchema> visited)
    {
        if (schema is OpenApiSchemaReference reference)
        {
            var componentName = lookup.TryResolveName(reference);
            if (componentName is null)
            {
                return schema;
            }

            if (IsExplicitlyNullable(reference) || lookup.IsNullable(componentName))
            {
                return CreateNullableOneOfSchema(componentName, document);
            }

            return string.Equals(reference.Reference?.Id, componentName, StringComparison.Ordinal)
                ? schema
                : new OpenApiSchemaReference(componentName, document);
        }

        if (schema is not OpenApiSchema concrete || !visited.Add(concrete))
        {
            return schema;
        }

        if (concrete.OneOf is { Count: 2 } existingOneOf && TryNormalizeOneOf(existingOneOf, document, lookup))
        {
            return concrete;
        }

        if (concrete.AnyOf is { Count: > 0 } anyOf && TryMatchClosedSetUnion(anyOf, lookup, out var anyOfComponent))
        {
            if (anyOf.Any(IsNullOnlySchema) || IsExplicitlyNullable(concrete) || lookup.IsNullable(anyOfComponent))
            {
                RewriteToNullableOneOf(concrete, anyOfComponent, document);
                return concrete;
            }
        }

        if (concrete.AllOf is { Count: 1 } allOf
            && lookup.TryResolveName(allOf[0]) is { } allOfComponent
            && (IsExplicitlyNullable(concrete) || IsExplicitlyNullable(allOf[0]) || lookup.IsNullable(allOfComponent)))
        {
            RewriteToNullableOneOf(concrete, allOfComponent, document);
            return concrete;
        }

        if (lookup.TryResolveName(concrete) is { } directComponent
            && (IsExplicitlyNullable(concrete) || lookup.IsNullable(directComponent)))
        {
            RewriteToNullableOneOf(concrete, directComponent, document);
            return concrete;
        }

        if (concrete.Properties is not null)
        {
            foreach (var key in concrete.Properties.Keys.ToList())
            {
                concrete.Properties[key] = NormalizeSchema(concrete.Properties[key], document, lookup, visited);
            }
        }

        if (concrete.Items is not null)
        {
            concrete.Items = NormalizeSchema(concrete.Items, document, lookup, visited);
        }

        if (concrete.AdditionalProperties is not null)
        {
            concrete.AdditionalProperties = NormalizeSchema(concrete.AdditionalProperties, document, lookup, visited);
        }

        if (concrete.Not is not null)
        {
            concrete.Not = NormalizeSchema(concrete.Not, document, lookup, visited);
        }

        NormalizeList(concrete.AllOf, document, lookup, visited);
        NormalizeList(concrete.OneOf, document, lookup, visited);
        NormalizeList(concrete.AnyOf, document, lookup, visited);
        return concrete;
    }

    /// <summary>Normalizes every entry in one schema list in place.</summary>
    /// <param name="list">The list of schemas, or null.</param>
    /// <param name="document">The OpenAPI document owning component references.</param>
    /// <param name="lookup">The published closed-set lookup tables.</param>
    /// <param name="visited">The schemas already visited in this pass.</param>
    private static void NormalizeList(
        IList<IOpenApiSchema>? list,
        OpenApiDocument document,
        ClosedSetLookup lookup,
        HashSet<IOpenApiSchema> visited)
    {
        if (list is null)
        {
            return;
        }

        for (var index = 0; index < list.Count; index++)
        {
            list[index] = NormalizeSchema(list[index], document, lookup, visited);
        }
    }

    /// <summary>Checks whether an existing two-element <c>oneOf</c> already encodes a nullable closed-set union and ensures its reference targets the canonical component name.</summary>
    /// <param name="oneOf">The two-element <c>oneOf</c> list.</param>
    /// <param name="document">The OpenAPI document owning component references.</param>
    /// <param name="lookup">The published closed-set lookup tables.</param>
    /// <returns>True when the list is already a nullable closed-set <c>oneOf</c> union.</returns>
    private static bool TryNormalizeOneOf(IList<IOpenApiSchema> oneOf, OpenApiDocument document, ClosedSetLookup lookup)
    {
        var nullIndex = -1;
        var setIndex = -1;
        string? componentName = null;

        for (var index = 0; index < oneOf.Count; index++)
        {
            if (IsNullOnlySchema(oneOf[index]))
            {
                nullIndex = index;
            }
            else if (lookup.TryResolveName(oneOf[index]) is { } resolved)
            {
                setIndex = index;
                componentName = resolved;
            }
        }

        if (nullIndex < 0 || setIndex < 0 || componentName is null)
        {
            return false;
        }

        oneOf[0] = new OpenApiSchemaReference(componentName, document);
        oneOf[1] = new OpenApiSchema { Type = JsonSchemaType.Null };
        return true;
    }

    /// <summary>Checks whether every branch of an <c>anyOf</c> list resolves to one closed set or <c>null</c>.</summary>
    /// <param name="anyOf">The <c>anyOf</c> branches.</param>
    /// <param name="lookup">The published closed-set lookup tables.</param>
    /// <param name="componentName">The resolved closed-set component name when matched.</param>
    /// <returns>True when the union represents one closed set (with or without <c>null</c>).</returns>
    private static bool TryMatchClosedSetUnion(IList<IOpenApiSchema> anyOf, ClosedSetLookup lookup, out string componentName)
    {
        string? matched = null;

        foreach (var entry in anyOf)
        {
            if (IsNullOnlySchema(entry))
            {
                continue;
            }

            if (lookup.TryResolveName(entry) is not { } resolved)
            {
                componentName = string.Empty;
                return false;
            }

            if (matched is not null && !string.Equals(matched, resolved, StringComparison.Ordinal))
            {
                componentName = string.Empty;
                return false;
            }

            matched = resolved;
        }

        if (matched is null)
        {
            componentName = string.Empty;
            return false;
        }

        componentName = matched;
        return true;
    }

    /// <summary>Creates a fresh <c>oneOf</c> schema combining a closed-set component reference and <c>null</c>.</summary>
    /// <param name="componentName">The closed-set component schema name.</param>
    /// <param name="document">The OpenAPI document owning component references.</param>
    /// <returns>The nullable <c>oneOf</c> schema.</returns>
    private static OpenApiSchema CreateNullableOneOfSchema(string componentName, OpenApiDocument document) => new()
    {
        OneOf =
        [
            new OpenApiSchemaReference(componentName, document),
            new OpenApiSchema { Type = JsonSchemaType.Null },
        ],
    };

    /// <summary>Rewrites an existing schema in place into a nullable <c>oneOf</c> referencing a closed-set component.</summary>
    /// <param name="concrete">The schema to rewrite.</param>
    /// <param name="componentName">The closed-set component schema name.</param>
    /// <param name="document">The OpenAPI document owning component references.</param>
    private static void RewriteToNullableOneOf(OpenApiSchema concrete, string componentName, OpenApiDocument document)
    {
        concrete.Type = null;
        concrete.Format = null;
        concrete.Enum = null;
        concrete.AllOf = null;
        concrete.AnyOf = null;
        concrete.Properties?.Clear();
        concrete.Required?.Clear();
        concrete.Extensions?.Remove(ClosedSetExtensionName);
        concrete.Extensions?.Remove("nullable");
        concrete.UnrecognizedKeywords?.Remove("nullable");
        concrete.OneOf =
        [
            new OpenApiSchemaReference(componentName, document),
            new OpenApiSchema { Type = JsonSchemaType.Null },
        ];
    }

    /// <summary>Whether one schema explicitly declares nullability via OpenAPI 3.1 <c>null</c> type flags or OpenAPI 3.0 <c>nullable: true</c>.</summary>
    /// <param name="schema">The schema to inspect.</param>
    /// <returns>True when the schema allows <c>null</c>.</returns>
    private static bool IsExplicitlyNullable(IOpenApiSchema schema)
    {
        if (schema.Type is { } schemaType && schemaType.HasFlag(JsonSchemaType.Null))
        {
            return true;
        }

        if (schema.UnrecognizedKeywords is not null
            && schema.UnrecognizedKeywords.TryGetValue("nullable", out var keyword)
            && IsTrueNode(keyword))
        {
            return true;
        }

        return schema.Extensions is not null
            && schema.Extensions.TryGetValue("nullable", out var extension)
            && extension is JsonNodeExtension jsonExtension
            && IsTrueNode(jsonExtension.Node);
    }

    /// <summary>Whether a JSON node is the boolean literal <c>true</c>.</summary>
    /// <param name="node">The JSON node to inspect.</param>
    /// <returns>True when the node holds boolean <c>true</c>.</returns>
    private static bool IsTrueNode(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    /// <summary>Whether one schema represents only the JSON <c>null</c> type.</summary>
    /// <param name="schema">The schema to inspect.</param>
    /// <returns>True when the schema has <c>type: "null"</c>.</returns>
    private static bool IsNullOnlySchema(IOpenApiSchema schema) =>
        schema is OpenApiSchema candidate && candidate.Type == JsonSchemaType.Null;

    /// <summary>Indexes published closed sets by component name, record anchor, and document alias keys.</summary>
    private sealed class ClosedSetLookup
    {
        /// <summary>Published closed sets keyed by canonical <c>&lt;Set&gt;Code</c> component name.</summary>
        private readonly Dictionary<string, LiteSpecClosedSet> byName;

        /// <summary>Canonical component names keyed by <c>x-litespec-closed-set</c> anchor.</summary>
        private readonly Dictionary<string, string> anchorToName;

        /// <summary>Canonical component names keyed by pre-existing schema keys or unique CLR short type names.</summary>
        private readonly Dictionary<string, string> aliasToName;

        /// <summary>Creates a lookup instance.</summary>
        /// <param name="byName">Sets keyed by component name.</param>
        /// <param name="anchorToName">Component names keyed by record anchor.</param>
        /// <param name="aliasToName">Component names keyed by alias schema key.</param>
        private ClosedSetLookup(
            Dictionary<string, LiteSpecClosedSet> byName,
            Dictionary<string, string> anchorToName,
            Dictionary<string, string> aliasToName)
        {
            this.byName = byName;
            this.anchorToName = anchorToName;
            this.aliasToName = aliasToName;
        }

        /// <summary>Builds lookup indexes from published closed sets and pre-existing component schemas.</summary>
        /// <param name="closed">The published closed sets with their canonical component names.</param>
        /// <param name="existingSchemas">The document component schemas prior to adding code components.</param>
        /// <returns>The constructed lookup.</returns>
        public static ClosedSetLookup Create(
            IReadOnlyList<(LiteSpecClosedSet Set, string Name)> closed,
            IDictionary<string, IOpenApiSchema> existingSchemas)
        {
            var byName = new Dictionary<string, LiteSpecClosedSet>(StringComparer.Ordinal);
            var anchorToName = new Dictionary<string, string>(StringComparer.Ordinal);
            var aliasToName = new Dictionary<string, string>(StringComparer.Ordinal);
            var shortNameCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var shortNameTarget = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var (set, name) in closed)
            {
                byName[name] = set;
                anchorToName.TryAdd(set.Anchor, name);

                var shortName = ShortTypeNameOf(set.TypeFullName);
                if (shortName is { Length: > 0 })
                {
                    shortNameCounts[shortName] = shortNameCounts.GetValueOrDefault(shortName) + 1;
                    shortNameTarget[shortName] = name;
                }
            }

            foreach (var (shortName, count) in shortNameCounts)
            {
                if (count == 1 && !byName.ContainsKey(shortName))
                {
                    aliasToName[shortName] = shortNameTarget[shortName];
                }
            }

            foreach (var (key, schema) in existingSchemas)
            {
                if (!byName.ContainsKey(key) && TryAnchorOf(schema) is { } anchor && anchorToName.TryGetValue(anchor, out var target))
                {
                    aliasToName[key] = target;
                }
            }

            return new ClosedSetLookup(byName, anchorToName, aliasToName);
        }

        /// <summary>Whether one schema key in <c>components.schemas</c> is a closed-set component definition itself.</summary>
        /// <param name="key">The schema key to check.</param>
        /// <returns>True when the key names a closed-set component or its CLR alias component.</returns>
        public bool IsComponentSchema(string key) => byName.ContainsKey(key) || aliasToName.ContainsKey(key);

        /// <summary>Whether the published closed set for one component name is declared nullable.</summary>
        /// <param name="componentName">The canonical component schema name.</param>
        /// <returns>True when <see cref="LiteSpecClosedSet.Nullable"/> is true.</returns>
        public bool IsNullable(string componentName) =>
            byName.TryGetValue(componentName, out var set) && set.Nullable;

        /// <summary>Resolves the canonical component schema name referenced or represented by one schema, or null.</summary>
        /// <param name="schema">The schema to inspect.</param>
        /// <returns>The canonical component schema name, or null.</returns>
        public string? TryResolveName(IOpenApiSchema schema)
        {
            if (schema is OpenApiSchemaReference reference && reference.Reference?.Id is { } id)
            {
                if (byName.ContainsKey(id))
                {
                    return id;
                }

                if (aliasToName.TryGetValue(id, out var mapped))
                {
                    return mapped;
                }
            }

            return TryAnchorOf(schema) is { } anchor && anchorToName.TryGetValue(anchor, out var byAnchor)
                ? byAnchor
                : null;
        }

        /// <summary>Reads the <c>x-litespec-closed-set</c> anchor extension from one schema, or null.</summary>
        /// <param name="schema">The schema to inspect.</param>
        /// <returns>The anchor string, or null.</returns>
        private static string? TryAnchorOf(IOpenApiSchema schema) =>
            schema.Extensions is not null
            && schema.Extensions.TryGetValue(ClosedSetExtensionName, out var extension)
            && extension is JsonNodeExtension jsonExtension
            && jsonExtension.Node is JsonValue value
            && value.TryGetValue<string>(out var anchor)
                ? anchor
                : null;

        /// <summary>Extracts the unqualified CLR type name from a full type name.</summary>
        /// <param name="typeFullName">The full CLR type name, or null.</param>
        /// <returns>The unqualified type name, or null.</returns>
        private static string? ShortTypeNameOf(string? typeFullName)
        {
            if (string.IsNullOrWhiteSpace(typeFullName))
            {
                return null;
            }

            var dot = typeFullName.LastIndexOf('.');
            var plus = typeFullName.LastIndexOf('+');
            var index = Math.Max(dot, plus);
            return index >= 0 && index + 1 < typeFullName.Length
                ? typeFullName[(index + 1)..]
                : typeFullName;
        }
    }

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
