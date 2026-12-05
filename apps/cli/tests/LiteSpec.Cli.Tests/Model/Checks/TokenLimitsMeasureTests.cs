using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the token-limits measure: a requirement naming token-limits is measured by the token limit checks of the same run.</summary>
public sealed class TokenLimitsMeasureTests
{
    /// <summary>Token limits met report no missing measure.</summary>
    /// <proves>litespec/core/intent#state-the-measure-on-a-counted-requirement</proves>
    [Fact]
    public void TokenLimitsMetReportsNoMissingMeasure()
    {
        using var temp = TestCli.Temp("token-measure");
        WriteDesignContract(temp.Path, PassingTokens());
        var model = TestModel.Model(TestModel.Config(temp.Path), TokenRequirement(temp.Path));

        Assert.DoesNotContain("requirement-measure-missing", TestModel.Codes(model));
    }

    /// <summary>Token limits missed report the token failure with no missing measure.</summary>
    /// <proves>litespec/core/intent#state-the-measure-on-a-counted-requirement</proves>
    [Fact]
    public void TokenLimitsMissedReportsTokenFailureWithNoMissingMeasure()
    {
        using var temp = TestCli.Temp("token-measure");
        WriteDesignContract(temp.Path, FailingTokens());
        var model = TestModel.Model(TestModel.Config(temp.Path), TokenRequirement(temp.Path));
        var codes = TestModel.Codes(model);

        Assert.Contains("design-token-limit-failed", codes);
        Assert.DoesNotContain("requirement-measure-missing", codes);
    }

    /// <summary>No configured tokens report no missing measure.</summary>
    /// <proves>litespec/core/intent#state-the-measure-on-a-counted-requirement</proves>
    [Fact]
    public void TokenLimitsWithoutConfiguredTokensReportsNoMissingMeasure()
    {
        using var temp = TestCli.Temp("token-measure");
        var model = TestModel.Model(TestModel.Config(temp.Path), TokenRequirement(temp.Path));

        Assert.DoesNotContain("requirement-measure-missing", TestModel.Codes(model));
    }

    /// <summary>A bordered preset with matching page and card passes when the card edge meets contrast.</summary>
    [Fact]
    public void BorderedPresetWithEqualPageAndLayer1PassesWhenLayerEdgeMeetsContrast()
    {
        using var temp = TestCli.Temp("token-bordered");
        WriteDesignContract(temp.Path, BorderedMatchingTokens(), "bordered");
        var model = TestModel.Model(TestModel.Config(temp.Path), TokenRequirement(temp.Path));

        var tokenFailures = Checker.Check(model).Findings
            .Where(finding => finding.Code == "design-token-limit-failed")
            .Select(finding => finding.Message)
            .ToArray();
        Assert.Empty(tokenFailures);
    }

    /// <summary>Matching page and card without the bordered preset report the separation failure.</summary>
    [Fact]
    public void EqualPageAndLayer1WithoutBorderedPresetReportsTokenLimitFailure()
    {
        using var temp = TestCli.Temp("token-layered");
        WriteDesignContract(temp.Path, BorderedMatchingTokens(), "layered");
        var model = TestModel.Model(TestModel.Config(temp.Path), TokenRequirement(temp.Path));

        Assert.Contains("design-token-limit-failed", TestModel.Codes(model));
    }

    /// <summary>A category fill matching the info tone fill reports the token failure.</summary>
    [Fact]
    public void CategoryFillMatchingToneInfoFillReportsTokenLimitFailure()
    {
        using var temp = TestCli.Temp("token-collision");
        WriteDesignContract(temp.Path, CategoryFillCollisionTokens());
        var model = TestModel.Model(TestModel.Config(temp.Path), TokenRequirement(temp.Path));

        Assert.Contains("design-token-limit-failed", TestModel.Codes(model));
    }

    /// <summary>Neutral light and warm dark palettes with five areas and a separated info tone pass.</summary>
    [Fact]
    public void NeutralLightAndWarmDarkPalettesWithFiveAreasPassWithNoTokenLimitFailure()
    {
        using var temp = TestCli.Temp("token-areas");
        WriteDesignContract(temp.Path, FullAreaTokens());
        var model = TestModel.Model(TestModel.Config(temp.Path), TokenRequirement(temp.Path));

        var tokenFailures = Checker.Check(model).Findings
            .Where(finding => finding.Code == "design-token-limit-failed")
            .Select(finding => finding.Message)
            .ToArray();
        Assert.Empty(tokenFailures);
    }

