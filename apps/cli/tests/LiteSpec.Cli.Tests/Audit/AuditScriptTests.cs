using System.Text;
using LiteSpec.Cli.Audit;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests that the embedded audit script implements the six surgical DOM invariants with its policy plumbing.</summary>
public sealed class AuditScriptTests
{
    /// <summary>The embedded audit script reports every Tier 2 DOM invariant finding code.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script reports every DOM invariant finding code")]
    public void EmbeddedAuditScriptReportsEveryInvariantCode()
    {
        var script = ReadScript();

        foreach (var expectedCode in new[]
        {
            "horizontal-overflow",
            "heading-missing",
            "heading-duplicate",
            "card-nesting-invalid",
            "raw-text-leak",
            "default-locale-mismatch",
            "focus-visible-missing",
            "overlay-open-failed",
            "overlay-escape-failed",
            "overlay-scroll-locked",
            "overlay-focus-lost",
        })
        {
            Assert.Contains(expectedCode, script, StringComparison.Ordinal);
        }
    }

    /// <summary>The embedded audit script reports no pixel, geometry, casing, or page type drift code.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script reports no pixel sensor finding code")]
    public void EmbeddedAuditScriptReportsNoPixelSensorCode()
    {
        var script = ReadScript();

        foreach (var removedCode in new[]
        {
            "element-overlap-shown",
            "surface-nesting-invalid",
            "text-code-invalid",
            "primary-action-duplicate",
            "field-surface-missing",
            "page-type-width-drift",
            "route-geometry-drift",
            "route-shift-failed",
            "navigation-focus-lost",
            "status-text-duplicate",
            "text-wrap-invalid",
            "section-top-invalid",
            "surface-count-exceeded",
            "overlay-position-invalid",
            "contrast-insufficient",
            "viewport-padding-missing",
            "column-edge-misaligned",
            "destructive-action-tone-invalid",
        })
        {
            Assert.DoesNotContain(removedCode, script, StringComparison.Ordinal);
        }

        foreach (var removedSensor in new[]
        {
            "consumerSensors",
            "casingConsistency",
            "destructiveVerbs",
            "headerGeometry",
            "surfaceCount",
            "data-page-type",
        })
        {
            Assert.DoesNotContain(removedSensor, script, StringComparison.Ordinal);
        }
    }

    /// <summary>The embedded audit script reads the resolved policy, honors off levels, and tags the focus finding with its sensor.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "embedded audit script reads the policy honors off levels and tags the focus sensor")]
    public void EmbeddedAuditScriptReadsPolicyLevelsAndTagsFocusSensor()
    {
        var script = ReadScript();

        Assert.Contains("config.policy", script, StringComparison.Ordinal);
        Assert.Contains("policy.levels", script, StringComparison.Ordinal);
        Assert.Contains("sensorOn", script, StringComparison.Ordinal);
        Assert.Contains("sensorOn('visibleFocus')", script, StringComparison.Ordinal);
        Assert.Contains("'visibleFocus'", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script checks exactly one visible h1, zero horizontal overflow, and zero nested cards.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script checks one heading no overflow and no nested cards")]
    public void EmbeddedAuditScriptChecksHeadingOverflowAndCardNesting()
    {
        var script = ReadScript();

        Assert.Contains("querySelectorAll('h1')", script, StringComparison.Ordinal);
        Assert.Contains("document.documentElement.scrollWidth", script, StringComparison.Ordinal);
        Assert.Contains("[data-slot=\"card\"] [data-slot=\"card\"]", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script leaks no raw identifiers, keys, or placeholders, allowing purposeful identifiers.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script reports leaked raw text with allowed identifiers")]
    public void EmbeddedAuditScriptReportsLeakedRawText()
    {
        var script = ReadScript();

        Assert.Contains("raw-text-leak", script, StringComparison.Ordinal);
        Assert.Contains("data-allow-identifier", script, StringComparison.Ordinal);
        Assert.Contains("[object Object]", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script matches the document language against the expected default on an anonymous load.</summary>
    /// <proves>litespec/core/ui-verification#match-the-default-locale-on-a-fresh-anonymous-load</proves>
    [Fact(DisplayName = "embedded audit script matches the document language on an anonymous load")]
    public void EmbeddedAuditScriptMatchesDocumentLanguage()
    {
        var script = ReadScript();

        Assert.Contains("expectedLang", script, StringComparison.Ordinal);
        Assert.Contains("isAnonymous", script, StringComparison.Ordinal);
        Assert.Contains("default-locale-mismatch", script, StringComparison.Ordinal);
        Assert.Contains("document.documentElement.getAttribute('lang')", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script drives dialog triggers through open and Escape dismissal modes.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script drives dialog triggers through open and dismissal modes")]
    public void EmbeddedAuditScriptDrivesOverlayOpenAndDismissal()
    {
        var script = ReadScript();

        foreach (var mode in new[] { "overlay-count", "overlay-click", "overlay-open-check", "overlay-close-check" })
        {
            Assert.Contains(mode, script, StringComparison.Ordinal);
        }

        Assert.Contains("[data-dialog-trigger]", script, StringComparison.Ordinal);
        Assert.Contains("document.body.style.overflow", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script judges keyboard focus by an outline, ring, or shadow change.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script judges focus by an outline ring or shadow change")]
    public void EmbeddedAuditScriptJudgesFocusByAVisibleChange()
    {
        var script = ReadScript();

        Assert.Contains("outlineStyle", script, StringComparison.Ordinal);
        Assert.Contains("boxShadow", script, StringComparison.Ordinal);
        Assert.Contains("preventScroll", script, StringComparison.Ordinal);
    }

    /// <summary>Reads the embedded audit script text.</summary>
    /// <returns>The script text.</returns>
    static string ReadScript()
    {
        using var stream = typeof(AuditCommand).Assembly.GetManifestResourceStream("LiteSpec.Audit.audit.js");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
