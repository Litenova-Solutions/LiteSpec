using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>Rewrites nullable closed-set OpenAPI references into canonical <c>oneOf</c> unions with <c>null</c>.</summary>
/// <follows>litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform</follows>
internal static class PublishedCodesSchemaNormalizer
{
    /// <summary>Rewrites one schema and every schema nested in it so nullable closed-set references normalize to <c>oneOf</c> with <c>null</c>.</summary>
    /// <param name="schema">The schema to visit.</param>
    /// <param name="document">The OpenAPI document owning component references.</param>
    /// <param name="lookup">The published closed-set lookup tables.</param>
    /// <param name="visited">The schemas already visited in this pass.</param>
    /// <returns>The normalized schema.</returns>
    public static IOpenApiSchema NormalizeSchema(
        IOpenApiSchema schema,
        OpenApiDocument document,
        PublishedCodesClosedSetLookup lookup,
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

    private static void NormalizeList(
        IList<IOpenApiSchema>? list,
        OpenApiDocument document,
        PublishedCodesClosedSetLookup lookup,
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

    private static bool TryNormalizeOneOf(IList<IOpenApiSchema> oneOf, OpenApiDocument document, PublishedCodesClosedSetLookup lookup)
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

    private static bool TryMatchClosedSetUnion(IList<IOpenApiSchema> anyOf, PublishedCodesClosedSetLookup lookup, out string componentName)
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

    private static OpenApiSchema CreateNullableOneOfSchema(string componentName, OpenApiDocument document) => new()
    {
        OneOf =
        [
            new OpenApiSchemaReference(componentName, document),
            new OpenApiSchema { Type = JsonSchemaType.Null },
        ],
    };

    private static void RewriteToNullableOneOf(OpenApiSchema concrete, string componentName, OpenApiDocument document)
    {
        concrete.Type = null;
        concrete.Format = null;
        concrete.Enum = null;
        concrete.AllOf = null;
        concrete.AnyOf = null;
        concrete.Properties?.Clear();
        concrete.Required?.Clear();
        concrete.Extensions?.Remove(PublishedCodesDocumentTransformer.ClosedSetExtensionName);
        concrete.Extensions?.Remove("nullable");
        concrete.UnrecognizedKeywords?.Remove("nullable");
        concrete.OneOf =
        [
            new OpenApiSchemaReference(componentName, document),
            new OpenApiSchema { Type = JsonSchemaType.Null },
        ];
    }

    private static bool IsExplicitlyNullable(IOpenApiSchema schema)
    {
        if (schema.Type is { } schemaType && schemaType.HasFlag(JsonSchemaType.Null))
        {
            return true;
        }

        if (schema.UnrecognizedKeywords is not null
            && schema.UnrecognizedKeywords.TryGetValue("nullable", out var keyword)
            && keyword is JsonValue keywordValue && keywordValue.TryGetValue<bool>(out var keywordFlag) && keywordFlag)
        {
            return true;
        }

        return schema.Extensions is not null
            && schema.Extensions.TryGetValue("nullable", out var extension)
            && extension is JsonNodeExtension jsonExtension
            && jsonExtension.Node is JsonValue extValue && extValue.TryGetValue<bool>(out var extFlag) && extFlag;
    }

    private static bool IsNullOnlySchema(IOpenApiSchema schema) =>
        schema is OpenApiSchema candidate && candidate.Type == JsonSchemaType.Null;
}