    /// <summary>A quality requirement naming token-limits as its check.</summary>
    /// <param name="root">The consumer root the record file sits under.</param>
    /// <returns>The requirement record.</returns>
    static Record TokenRequirement(string root) =>
        TestModel.Record(
            "requirement",
            "requirement/ui-text-contrast",
            Path.Combine(root, "ui-text-contrast.md"),
            """{"kind": "quality", "statement": "Body text reaches 4.5:1 against its surface in each declared color scheme.", "stimulus": "A reader opens any screen in any declared color scheme.", "environment": "Normal operation on a phone or desktop display.", "response": "Every text role meets its contrast limit against its surface.", "measure": "Lowest contrast ratio of body text against its surface, per declared scheme", "by": "2027-01-01", "check": "token-limits"}""");

    /// <summary>Writes a project whose UI package names a design contract with a token file.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="tokens">The token file text, written beside the design contract.</param>
    /// <param name="preset">The style preset, or null for no style block.</param>
    static void WriteDesignContract(string root, string tokens, string? preset = null)
    {
        var package = Path.Combine(root, "packages", "ui");
        Directory.CreateDirectory(Path.Combine(package, "tokens"));
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(Path.Combine(package, "tokens", "fixture.tokens.json"), tokens);
        var style = preset is { Length: > 0 } ? $"style:\n  preset: {preset}\n" : "";
        File.WriteAllText(
            Path.Combine(package, "DESIGN.md"),
            "---\n"
            + "schemaVersion: 2\n"
            + "package: \"@fixture/ui\"\n"
            + "tokens: tokens/fixture.tokens.json\n"
            + style
            + "pageTypes:\n"
            + "  list-page: ListPage\n"
            + "---\n"
            + "\n"
            + "# Fixture design contract\n");
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            {
              "owners": ["lending-team"],
              "frontends": [
                  { "name": "web", "path": "apps/web", "platform": "svelte" }
                ],
              "ui": { "package": { "designContract": "packages/ui/DESIGN.md" } },
              "paths": {}
            }
            """);
    }

    /// <summary>A token file meeting every limit in the light scheme.</summary>
    /// <returns>The token file text.</returns>
    static string PassingTokens() =>
        """
        {
          "light": {
            "page": {"$value": "#ffffff"},
            "layer-1": {"$value": "#f0f0f0"},
            "layer-2": {"$value": "#e0e0e0"},
            "layer-accent": {"$value": "#b9d6f2"},
            "separator": {"$value": "#d8d8d8"},
            "layer-edge": {"$value": "#c9c9c9"},
            "control-boundary": {"$value": "#767676"},
            "text": {"$value": "#111111"},
            "muted-text": {"$value": "#595959"},
            "primary": {"$value": "#005fcc"},
            "primary-text": {"$value": "#ffffff"},
            "focus-ring": {"$value": "#005fcc"},
            "tone": {
              "neutral": {"text": {"$value": "#111111"}, "fill": {"$value": "#f0f0f0"}, "edge": {"$value": "#999999"}},
              "positive": {"text": {"$value": "#0a4d1f"}, "fill": {"$value": "#dcf5e3"}, "edge": {"$value": "#999999"}},
              "caution": {"text": {"$value": "#6b4a00"}, "fill": {"$value": "#ffefc2"}, "edge": {"$value": "#999999"}},
              "destructive": {"text": {"$value": "#7a0000"}, "fill": {"$value": "#ffe0e0"}, "edge": {"$value": "#999999"}},
              "info": {"text": {"$value": "#003a6b"}, "fill": {"$value": "#d8ecff"}, "edge": {"$value": "#999999"}}
            },
            "chart": {
              "1": {"$value": "#b00000"},
              "2": {"$value": "#0047b0"},
              "3": {"$value": "#00691f"}
            },
            "magnitude": ["#1a1a1a", "#7a7a7a", "#e8e8e8"]
          }
        }
        """;

    /// <summary>A token file missing the text contrast limit in the light scheme.</summary>
    /// <returns>The token file text.</returns>
    static string FailingTokens() =>
        """
        {
          "light": {
            "page": {"$value": "#ffffff"},
            "text": {"$value": "#c8c8c8"}
          }
        }
        """;

    /// <summary>A bordered token file with matching page and card surfaces.</summary>
    /// <returns>The token file text.</returns>
    static string BorderedMatchingTokens() =>
        """
        {
          "light": {
            "page": {"$value": "#f4f4f5"},
            "layer-1": {"$value": "#f4f4f5"},
            "layer-2": {"$value": "#ffffff"},
            "layer-accent": {"$value": "#b9d6f2"},
            "separator": {"$value": "#d8d8d8"},
            "layer-edge": {"$value": "#767676"},
            "control-boundary": {"$value": "#767676"},
            "text": {"$value": "#111111"},
            "muted-text": {"$value": "#595959"},
            "primary": {"$value": "#005fcc"},
            "primary-text": {"$value": "#ffffff"},
            "focus-ring": {"$value": "#005fcc"},
            "tone": {
              "neutral": {"text": {"$value": "#111111"}, "fill": {"$value": "#e5e5e5"}, "edge": {"$value": "#767676"}},
              "positive": {"text": {"$value": "#052e16"}, "fill": {"$value": "#a7e0b8"}, "edge": {"$value": "#767676"}},
              "caution": {"text": {"$value": "#451a03"}, "fill": {"$value": "#fcd34d"}, "edge": {"$value": "#767676"}},
              "destructive": {"text": {"$value": "#450a0a"}, "fill": {"$value": "#fecaca"}, "edge": {"$value": "#767676"}},
              "info": {"text": {"$value": "#172554"}, "fill": {"$value": "#bfdbfe"}, "edge": {"$value": "#767676"}}
            },
            "chart": {
              "1": {"$value": "#b00000"},
              "2": {"$value": "#0047b0"},
              "3": {"$value": "#00691f"}
            },
            "magnitude": ["#1a1a1a", "#7a7a7a", "#e8e8e8"]
          }
        }
        """;

    /// <summary>A token file where the first category fill matches the info tone fill.</summary>
    /// <returns>The token file text.</returns>
    static string CategoryFillCollisionTokens() =>
        """
        {
          "light": {
            "page": {"$value": "#f4f4f5"},
            "layer-1": {"$value": "#ffffff"},
            "layer-2": {"$value": "#f4f4f5"},
            "layer-accent": {"$value": "#b9d6f2"},
            "separator": {"$value": "#d8d8d8"},
            "layer-edge": {"$value": "#767676"},
            "control-boundary": {"$value": "#767676"},
            "text": {"$value": "#111111"},
            "muted-text": {"$value": "#595959"},
            "primary": {"$value": "#005fcc"},
            "primary-text": {"$value": "#ffffff"},
            "focus-ring": {"$value": "#005fcc"},
            "tone": {
              "neutral": {"text": {"$value": "#111111"}, "fill": {"$value": "#f0f0f0"}, "edge": {"$value": "#767676"}},
              "positive": {"text": {"$value": "#052e16"}, "fill": {"$value": "#dcf5e3"}, "edge": {"$value": "#767676"}},
              "caution": {"text": {"$value": "#451a03"}, "fill": {"$value": "#ffefc2"}, "edge": {"$value": "#767676"}},
              "destructive": {"text": {"$value": "#450a0a"}, "fill": {"$value": "#ffe0e0"}, "edge": {"$value": "#767676"}},
              "info": {"text": {"$value": "#172554"}, "fill": {"$value": "#ebefff"}, "edge": {"$value": "#767676"}}
            },
            "category": {
              "1": {
                "mark": {"$value": "#0f766e"},
                "fill": {"$value": "#ebefff"},
                "edge": {"$value": "#767676"},
                "text": {"$value": "#111111"}
              }
            },
            "chart": {
              "1": {"$value": "#b00000"},
              "2": {"$value": "#0047b0"},
              "3": {"$value": "#00691f"}
            },
            "magnitude": ["#1a1a1a", "#7a7a7a", "#e8e8e8"]
          }
        }
        """;

    /// <summary>Neutral light and warm dark palettes with five areas and a separated info tone.</summary>
    /// <returns>The token file text.</returns>
    static string FullAreaTokens() =>
        """
        {
          "light": {
            "page": {"$value": "#f4f4f5"},
            "layer-1": {"$value": "#ffffff"},
            "layer-2": {"$value": "#f4f4f6"},
            "layer-accent": {"$value": "#e4e4e7"},
            "separator": {"$value": "#ececef"},
            "layer-edge": {"$value": "#d0d0d6"},
            "control-boundary": {"$value": "#76767e"},
            "text": {"$value": "#141416"},
            "muted-text": {"$value": "#63636a"},
            "primary": {"$value": "#18181b"},
            "primary-text": {"$value": "#ffffff"},
            "focus-ring": {"$value": "#2563eb"},
            "tone": {
              "neutral": {"text": {"$value": "#3c3c42"}, "fill": {"$value": "#efeff1"}, "edge": {"$value": "#c8c8ce"}},
              "positive": {"text": {"$value": "#067647"}, "fill": {"$value": "#e2f8ec"}, "edge": {"$value": "#86dba9"}},
              "caution": {"text": {"$value": "#92400e"}, "fill": {"$value": "#ffefd6"}, "edge": {"$value": "#f2b65d"}},
              "destructive": {"text": {"$value": "#b42318"}, "fill": {"$value": "#fee8e7"}, "edge": {"$value": "#f29d9d"}},
              "info": {"text": {"$value": "#0c5478"}, "fill": {"$value": "#e3f2fa"}, "edge": {"$value": "#90c7e6"}}
            },
            "category": {
              "1": {"mark": {"$value": "#2563eb"}, "fill": {"$value": "#e4edfe"}, "edge": {"$value": "#9dbef9"}, "text": {"$value": "#1d4ed8"}, "soft": {"$value": "#bcd0fb"}},
              "2": {"mark": {"$value": "#0d9488"}, "fill": {"$value": "#def7f4"}, "edge": {"$value": "#7dd8c8"}, "text": {"$value": "#0f625a"}, "soft": {"$value": "#9edfd4"}},
              "3": {"mark": {"$value": "#d95b08"}, "fill": {"$value": "#ffede0"}, "edge": {"$value": "#f5b282"}, "text": {"$value": "#9a3e05"}, "soft": {"$value": "#f8c9a6"}},
              "4": {"mark": {"$value": "#7c3aed"}, "fill": {"$value": "#f1eaff"}, "edge": {"$value": "#c3a6ff"}, "text": {"$value": "#5b21b6"}, "soft": {"$value": "#d8c8fb"}},
              "5": {"mark": {"$value": "#57534e"}, "fill": {"$value": "#efeff1"}, "edge": {"$value": "#c8c8ce"}, "text": {"$value": "#3c3c42"}, "soft": {"$value": "#d4d4d8"}}
            },
            "chart": {
              "1": {"$value": "#2563eb"},
              "2": {"$value": "#d95b08"},
              "3": {"$value": "#0d9488"}
            },
            "magnitude": ["#1a1a1a", "#7a7a7a", "#e8e8e8"]
          },
          "dark": {
            "page": {"$value": "#0e0e0d"},
            "layer-1": {"$value": "#181816"},
            "layer-2": {"$value": "#22221f"},
            "layer-accent": {"$value": "#2c2c28"},
            "separator": {"$value": "#252522"},
            "layer-edge": {"$value": "#383733"},
            "control-boundary": {"$value": "#727069"},
            "text": {"$value": "#f3f2ee"},
            "muted-text": {"$value": "#9d9b93"},
            "primary": {"$value": "#f3f2ee"},
            "primary-text": {"$value": "#121210"},
            "focus-ring": {"$value": "#60a5fa"},
            "tone": {
              "neutral": {"text": {"$value": "#d6d3d1"}, "fill": {"$value": "#242320"}, "edge": {"$value": "#4a4842"}},
              "positive": {"text": {"$value": "#6ee7a8"}, "fill": {"$value": "#10291d"}, "edge": {"$value": "#266344"}},
              "caution": {"text": {"$value": "#fcd34d"}, "fill": {"$value": "#2d200d"}, "edge": {"$value": "#6e4c1d"}},
              "destructive": {"text": {"$value": "#fca5a5"}, "fill": {"$value": "#3a181b"}, "edge": {"$value": "#7a3136"}},
              "info": {"text": {"$value": "#7dd3fc"}, "fill": {"$value": "#122531"}, "edge": {"$value": "#275978"}}
            },
            "category": {
              "1": {"mark": {"$value": "#60a5fa"}, "fill": {"$value": "#17233b"}, "edge": {"$value": "#31508a"}, "text": {"$value": "#93c5fd"}, "soft": {"$value": "#253c66"}},
              "2": {"mark": {"$value": "#2dd4bf"}, "fill": {"$value": "#112927"}, "edge": {"$value": "#225954"}, "text": {"$value": "#5eead4"}, "soft": {"$value": "#1b4642"}},
              "3": {"mark": {"$value": "#fb923c"}, "fill": {"$value": "#311f13"}, "edge": {"$value": "#6b4122"}, "text": {"$value": "#fdba74"}, "soft": {"$value": "#52321b"}},
              "4": {"mark": {"$value": "#a78bfa"}, "fill": {"$value": "#251b3f"}, "edge": {"$value": "#543d8a"}, "text": {"$value": "#c4b5fd"}, "soft": {"$value": "#3c2b63"}},
              "5": {"mark": {"$value": "#a8a29e"}, "fill": {"$value": "#242320"}, "edge": {"$value": "#4a4842"}, "text": {"$value": "#d6d3d1"}, "soft": {"$value": "#3a3833"}}
            },
            "chart": {
              "1": {"$value": "#60a5fa"},
              "2": {"$value": "#fb923c"},
              "3": {"$value": "#14b8a6"}
            },
            "magnitude": ["#1a1a1a", "#7a7a7a", "#e8e8e8"]
          }
        }
        """;
}
