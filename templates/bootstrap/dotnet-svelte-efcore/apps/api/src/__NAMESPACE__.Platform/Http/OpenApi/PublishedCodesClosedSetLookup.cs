using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Indexes published closed sets by component name, record anchor, and document alias keys.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal sealed class PublishedCodesClosedSetLookup
{
    private readonly Dictionary<string, LiteSpecClosedSet> byName;
    private readonly Dictionary<string, string> anchorToName;
    private readonly Dictionary<string, string> aliasToName;

    private PublishedCodesClosedSetLookup(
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
    public static PublishedCodesClosedSetLookup Create(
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

        return new PublishedCodesClosedSetLookup(byName, anchorToName, aliasToName);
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

    private static string? TryAnchorOf(IOpenApiSchema schema) =>
        schema.Extensions is not null
        && schema.Extensions.TryGetValue(PublishedCodesDocumentTransformer.ClosedSetExtensionName, out var extension)
        && extension is JsonNodeExtension jsonExtension
        && jsonExtension.Node is JsonValue value
        && value.TryGetValue<string>(out var anchor)
            ? anchor
            : null;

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
