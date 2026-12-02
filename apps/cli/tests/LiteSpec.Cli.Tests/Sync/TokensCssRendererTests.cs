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
}
