using System.Text.Json.Nodes;
using LiteSpec.Cli.Book.Output;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Model;

namespace LiteSpec.Cli.Book.Details;

/// <summary>
///     The page drawing of one screen: the regions of its page type in display
///     order, read from the page type catalog, or from the screen's own custom
///     layout when the page type is custom. The book client draws each region
///     from the screen's slots; it computes nothing itself.
/// </summary>
/// <follows>litespec/core/model#show-only-computed-judgments-in-the-book</follows>
static class BookScreenDetail
{
    /// <summary>The page type name a screen states when it composes a local layout.</summary>
    const string CustomPageType = "custom";

    /// <summary>Adds the page regions of one screen record, in display order.</summary>
    /// <param name="detail">The detail being built.</param>
    /// <param name="record">The screen record.</param>
    /// <param name="catalog">The page types by name, with the project's custom page types added.</param>
    /// <param name="type">The record type.</param>
    public static void AddRegions(JsonObject detail, JsonObject record, IReadOnlyDictionary<string, PageTypeDefinition> catalog, string type)
    {
        if (!string.Equals(type, RecordTypes.Screen, StringComparison.Ordinal))
        {
            return;
        }

        if (RegionsOf(record, catalog) is JsonArray regions)
        {
            detail["regions"] = regions;
        }
    }

    /// <summary>The page regions of one screen record, or null when the page type names nothing the catalog holds.</summary>
    /// <param name="record">The screen record.</param>
    /// <param name="catalog">The page types by name, with the project's custom page types added.</param>
    /// <returns>One entry per region with its name, what it holds and whether it is required, or null.</returns>
    internal static JsonArray? RegionsOf(JsonObject record, IReadOnlyDictionary<string, PageTypeDefinition> catalog)
    {
        if (BookRender.Fields(record) is not JsonObject fields
            || BookRender.StrProp(fields, RecordFields.PageType) is not { Length: > 0 } pageType)
        {
            return null;
        }

        if (string.Equals(pageType, CustomPageType, StringComparison.Ordinal))
        {
            return CustomRegions(fields);
        }

        if (!catalog.TryGetValue(pageType, out var definition))
        {
            return null;
        }

        var regions = new JsonArray();
        foreach (var region in definition.Regions)
        {
            regions.Add((JsonNode)new JsonObject
            {
                ["name"] = region.Name,
                ["holds"] = region.Holds,
                ["required"] = region.Required,
            });
        }

        return regions;
    }

    /// <summary>The regions of a local layout, in the order the screen states them; a missing key reads as false.</summary>
    /// <param name="fields">The screen fields holding the custom layout.</param>
    /// <returns>One entry per custom region with its name, what it holds and no required mark, or null.</returns>
    static JsonArray? CustomRegions(JsonObject fields)
    {
        if (fields[RecordFields.Custom] is not JsonObject custom
            || custom["regions"] is not JsonArray listed
            || listed.Count == 0)
        {
            return null;
        }

        var regions = new JsonArray();
        foreach (var node in listed)
        {
            if (node is not JsonObject region
                || BookRender.StrProp(region, "name") is not { Length: > 0 } name
                || BookRender.StrProp(region, "holds") is not { Length: > 0 } holds)
            {
                continue;
            }

            regions.Add((JsonNode)new JsonObject
            {
                ["name"] = name,
                ["holds"] = holds,
                ["required"] = false,
            });
        }

        return regions.Count > 0 ? regions : null;
    }
}
