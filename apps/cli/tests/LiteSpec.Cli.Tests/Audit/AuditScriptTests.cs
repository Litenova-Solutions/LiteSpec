using System.Text;
using LiteSpec.Cli.Audit;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests that the embedded audit script implements every contract sensor with its policy plumbing.</summary>
public sealed class AuditScriptTests
{
    /// <summary>The embedded audit script reports every contract finding code.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "embedded audit script reports every contract finding code")]
    public void EmbeddedAuditScriptReportsEveryContractCode()
    {
        var script = ReadScript();

        foreach (var expectedCode in new[]
        {
            "element-overlap-shown",
            "chart-label-overlap-shown",
            "control-gap-failed",
            "surface-radius-invalid",
            "button-contrast-failed",
            "control-cursor-missing",
            "tab-border-duplicate",
            "table-footer-gap-invalid",
            "tab-position-invalid",
            "form-row-invalid",
            "breadcrumb-invalid",
            "section-surface-missing",
            "destructive-action-tone-invalid",
            "overlay-button-order-invalid",
            "header-anatomy-invalid",
            "copy-casing-invalid",
        })
        {
            Assert.Contains(expectedCode, script, StringComparison.Ordinal);
        }
    }

    /// <summary>The embedded audit script reads the resolved policy, honors off levels and tags each finding with its sensor.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "embedded audit script reads the policy honors off levels and tags sensors")]
    public void EmbeddedAuditScriptReadsPolicyLevelsAndTagsSensors()
    {
        var script = ReadScript();

        Assert.Contains("config.policy", script, StringComparison.Ordinal);
        Assert.Contains("policy.levels", script, StringComparison.Ordinal);
        Assert.Contains("sensorOn", script, StringComparison.Ordinal);
        Assert.Contains("sensor", script, StringComparison.Ordinal);

        foreach (var sensorId in new[]
        {
            "overlap",
            "svgLabelCollision",
            "minControlGap",
            "radiusConsistency",
            "buttonContrast",
            "cursorPointer",
            "noDoubleBorders",
            "noTableBottomGap",
            "tabLayoutJump",
            "formGridParity",
            "breadcrumbContract",
            "noUncardedContent",
            "destructiveActionTone",
            "overlayButtonOrder",
            "headerAnatomy",
            "casingConsistency",
        })
        {
            Assert.Contains("'" + sensorId + "'", script, StringComparison.Ordinal);
        }

        Assert.Contains("headerActions", script, StringComparison.Ordinal);
        Assert.Contains("tableFooter", script, StringComparison.Ordinal);
        Assert.Contains("destructiveVerbs", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script clicks every tab of the page tablist and reports moves over 2px and changed header actions.</summary>
    /// <proves>litespec/core/ui-verification#render-shared-components-with-stress-content</proves>
    [Fact(DisplayName = "embedded audit script checks tab layout across every tab")]
    public void EmbeddedAuditScriptChecksTabLayoutAcrossEveryTab()
    {
        var script = ReadScript();

        Assert.Contains("tab-layout", script, StringComparison.Ordinal);
        Assert.Contains("tab-layout-check", script, StringComparison.Ordinal);
        Assert.Contains("tabIndex", script, StringComparison.Ordinal);
        Assert.Contains("tab-position-invalid", script, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The embedded audit script lets a marker win over its structural guess, counts only layout
    ///     shifts from the navigation onward, judges shown words for casing, and reads an outline
    ///     button by its border.
    /// </summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    /// <proves>litespec/core/ui-content#use-consistent-copy-casing</proves>
    [Fact(DisplayName = "embedded audit script reads markers first and judges what a person sees")]
    public void EmbeddedAuditScriptReadsMarkersFirstAndJudgesWhatAPersonSees()
    {
        var script = ReadScript();

        Assert.Contains("markedOr('[data-header-actions]'", script, StringComparison.Ordinal);
        Assert.Contains("markedOr('[data-surface]'", script, StringComparison.Ordinal);
        Assert.Contains("markedOr('[data-form-container]'", script, StringComparison.Ordinal);
        Assert.Contains("entry.startTime >= shiftFrom", script, StringComparison.Ordinal);
        Assert.DoesNotContain("hadRecentInput)", script, StringComparison.Ordinal);
        Assert.Contains("textTransform", script, StringComparison.Ordinal);
        Assert.Contains("querySelectorAll('time,[data-name],[aria-hidden=\"true\"]')", script, StringComparison.Ordinal);
        Assert.Contains("closest('[data-name]')", script, StringComparison.Ordinal);
        Assert.Contains("getAttribute('aria-describedby')", script, StringComparison.Ordinal);
        Assert.Contains("words[i].startsWith('-')", script, StringComparison.Ordinal);
        Assert.Contains("borderedSides(element) >= 3", script, StringComparison.Ordinal);
        Assert.Contains("window.innerWidth >= 640 && submit.getBoundingClientRect().width > 320", script, StringComparison.Ordinal);
        Assert.Contains("'surfaceCount');", script, StringComparison.Ordinal);
        Assert.Contains("label.includes(', ')", script, StringComparison.Ordinal);
        Assert.Contains("(!allowedIdentifier && (guid.test(shown)", script, StringComparison.Ordinal);
        Assert.Contains("drawnBox(control).getBoundingClientRect()", script, StringComparison.Ordinal);
        Assert.Contains("if (sensorOn('formWidth') && window.innerWidth >= 768 && isFormPageType) {", script, StringComparison.Ordinal);
        Assert.Contains("if (floating(control)) {", script, StringComparison.Ordinal);
        Assert.Contains("element.getBoundingClientRect().width < 48", script, StringComparison.Ordinal);
        Assert.Contains("img,picture,canvas,iframe,object,embed,video", script, StringComparison.Ordinal);
        Assert.Contains("state.group === 'sub' && current !== null && current !== state.subNav", script, StringComparison.Ordinal);
        Assert.Contains("fillContrast < 1.02", script, StringComparison.Ordinal);
        Assert.Contains("closest('a,button,label,[role=\"button\"]')", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script gates narrow text, repeated status and uneven tops behind their policy levels with stable codes.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script gates narrow text repeated status and uneven tops")]
    public void EmbeddedAuditScriptGatesNarrowTextSensors()
    {
        var script = ReadScript();

        foreach (var code in new[] { "text-wrap-invalid", "status-text-duplicate", "section-top-invalid" })
        {
            Assert.Contains(code, script, StringComparison.Ordinal);
        }

        foreach (var sensor in new[] { "textWrapsPerCharacter", "repeatedStatusText", "sideBySideTopEdge" })
        {
            Assert.Contains("sensorOn('" + sensor + "')", script, StringComparison.Ordinal);
        }

        Assert.Contains("statusBadge", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script runs the consumer sensor set by default and every sensor for the gallery set.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script runs the consumer set by default and every sensor for gallery")]
    public void EmbeddedAuditScriptGatesSensorSets()
    {
        var script = ReadScript();

        Assert.Contains("config.sensors", script, StringComparison.Ordinal);
        Assert.Contains("'gallery'", script, StringComparison.Ordinal);
        Assert.Contains("consumerSensors", script, StringComparison.Ordinal);
        Assert.Contains("data-page-type", script, StringComparison.Ordinal);

        foreach (var sensor in new[]
        {
            "overlap", "buttonContrast", "routeStability", "rawIdentifierLeak",
            "navigationFocusContinuity", "casingConsistency", "textWrapsPerCharacter", "repeatedStatusText",
        })
        {
            Assert.Contains("'" + sensor + "'", script, StringComparison.Ordinal);
        }
    }

    /// <summary>The embedded audit script reads destructive tone from the package baseline, never from a project knob.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "embedded audit script reads destructive tone from the package baseline")]
    public void EmbeddedAuditScriptReadsDestructiveToneFromBaseline()
    {
        var script = ReadScript();

        Assert.Contains("destructiveVerbs", script, StringComparison.Ordinal);
        Assert.Contains("'delete'", script, StringComparison.Ordinal);
        Assert.DoesNotContain("policy.actions", script, StringComparison.Ordinal);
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
