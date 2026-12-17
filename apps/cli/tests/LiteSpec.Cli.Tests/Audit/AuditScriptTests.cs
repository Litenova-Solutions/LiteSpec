using System.Text;
using System.Text.RegularExpressions;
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

    /// <summary>The embedded audit script drives overlay triggers through open and Escape dismissal modes.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script drives overlay triggers through open and dismissal modes")]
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

    /// <summary>The embedded audit script probes dialog, menu, and popover triggers, capped per page, and marks the clicked trigger for the focus return check.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script probes menu and popover triggers capped per page")]
    public void EmbeddedAuditScriptProbesMenuAndPopoverTriggersCappedPerPage()
    {
        var script = ReadScript();

        Assert.Contains("[aria-haspopup=\"dialog\"]", script, StringComparison.Ordinal);
        Assert.Contains("[aria-haspopup=\"menu\"]", script, StringComparison.Ordinal);
        Assert.Contains("[data-popover-trigger]", script, StringComparison.Ordinal);
        Assert.Contains("overlayTriggerSelector", script, StringComparison.Ordinal);
        Assert.Contains("data-litespec-audit-trigger", script, StringComparison.Ordinal);
        Assert.Contains("config.maxOverlayTriggers", script, StringComparison.Ordinal);
        Assert.Contains("maxOverlayTriggersPerPage", script, StringComparison.Ordinal);
        Assert.Contains(".slice(0, maxOverlayTriggersPerPage)", script, StringComparison.Ordinal);
        Assert.Contains("overlayTriggers()", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script recognizes open menu and popover content as overlays for the open and Escape close checks.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script recognizes menu and popover overlays")]
    public void EmbeddedAuditScriptRecognizesMenuAndPopoverOverlays()
    {
        var script = ReadScript();

        Assert.Contains("[role=\"menu\"]", script, StringComparison.Ordinal);
        Assert.Contains("[data-popover-content][data-state=\"open\"]", script, StringComparison.Ordinal);
        Assert.Contains("[data-slot=\"popover-content\"]", script, StringComparison.Ordinal);
        Assert.Contains("[data-slot=\"dropdown-menu-content\"]", script, StringComparison.Ordinal);
        Assert.Contains("[data-slot=\"dropdown-menu-sub-content\"]", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script does not select listbox triggers as overlay triggers.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script does not select listbox triggers as overlay triggers")]
    public void EmbeddedAuditScriptExcludesListboxTriggers()
    {
        var script = ReadScript();
        var selector = ExtractOverlayTriggerSelector(script);

        Assert.Contains("[data-dialog-trigger]", selector, StringComparison.Ordinal);
        Assert.Contains("[aria-haspopup=\"dialog\"]", selector, StringComparison.Ordinal);
        Assert.Contains("[aria-haspopup=\"menu\"]", selector, StringComparison.Ordinal);
        Assert.Contains("[data-popover-trigger]", selector, StringComparison.Ordinal);
        Assert.DoesNotContain("listbox", selector, StringComparison.Ordinal);
        Assert.DoesNotContain("[aria-haspopup=\"listbox\"]", script, StringComparison.Ordinal);
        Assert.DoesNotContain("listbox", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script caps probed overlay triggers at five per page by default.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script caps probed overlay triggers at five per page by default")]
    public void EmbeddedAuditScriptCapsOverlayTriggersAtFiveByDefault()
    {
        var script = ReadScript();

        var match = Regex.Match(
            script,
            @"maxOverlayTriggersPerPage = .*?:\s*(\d+)\s*;",
            RegexOptions.Singleline);
        Assert.True(match.Success, "The audit script declares a default overlay trigger cap.");
        Assert.Equal("5", match.Groups[1].Value);

        var triggers = ExtractOverlayTriggersFunction(script);
        Assert.Contains(".slice(0, maxOverlayTriggersPerPage)", triggers, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script filters hidden and disabled triggers before applying the per-page cap.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script filters hidden and disabled triggers before the cap")]
    public void EmbeddedAuditScriptFiltersHiddenAndDisabledOverlayTriggers()
    {
        var script = ReadScript();
        var triggers = ExtractOverlayTriggersFunction(script);

        Assert.Contains("visible(element)", triggers, StringComparison.Ordinal);
        Assert.Contains("!element.matches(':disabled')", triggers, StringComparison.Ordinal);
        Assert.Contains("element.getAttribute('aria-disabled') !== 'true'", triggers, StringComparison.Ordinal);
        Assert.True(
            triggers.IndexOf(".filter(", StringComparison.Ordinal)
                < triggers.IndexOf(".slice(0, maxOverlayTriggersPerPage)", StringComparison.Ordinal),
            "Hidden and disabled triggers are filtered before the per-page cap applies.");
    }

    /// <summary>The embedded audit script snapshots visible overlays before clicking a trigger and requires a new overlay to open.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script requires a new overlay after clicking a trigger")]
    public void EmbeddedAuditScriptRequiresNewOverlayAfterTriggerClick()
    {
        var script = ReadScript();

        Assert.Contains("data-litespec-audit-overlay-before-click", script, StringComparison.Ordinal);

        var clickSection = ExtractSection(script, "mode === 'overlay-click'", "mode === 'overlay-open-check'");
        Assert.Contains("visibleOverlaysBeforeClick", clickSection, StringComparison.Ordinal);
        Assert.True(
            clickSection.IndexOf("setAttribute(overlayBeforeClickAttribute", StringComparison.Ordinal)
                < clickSection.IndexOf("trigger.click()", StringComparison.Ordinal),
            "Visible overlays are marked before the trigger is clicked.");

        var openCheck = ExtractSection(script, "mode === 'overlay-open-check'", "mode === 'overlay-close-check'");
        Assert.Contains("newOverlays", openCheck, StringComparison.Ordinal);
        Assert.Contains("overlayBeforeClickAttribute", openCheck, StringComparison.Ordinal);
        Assert.Contains("!== 'visible'", openCheck, StringComparison.Ordinal);
        Assert.Contains("if (newOverlays.length === 0)", openCheck, StringComparison.Ordinal);
        Assert.Contains("overlay-open-failed", openCheck, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script requires focus to return to the opening trigger after Escape closes the overlay.</summary>
    /// <proves>litespec/core/ui-verification#verify-interactive-overlay-dismissal</proves>
    [Fact(DisplayName = "embedded audit script requires focus return to the trigger after Escape")]
    public void EmbeddedAuditScriptRequiresFocusReturnToTriggerAfterEscape()
    {
        var script = ReadScript();

        Assert.Contains("active === trigger || trigger.contains(active)", script, StringComparison.Ordinal);
        Assert.DoesNotContain("active === document.body", script, StringComparison.Ordinal);
        Assert.DoesNotContain("active === document.documentElement", script, StringComparison.Ordinal);

        var closeCheck = ExtractSection(script, "mode === 'overlay-close-check'", "Exactly one visible h1");
        Assert.Contains("if (!returnedToTrigger)", closeCheck, StringComparison.Ordinal);
        Assert.Contains("overlay-focus-lost", closeCheck, StringComparison.Ordinal);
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

    /// <summary>Extracts the overlay trigger selector value from the audit script.</summary>
    /// <param name="script">The audit script text.</param>
    /// <returns>The overlay trigger selector.</returns>
    static string ExtractOverlayTriggerSelector(string script)
    {
        const string marker = "const overlayTriggerSelector = '";
        var start = script.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(start >= 0, "The audit script declares an overlay trigger selector.");
        start += marker.Length;
        var end = script.IndexOf("';", start, StringComparison.Ordinal);
        Assert.True(end > start, "The overlay trigger selector is terminated.");
        return script[start..end];
    }

    /// <summary>Extracts the overlay trigger selection function from the audit script.</summary>
    /// <param name="script">The audit script text.</param>
    /// <returns>The overlay trigger selection function text.</returns>
    static string ExtractOverlayTriggersFunction(string script)
    {
        const string marker = "const overlayTriggers =";
        const string terminator = ".slice(0, maxOverlayTriggersPerPage);";
        var start = script.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(start >= 0, "The audit script declares the overlay trigger selection.");
        var end = script.IndexOf(terminator, start, StringComparison.Ordinal);
        Assert.True(end > start, "The overlay trigger selection applies the per-page cap.");
        return script[start..(end + terminator.Length)];
    }

    /// <summary>Extracts the audit script text between two markers.</summary>
    /// <param name="script">The audit script text.</param>
    /// <param name="startMarker">The marker where the section starts.</param>
    /// <param name="endMarker">The marker where the section ends.</param>
    /// <returns>The section text.</returns>
    static string ExtractSection(string script, string startMarker, string endMarker)
    {
        var start = script.IndexOf(startMarker, StringComparison.Ordinal);
        Assert.True(start >= 0, "The audit script contains the section start marker.");
        var end = script.IndexOf(endMarker, start, StringComparison.Ordinal);
        Assert.True(end > start, "The audit script contains the section end marker after its start.");
        return script[start..end];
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
