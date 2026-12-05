using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the navigation renderer writes the entry point's groups, levels, storage and density.</summary>
public sealed class NavigationRendererTests
{
    /// <summary>Groups render as a typed navigation object with kebab ids, labels, hrefs and inactive items, in declaration order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GroupsRenderWithIdsLabelsHrefsAndInactiveItems()
    {
        var groups = new List<NavigationRenderer.NavigationGroup>
        {
            new("Loans", [new("Loans", "/loans", null), new("Borrowed copies", "/loans/borrowed", null)], null),
            new("Returns", [new("Returns", "/returns", null)], null),
        };

        var text = NavigationRenderer.RenderTypeScript(groups, [], null, null);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("import type { AppNavigation } from \"@litespec/ui-svelte\";", text);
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

    /// <summary>Detail levels, storage and density render when the entry point declares them.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DetailLevelsStorageAndDensityRenderWhenDeclared()
    {
        var groups = new List<NavigationRenderer.NavigationGroup>
        {
            new("Loans", [new("Loans", "/loans", null)], null),
        };
        var levels = new List<NavigationRenderer.DetailLevel>
        {
            new("everyday", "Everyday"),
            new("finance", "Finance"),
        };

        var text = NavigationRenderer.RenderTypeScript(groups, levels, "person", "application-balanced");

        Assert.Contains("{ id: \"everyday\", label: \"Everyday\" },", text);
        Assert.Contains("{ id: \"finance\", label: \"Finance\" },", text);
        Assert.Contains("detailLevelStorage: \"person\",", text);
        Assert.Contains("density: \"application-balanced\",", text);
        Assert.True(
            text.IndexOf("everyday", StringComparison.Ordinal) < text.IndexOf("finance", StringComparison.Ordinal),
            "Levels keep declaration order.");
    }

    /// <summary>An entry point with no groups, levels, storage or density renders empty groups and omits every optional section.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyNavigationOmitsOptionalSections()
    {
        var text = NavigationRenderer.RenderTypeScript([], [], null, null);

        Assert.Contains("groups: [", text);
        Assert.DoesNotContain("id:", text);
        Assert.DoesNotContain("detailLevels", text);
        Assert.DoesNotContain("detailLevelStorage", text);
        Assert.DoesNotContain("density", text);
    }

    /// <summary>Four groups render with kebab ids, group and item levels pass through, and labels escape quotes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FourGroupsRenderWithLevelsAndEscapedLabels()
    {
        var groups = new List<NavigationRenderer.NavigationGroup>
        {
            new("Loans", [new("Loans", "/loans", null)], null),
            new("Returns", [new("Returns", "/returns", null)], null),
            new("Holds", [new("Holds", "/holds", null)], null),
            new("Finance audit", [new("Librarian's \"desk\"", "/audit", "finance")], "finance"),
        };

        var text = NavigationRenderer.RenderTypeScript(groups, [], null, null);

        Assert.Contains("id: \"finance-audit\",", text);
        Assert.Contains("label: \"Finance audit\",", text);
        Assert.Contains("detailLevel: \"finance\",", text);
        Assert.Contains("label: \"Librarian's \\\"desk\\\"\",", text);
        Assert.True(
            text.IndexOf("id: \"loans\"", StringComparison.Ordinal) < text.IndexOf("id: \"finance-audit\"", StringComparison.Ordinal),
            "Groups keep declaration order.");
    }
}
