using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the navigation the records declare as plain TypeScript: the sidebar groups,
///     detail levels and storage of one browser entry point, with no framework import.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class NavigationRenderer
{
    /// <summary>One navigation item: the label the sidebar shows, the route or child subpages it opens, and the level that first shows it.</summary>
    /// <param name="Label">The item label.</param>
    /// <param name="Href">The route href, from the screen's route or the item's route, or null for a collapsible parent branch.</param>
    /// <param name="DetailLevel">The level that first shows the item, or null to show it at every level.</param>
    /// <param name="Icon">The Lucide icon name, or null when the item declares none.</param>
    /// <param name="DefaultOpen">Whether a collapsible branch starts open before the user toggles it.</param>
    /// <param name="Children">Child subpage links nested one level under this branch, or null for a leaf item.</param>
    /// <param name="Permissions">Optional permission ids required by the target screen, or null when omitted.</param>
    /// <param name="DefaultParams">Optional default parameter values used to resolve parameterized routes for navigation links.</param>
    public sealed record NavigationItem(
        string Label,
        string? Href,
        string? DetailLevel,
        string? Icon,
        bool DefaultOpen = false,
        IReadOnlyList<NavigationItem>? Children = null,
        IReadOnlyList<string>? Permissions = null,
        IReadOnlyDictionary<string, string>? DefaultParams = null);

    /// <summary>One navigation group: the named sidebar section with the items it holds.</summary>
    /// <param name="Name">The group name the entry point declares.</param>
    /// <param name="Items">The group's items in declaration order.</param>
    /// <param name="DetailLevel">The level that first shows the group, or null to show it at every level.</param>
    public sealed record NavigationGroup(string Name, IReadOnlyList<NavigationItem> Items, string? DetailLevel);

    /// <summary>One detail level: the level identifier with its label.</summary>
    /// <param name="Id">The level identifier.</param>
    /// <param name="Label">The level label.</param>
    public sealed record DetailLevel(string Id, string Label);

    /// <summary>
    ///     Renders one entry point's navigation as plain TypeScript: the typed navigation
    ///     object the app shell draws, with inactive items the layout marks from the current route.
    /// </summary>
    /// <param name="groups">The navigation groups in declaration order.</param>
    /// <param name="detailLevels">The detail levels in declaration order.</param>
    /// <param name="detailLevelStorage">Where the entry point keeps the chosen level, or null when it declares none.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTypeScript(
        IReadOnlyList<NavigationGroup> groups,
        IReadOnlyList<DetailLevel> detailLevels,
        string? detailLevelStorage)
    {
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "export interface NavigationItem {",
            "  href?: string;",
            "  label: string;",
            "  active: boolean;",
            "  detailLevel?: string;",
            "  icon?: string;",
            "  defaultOpen?: boolean;",
            "  permissions?: readonly string[];",
            "  children?: NavigationItem[];",
            "}",
            "export interface NavigationGroup {",
            "  id: string;",
            "  label: string;",
            "  items: NavigationItem[];",
            "  detailLevel?: string;",
            "}",
            "export interface NavigationDetailLevel {",
            "  id: string;",
            "  label: string;",
            "}",
            "export interface AppNavigation {",
            "  groups: NavigationGroup[];",
            "  detailLevels?: NavigationDetailLevel[];",
            "  detailLevelStorage?: string;",
            "}",
            "export const navigation: AppNavigation = {",
            "  groups: [",
        };

        var takenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var group in groups)
        {
            var id = SyncNaming.UniqueName(Naming.Kebab(group.Name), takenIds);

            lines.Add("    {");
            lines.Add($"      id: \"{SyncNaming.EscapeLiteral(id)}\",");
            lines.Add($"      label: \"{SyncNaming.EscapeLiteral(group.Name)}\",");
            lines.Add("      items: [");

            foreach (var item in group.Items)
            {
                if (ResolveItem(item, allowChildren: true) is { } resolved)
                {
                    AppendItemLines(lines, resolved, "        ");
                }
            }

            lines.Add("      ],");

            if (group.DetailLevel is { Length: > 0 } groupLevel)
            {
                lines.Add($"      detailLevel: \"{SyncNaming.EscapeLiteral(groupLevel)}\",");
            }

            lines.Add("    },");
        }

        lines.Add("  ],");

        if (detailLevels.Count > 0)
        {
            lines.Add("  detailLevels: [");

            foreach (var level in detailLevels)
            {
                lines.Add($"    {{ id: \"{SyncNaming.EscapeLiteral(level.Id)}\", label: \"{SyncNaming.EscapeLiteral(level.Label)}\" }},");
            }

            lines.Add("  ],");
        }

        if (detailLevelStorage is { Length: > 0 } storage)
        {
            lines.Add($"  detailLevelStorage: \"{SyncNaming.EscapeLiteral(storage)}\",");
        }

        lines.Add("};");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Resolves parameterized routes on a navigation item and its children, excluding unresolved leaf links.</summary>
    /// <param name="item">The navigation item to resolve.</param>
    /// <param name="allowChildren">Whether child links are resolved.</param>
    /// <returns>The resolved navigation item, or null when neither its href nor any child resolves.</returns>
    private static NavigationItem? ResolveItem(NavigationItem item, bool allowChildren)
    {
        var resolvedHref = ResolveHref(item.Href, item.DefaultParams);
        List<NavigationItem>? resolvedChildren = null;

        if (allowChildren && item.Children is { Count: > 0 } rawChildren)
        {
            var collected = new List<NavigationItem>();

            foreach (var child in rawChildren)
            {
                if (ResolveItem(child, allowChildren: false) is { } resolvedChild)
                {
                    collected.Add(resolvedChild);
                }
            }

            if (collected.Count > 0)
            {
                resolvedChildren = collected;
            }
        }

        if (resolvedHref is null && resolvedChildren is null)
        {
            return null;
        }

        return item with
        {
            Href = resolvedHref,
            Children = resolvedChildren,
        };
    }

    /// <summary>Resolves a route href against explicit default parameters, returning null for unresolved parameterized routes.</summary>
    /// <param name="href">The route href template, or null.</param>
    /// <param name="defaultParams">Optional explicit default parameter map.</param>
    /// <returns>The concrete href, or null when parameterized without complete resolution.</returns>
    internal static string? ResolveHref(string? href, IReadOnlyDictionary<string, string>? defaultParams)
    {
        if (href is not { Length: > 0 })
        {
            return null;
        }

        var tokens = ScreenContractsRenderer.ParseRouteParameterTokens(href);

        if (tokens.Count == 0)
        {
            return href;
        }

        if (defaultParams is null)
        {
            return null;
        }

        var built = new System.Text.StringBuilder(href.Length);
        var cursor = 0;

        foreach (var token in tokens)
        {
            if (!defaultParams.TryGetValue(token.Name, out var value) || string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            built.Append(href[cursor..token.Start]);
            built.Append(value.Trim());
            cursor = token.Start + token.Length;
        }

        built.Append(href[cursor..]);
        var resolved = built.ToString();

        return ScreenContractsRenderer.ParseRouteParameterTokens(resolved).Count == 0
            ? resolved
            : null;
    }

    /// <summary>Appends the TypeScript object literal lines for one navigation item and any child subpage links.</summary>
    /// <param name="lines">The output line buffer.</param>
    /// <param name="item">The navigation item to emit.</param>
    /// <param name="indent">The indentation prefix for the item.</param>
    private static void AppendItemLines(List<string> lines, NavigationItem item, string indent)
    {
        var hrefPart = item.Href is { Length: > 0 } href
            ? $"href: \"{SyncNaming.EscapeLiteral(href)}\", "
            : "";
        var detail = item.DetailLevel is { Length: > 0 } itemLevel
            ? $", detailLevel: \"{SyncNaming.EscapeLiteral(itemLevel)}\""
            : "";
        var iconText = item.Icon is { Length: > 0 } iconName
            ? $", icon: \"{SyncNaming.EscapeLiteral(iconName)}\""
            : "";
        var defaultOpenText = item.DefaultOpen ? ", defaultOpen: true" : "";
        var permissionsText = item.Permissions is { } perms
            ? $", permissions: [{PermissionsList(perms)}]"
            : "";

        if (item.Children is { Count: > 0 } children)
        {
            lines.Add($"{indent}{{");
            if (item.Href is { Length: > 0 } parentHref)
            {
                lines.Add($"{indent}  href: \"{SyncNaming.EscapeLiteral(parentHref)}\",");
            }

            lines.Add($"{indent}  label: \"{SyncNaming.EscapeLiteral(item.Label)}\",");
            lines.Add($"{indent}  active: false,");
            if (item.DetailLevel is { Length: > 0 } parentLevel)
            {
                lines.Add($"{indent}  detailLevel: \"{SyncNaming.EscapeLiteral(parentLevel)}\",");
            }

            if (item.Icon is { Length: > 0 } parentIcon)
            {
                lines.Add($"{indent}  icon: \"{SyncNaming.EscapeLiteral(parentIcon)}\",");
            }

            if (item.DefaultOpen)
            {
                lines.Add($"{indent}  defaultOpen: true,");
            }

            if (item.Permissions is { } parentPermissions)
            {
                lines.Add($"{indent}  permissions: [{PermissionsList(parentPermissions)}],");
            }

            lines.Add($"{indent}  children: [");
            foreach (var child in children)
            {
                AppendItemLines(lines, child, indent + "    ");
            }

            lines.Add($"{indent}  ],");
            lines.Add($"{indent}}},");
            return;
        }

        lines.Add($"{indent}{{ {hrefPart}label: \"{SyncNaming.EscapeLiteral(item.Label)}\", active: false{detail}{iconText}{defaultOpenText}{permissionsText} }},");
    }

    /// <summary>The quoted literal list of one permission array.</summary>
    /// <param name="permissions">The permission identifiers.</param>
    /// <returns>The comma-separated quoted literals.</returns>
    private static string PermissionsList(IReadOnlyList<string> permissions) =>
        string.Join(", ", permissions.Select(id => $"\"{SyncNaming.EscapeLiteral(id)}\""));
}
