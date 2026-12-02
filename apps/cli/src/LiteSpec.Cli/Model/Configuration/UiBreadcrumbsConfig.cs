using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     How screens show the path back to the start of their entry point. The project file
///     states it under <c>ui.breadcrumbs</c>; anything missing or outside the schema reads
///     as its default. The project schema reports a value of the wrong shape, so this
///     reader never reports one.
/// </summary>
/// <param name="Mode">Where the breadcrumb trail starts: rooted-at-home, section-only, back-link or off.</param>
/// <param name="IncludeActiveTab">Whether the trail names the active tab.</param>
sealed record UiBreadcrumbsConfig(string Mode, bool IncludeActiveTab)
{
    /// <summary>Gets the breadcrumbs of a project without <c>ui.breadcrumbs</c>: rooted at home with the active tab named.</summary>
    public static UiBreadcrumbsConfig Defaults { get; } = new("rooted-at-home", true);

    /// <summary>Reads the breadcrumbs from the project declaration, with the defaults for anything missing.</summary>
    /// <param name="document">The project declaration root object.</param>
    /// <returns>The breadcrumbs the checks read.</returns>
    public static UiBreadcrumbsConfig Read(JsonObject document)
    {
        var breadcrumbs = document["ui"] is JsonObject ui && ui["breadcrumbs"] is JsonObject found ? found : null;

        if (breadcrumbs is null)
        {
            return Defaults;
        }

        var mode = breadcrumbs["mode"] is JsonValue modeValue
            && modeValue.TryGetValue<string>(out var stated)
            && stated is "rooted-at-home" or "section-only" or "back-link" or "off"
            ? stated
            : Defaults.Mode;

        var includeActiveTab = breadcrumbs["includeActiveTab"] is not JsonValue flagValue
            || !flagValue.TryGetValue<bool>(out var flag)
            || flag;

        return new UiBreadcrumbsConfig(mode, includeActiveTab);
    }
}
