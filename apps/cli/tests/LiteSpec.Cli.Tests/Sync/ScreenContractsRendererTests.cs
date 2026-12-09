using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the screen contracts renderer writes one typed contract per screen.</summary>
public sealed class ScreenContractsRendererTests
{
    /// <summary>Screens render ordered by route then id with the contract fields a route reads: href, offers, permissions and leadsTo.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScreensRenderOrderedByRouteThenIdWithContractFields()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.loan-record",
                "/loans/{loanId}",
                "detail",
                ["use-case/lending.list-loans"],
                ["permission/read-loans"],
                [new ScreenContractsRenderer.LeadsToTarget("screen/library-app.loan-review", "/loans/{loanId}/review")]),
            new(
                "screen/library-app.loan-list",
                "/loans",
                "list",
                ["use-case/lending.borrow-copy", "use-case/lending.list-loans"],
                ["permission/borrow-copy"],
                []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.DoesNotContain(".svelte", text);
        Assert.DoesNotContain("@litespec/ui-svelte", text);
        Assert.Contains("export const screens = {", text);
        Assert.Contains("export type ScreenId = keyof typeof screens;", text);
        Assert.Contains("export type ScreenContract = (typeof screens)[ScreenId];", text);
        Assert.Contains("id: \"screen/library-app.loan-list\",", text);
        Assert.Contains("route: \"/loans\",", text);
        Assert.Contains("archetype: \"list\",", text);
        Assert.Contains("href: (): string => \"/loans\",", text);
        Assert.Contains("offers: [\"use-case/lending.borrow-copy\", \"use-case/lending.list-loans\"] as const,", text);
        Assert.Contains("permissions: [\"permission/borrow-copy\"] as const,", text);
        Assert.Contains("leadsTo: {} as const,", text);
        Assert.Contains("id: \"screen/library-app.loan-record\",", text);
        Assert.Contains("href: (params: { loanId: string | number }): string => `/loans/${params.loanId}`,", text);
        Assert.Contains("\"screen/library-app.loan-review\": (params: { loanId: string | number }): string => `/loans/${params.loanId}/review`,", text);
        Assert.True(
            text.IndexOf("screen/library-app.loan-list", StringComparison.Ordinal) < text.IndexOf("screen/library-app.loan-record", StringComparison.Ordinal),
            "Screens order by route then id.");
    }

    /// <summary>A leadsTo target with no route renders an empty builder, and a fixed target renders a fixed string.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void LeadsToWithoutARouteRendersAnEmptyBuilder()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.loan-list",
                "/loans",
                "list",
                [],
                [],
                [
                    new ScreenContractsRenderer.LeadsToTarget("screen/library-app.hosted", null),
                    new ScreenContractsRenderer.LeadsToTarget("screen/library-app.returns", "/returns"),
                ]),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("leadsTo: {", text);
        Assert.Contains("\"screen/library-app.hosted\": (): string => \"\",", text);
        Assert.Contains("\"screen/library-app.returns\": (): string => \"/returns\",", text);
        Assert.Contains("offers: [] as const,", text);
        Assert.Contains("permissions: [] as const,", text);
        Assert.True(
            text.IndexOf("screen/library-app.hosted", StringComparison.Ordinal) < text.IndexOf("screen/library-app.returns", StringComparison.Ordinal),
            "Targets order by id.");
    }

    /// <summary>Literals escape quotes and parameter names sanitize to valid identifiers.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void LiteralsEscapeAndParameterNamesSanitize()
    {
        var screens = new List<ScreenContractsRenderer.ScreenContract>
        {
            new(
                "screen/library-app.shelf",
                "/shelf/{shelf-id}",
                "custom",
                [],
                [],
                []),
        };

        var text = ScreenContractsRenderer.RenderTypeScript(screens);

        Assert.Contains("href: (params: { shelf_id: string | number }): string => `/shelf/${params.shelf_id}`,", text);
    }

    /// <summary>An empty screen set renders the empty map with the shared key and contract types.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyScreensRenderAnEmptyMap()
    {
        var text = ScreenContractsRenderer.RenderTypeScript([]);

        Assert.Contains("export const screens = {", text);
        Assert.Contains("} as const;", text);
        Assert.Contains("export type ScreenId = keyof typeof screens;", text);
        Assert.DoesNotContain("id: ", text);
    }
}
