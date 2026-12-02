using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     The custom page types the project adds beside the LiteSpec set, read from
///     <c>ui.pageTypes.custom</c>. Each entry carries its page type definition in the
///     page-types region format, read through <c>PageTypeCatalog.ReadDefinition</c>.
///     The project schema reports a value of the wrong shape, so this reader never reports one.
/// </summary>
/// <param name="Custom">The custom page types the project adds, in declaration order.</param>
/// <follows>litespec/core/ui-ia#declare-each-screen-job-and-page-type</follows>
sealed record UiPageTypesConfig(IReadOnlyList<UiPageTypeSpec> Custom)
{
    /// <summary>Gets the page types of a project without <c>ui.pageTypes</c>: no custom page type.</summary>
    public static UiPageTypesConfig Defaults { get; } = new([]);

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

        var custom = pageTypes["custom"] is JsonArray listed
            ? listed.OfType<JsonObject>().Select(UiPageTypeSpec.Read).OfType<UiPageTypeSpec>().ToList()
            : [];

        return new UiPageTypesConfig(custom);
    }
}
