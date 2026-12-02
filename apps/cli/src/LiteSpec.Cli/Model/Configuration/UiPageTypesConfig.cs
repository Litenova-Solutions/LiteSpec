using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     The page types the screens may follow: whether the baseline set applies, and the
///     custom page types the project adds. The project file states them under
///     <c>ui.pageTypes</c>; anything missing or outside the schema reads as its default.
///     The project schema reports a value of the wrong shape, so this reader never reports one.
/// </summary>
/// <param name="Baseline">Whether the baseline page types apply.</param>
/// <param name="Custom">The custom page types the project adds, in declaration order.</param>
sealed record UiPageTypesConfig(bool Baseline, IReadOnlyList<UiPageTypeSpec> Custom)
{
    /// <summary>Gets the page types of a project without <c>ui.pageTypes</c>: the baseline set and no custom page type.</summary>
    public static UiPageTypesConfig Defaults { get; } = new(true, []);

    /// <summary>Reads the page types from the project declaration, with the defaults for anything missing.</summary>
    /// <param name="document">The project declaration root object.</param>
    /// <returns>The page types the checks read.</returns>
    public static UiPageTypesConfig Read(JsonObject document)
    {
        var pageTypes = document["ui"] is JsonObject ui && ui["pageTypes"] is JsonObject found ? found : null;

        if (pageTypes is null)
        {
            return Defaults;
        }

        var baseline = pageTypes["baseline"] is not JsonValue baselineValue
            || !baselineValue.TryGetValue<bool>(out var baselineFlag)
            || baselineFlag;

        var custom = pageTypes["custom"] is JsonArray listed
            ? listed.OfType<JsonObject>().Select(UiPageTypeSpec.Read).OfType<UiPageTypeSpec>().ToList()
            : [];

        return new UiPageTypesConfig(baseline, custom);
    }
}
