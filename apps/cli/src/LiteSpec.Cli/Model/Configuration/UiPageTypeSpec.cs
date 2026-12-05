using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Ui;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     One custom page type the project adds beside the LiteSpec set: its name ends in
///     <c>Page</c>, with the reason no LiteSpec page type covers it and its definition
///     in the page-types region format. The project file states them under
///     <c>ui.pageTypes.custom</c>; anything missing or outside the schema reads as
///     its default. The project schema reports a value of the wrong shape,
///     so this reader never reports one.
/// </summary>
/// <param name="Name">The page type name, in PascalCase ending in Page.</param>
/// <param name="Why">The reason no LiteSpec page type covers the layout, or null when the project states none.</param>
/// <param name="Definition">The page type definition, read in the page-types region format.</param>
/// <follows>litespec/core/ui-ia#declare-each-screen-job-and-page-type</follows>
sealed record UiPageTypeSpec(
    string Name,
    string? Why,
    PageTypeDefinition Definition)
{
    /// <summary>Reads one custom page type, or null when the entry names no valid page type name.</summary>
    /// <param name="entry">The custom page type object.</param>
    /// <returns>The page type spec, or null.</returns>
    public static UiPageTypeSpec? Read(JsonObject entry)
    {
        if (entry["name"] is not JsonValue nameValue
            || !nameValue.TryGetValue<string>(out var name)
            || !IsPageName(name))
        {
            return null;
        }

        var why = entry["why"] is JsonValue whyValue
            && whyValue.TryGetValue<string>(out var whyText)
            && whyText.Length > 0
            ? whyText
            : null;

        var regions = entry["regions"] is JsonObject listed ? listed : new JsonObject();
        var definition = new JsonObject
        {
            ["standard"] = false,
            ["generated"] = false,
            ["width"] = SanitizeWidth(entry["width"]),
            ["maxSections"] = 3,
            ["job"] = "",
            ["regions"] = regions.DeepClone(),
        };

        return new UiPageTypeSpec(name, why, PageTypeCatalog.ReadDefinition(name, definition, why));
    }

    /// <summary>Reads the content width, falling back to wide for anything outside the page type shape.</summary>
    /// <param name="node">The stated width value, or null.</param>
    /// <returns>The width the page type composes at.</returns>
    private static string SanitizeWidth(JsonNode? node) =>
        node is JsonValue value
        && value.TryGetValue<string>(out var width)
        && width is "form" or "narrow" or "medium" or "wide"
            ? width
            : "wide";

    /// <summary>Whether the name is a custom page type name: PascalCase ending in Page.</summary>
    /// <param name="name">The candidate page type name.</param>
    /// <returns>True when the name starts with an upper-case letter, holds only letters and digits, and ends in Page.</returns>
    private static bool IsPageName(string name) =>
        name.Length > 4
        && name.EndsWith("Page", StringComparison.Ordinal)
        && char.IsUpper(name[0])
        && name.All(character => char.IsAsciiLetterOrDigit(character));
}
