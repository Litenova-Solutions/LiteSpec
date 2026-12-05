using LiteSpec.Cli.Sync;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the tokens renderer writes the DTCG color schemes as CSS variables.</summary>
public sealed class TokensCssRendererTests
{
    /// <summary>Light and dark variables render as :root and .dark blocks with one variable per role, in role order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SchemesRenderAsRootAndDarkBlocksInRoleOrder()
    {
        var schemes = new TokensCssRenderer.TokenSchemes(
            [new("text", "#1a1a1a"), new("page", "#ffffff")],
            [new("text", "#f2f2f2"), new("page", "#0a0a0a")]);

        var text = TokensCssRenderer.RenderCss(schemes);

        Assert.StartsWith("/* Written by litespec sync from the records. Edit the records, then run litespec sync. */\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain(text.Split('\n'), line => line.TrimStart().StartsWith("//", StringComparison.Ordinal));
        Assert.Contains(":root {", text);
        Assert.Contains(".dark {", text);
        Assert.Contains("--page: #ffffff;", text);
        Assert.Contains("--text: #1a1a1a;", text);
        Assert.Contains("--page: #0a0a0a;", text);
        Assert.True(
            text.IndexOf("--page:", StringComparison.Ordinal) < text.IndexOf("--text:", StringComparison.Ordinal),
            "Variables order by role.");
    }

    /// <summary>Dots in a role read as hyphens in the variable name, and an alias resolves to the target value.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DotsReadAsHyphensAndAliasesResolve()
    {
        var root = JsonText.Parse("""
            {
              "light": {
                "page": { "$value": "#ffffff" },
                "tone": { "neutral": { "text": { "$value": "{light.page}" } } }
              },
              "dark": {
                "page": { "$value": "#0a0a0a" }
              }
            }
            """);

        var schemes = TokensCssRenderer.ReadSchemes(root);
        var text = TokensCssRenderer.RenderCss(schemes);

        Assert.Contains("--tone-neutral-text: #ffffff;", text);
        Assert.Contains("--page: #0a0a0a;", text);
    }

    /// <summary>An alias that resolves to nothing and a circular alias are skipped while resolved roles still render.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnresolvedAliasesAreSkipped()
    {
        var root = JsonText.Parse("""
            {
              "light": {
                "page": { "$value": "#ffffff" },
                "missing": { "$value": "{light.no-such-token}" },
                "loop": { "$value": "{light.loop}" }
              },
              "dark": {}
            }
            """);

        var text = TokensCssRenderer.RenderCss(TokensCssRenderer.ReadSchemes(root));

        Assert.Contains("--page: #ffffff;", text);
        Assert.DoesNotContain("missing", text);
        Assert.DoesNotContain("loop", text);
        Assert.DoesNotContain(".dark", text);
    }

    /// <summary>A magnitude array flattens with indexed names, plain strings read without $value, and $ metadata is skipped.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MagnitudeArrayFlattensWithIndexedNames()
    {
        var root = JsonText.Parse("""
            {
              "light": {
                "$type": "color",
                "magnitude": [{ "$value": "#f8f8f8" }, { "$value": "#e8e8e8" }]
              },
              "dark": {
                "page": "#0a0a0a"
              }
            }
            """);

        var text = TokensCssRenderer.RenderCss(TokensCssRenderer.ReadSchemes(root));

        Assert.Contains("--magnitude-1: #f8f8f8;", text);
        Assert.Contains("--magnitude-2: #e8e8e8;", text);
        Assert.Contains("--page: #0a0a0a;", text);
        Assert.DoesNotContain("$type", text);
    }

    /// <summary>Full schemes emit bridge aliases and a theme block with utilities and shadows.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FullSchemeEmitsBridgeAliasesAndThemeUtilities()
    {
        var light = new List<TokensCssRenderer.TokenVariable>
        {
            new("page", "#ffffff"),
            new("text", "#1a1a1a"),
            new("layer-1", "#f5f5f5"),
            new("layer-2", "#e8e8e8"),
            new("layer-accent", "#d0d0d0"),
            new("layer-edge", "#c0c0c0"),
            new("control-boundary", "#a0a0a0"),
            new("focus-ring", "#0066cc"),
            new("primary", "#0044aa"),
            new("primary-text", "#ffffff"),
            new("muted-text", "#666666"),
            new("tone.destructive.text", "#b00020"),
            new("tone.info.fill", "#e0f0ff"),
            new("category.1.mark", "#ff0000"),
            new("elevation-surface", "0 1px 2px rgba(0,0,0,0.1)"),
        };
        var dark = new List<TokensCssRenderer.TokenVariable>
        {
            new("page", "#0a0a0a"),
            new("text", "#f2f2f2"),
            new("layer-1", "#111111"),
            new("layer-edge", "#333333"),
            new("control-boundary", "#444444"),
            new("focus-ring", "#66aaff"),
            new("primary-text", "#0a0a0a"),
        };

        var text = TokensCssRenderer.RenderCss(new TokensCssRenderer.TokenSchemes(light, dark));

        Assert.Contains("--background: var(--page);", text);
        Assert.Contains("--card: var(--layer-1);", text);
        Assert.Contains("--border: var(--layer-edge);", text);
        Assert.Contains("--input: var(--control-boundary);", text);
        Assert.Contains("--ring: var(--focus-ring);", text);
        Assert.Contains("--primary-foreground: var(--primary-text);", text);
        Assert.Contains("@theme inline {", text);
        Assert.Contains("--color-layer-1: var(--layer-1);", text);
        Assert.Contains("--color-category-1-mark: var(--category-1-mark);", text);
        Assert.Contains("--color-tone-info-fill: var(--tone-info-fill);", text);
        Assert.Contains("--shadow-surface: var(--elevation-surface);", text);
    }
}
