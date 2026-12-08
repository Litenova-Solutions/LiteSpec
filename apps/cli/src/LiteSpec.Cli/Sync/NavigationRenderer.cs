using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the navigation the records declare as plain TypeScript: the sidebar groups,
///     detail levels and storage of one browser entry point, with no framework import.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class NavigationRenderer
{
    /// <summary>One navigation item: the label the sidebar shows and the route it opens, with the level that first shows it.</summary>
    /// <param name="Label">The item label.</param>
    /// <param name="Href">The route href, from the screen's route or the item's route.</param>
    /// <param name="DetailLevel">The level that first shows the item, or null to show it at every level.</param>
    /// <param name="Icon">The Lucide icon name, or null when the item declares none.</param>
    public sealed record NavigationItem(string Label, string Href, string? DetailLevel, string? Icon);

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
            "  href: string;",
            "  label: string;",
            "  active: boolean;",
            "  detailLevel?: string;",
            "  icon?: string;",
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
                var detail = item.DetailLevel is { Length: > 0 } itemLevel
                    ? $", detailLevel: \"{SyncNaming.EscapeLiteral(itemLevel)}\""
                    : "";
                var iconText = item.Icon is { Length: > 0 } iconName
                    ? $", icon: \"{SyncNaming.EscapeLiteral(iconName)}\""
                    : "";

                lines.Add($"        {{ href: \"{SyncNaming.EscapeLiteral(item.Href)}\", label: \"{SyncNaming.EscapeLiteral(item.Label)}\", active: false{detail}{iconText} }},");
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
}
