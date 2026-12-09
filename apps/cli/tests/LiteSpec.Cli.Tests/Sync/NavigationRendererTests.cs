using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the navigation renderer writes the entry point's groups, levels and storage.</summary>
public sealed class NavigationRendererTests
{
    /// <summary>Groups render as a typed navigation object with kebab ids, labels, hrefs and inactive items, in declaration order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GroupsRenderWithIdsLabelsHrefsAndInactiveItems()
    {
        var groups = new List<NavigationRenderer.NavigationGroup>
        {
            new("Loans", [new("Loans", "/loans", null, null), new("Borrowed copies", "/loans/borrowed", null, null)], null),
            new("Returns", [new("Returns", "/returns", null, null)], null),
        };

        var text = NavigationRenderer.RenderTypeScript(groups, [], null);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.DoesNotContain("@litespec/ui-svelte", text);
        Assert.Contains("export interface NavigationItem {", text);
        Assert.Contains("export interface NavigationGroup {", text);
        Assert.Contains("export const navigation: AppNavigation = {", text);
        Assert.Contains("id: \"loans\",", text);
        Assert.Contains("label: \"Loans\",", text);
        Assert.Contains("{ href: \"/loans\", label: \"Loans\", active: false },", text);
        Assert.Contains("{ href: \"/loans/borrowed\", label: \"Borrowed copies\", active: false },", text);
        Assert.Contains("id: \"returns\",", text);
        Assert.Contains("{ href: \"/returns\", label: \"Returns\", active: false },", text);
        Assert.True(
            text.IndexOf("/loans/borrowed", StringComparison.Ordinal) < text.IndexOf("/returns", StringComparison.Ordinal),
            "Items keep declaration order.");
    }

    /// <summary>Detail levels and storage render when the entry point declares them.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailLevelsAndStorageRenderWhenDeclared()
    {
        var groups = new List<NavigationRenderer.NavigationGroup>
        {
            new("Loans", [new("Loans", "/loans", null, null)], null),
        };
        var levels = new List<NavigationRenderer.DetailLevel>
        {
            new("everyday", "Everyday"),
            new("finance", "Finance"),
        };

        var text = NavigationRenderer.RenderTypeScript(groups, levels, "person");

        Assert.Contains("{ id: \"everyday\", label: \"Everyday\" },", text);
        Assert.Contains("{ id: \"finance\", label: \"Finance\" },", text);
        Assert.Contains("detailLevelStorage: \"person\",", text);
        Assert.DoesNotContain("density", text);
        Assert.True(
            text.IndexOf("everyday", StringComparison.Ordinal) < text.IndexOf("finance", StringComparison.Ordinal),
            "Levels keep declaration order.");
    }

    /// <summary>An entry point with no groups, levels or storage renders empty groups and omits every optional section.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyNavigationOmitsOptionalSections()
    {
        var text = NavigationRenderer.RenderTypeScript([], [], null);

        var body = text[text.IndexOf("export const navigation", StringComparison.Ordinal)..];
        Assert.Contains("groups: [", body);
        Assert.DoesNotContain("id: \"", body);
        Assert.DoesNotContain("detailLevels", body);
        Assert.DoesNotContain("detailLevelStorage", body);
    }

    /// <summary>Four groups render with kebab ids, group and item levels and icons pass through, and labels escape quotes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FourGroupsRenderWithLevelsIconsAndEscapedLabels()
    {
        var groups = new List<NavigationRenderer.NavigationGroup>
        {
            new("Loans", [new("Loans", "/loans", null, "book-open")], null),
            new("Returns", [new("Returns", "/returns", null, null)], null),
            new("Holds", [new("Holds", "/holds", null, null)], null),
            new("Finance audit", [new("Librarian's \"desk\"", "/audit", "finance", "shield-check")], "finance"),
        };

        var text = NavigationRenderer.RenderTypeScript(groups, [], null);

        Assert.Contains("id: \"finance-audit\",", text);
        Assert.Contains("label: \"Finance audit\",", text);
        Assert.Contains("detailLevel: \"finance\",", text);
        Assert.Contains("icon: \"book-open\" },", text);
        Assert.Contains("icon: \"shield-check\" },", text);
        Assert.Contains("Librarian", text);
        Assert.Contains("\\\"desk\\\"", text);
        Assert.True(
            text.IndexOf("id: \"loans\"", StringComparison.Ordinal) < text.IndexOf("id: \"finance-audit\"", StringComparison.Ordinal),
            "Groups keep declaration order.");
    }

    /// <summary>Collapsible tree branches emit defaultOpen and child subpages without requiring a parent href.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CollapsibleTreeBranchesRenderChildrenAndDefaultOpen()
    {
        var groups = new List<NavigationRenderer.NavigationGroup>
        {
            new(
                "Periodic",
                [
                    new(
                        "Reports",
                        null,
                        null,
                        "chart-bar",
                        DefaultOpen: true,
                        Children:
                        [
                            new("Summary", "/reports/summary", null, null),
                            new("Tax export", "/reports/tax", "finance", null),
                        ]),
                ],
                null),
        };

        var text = NavigationRenderer.RenderTypeScript(groups, [], null);

        Assert.Contains("href?: string;", text);
        Assert.Contains("defaultOpen?: boolean;", text);
        Assert.Contains("children?: NavigationItem[];", text);
        Assert.Contains("label: \"Reports\",", text);
        Assert.Contains("defaultOpen: true,", text);
        Assert.Contains("children: [", text);
        Assert.Contains("{ href: \"/reports/summary\", label: \"Summary\", active: false },", text);
        Assert.Contains("{ href: \"/reports/tax\", label: \"Tax export\", active: false, detailLevel: \"finance\" },", text);
    }
}
