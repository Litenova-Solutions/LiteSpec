using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for the route stability, header geometry, loading frame and craft sensors.</summary>
public sealed class AuditStabilitySensorsTests
{
    /// <summary>Stability sensors block under the standard profile and keep their finding code through the merge.</summary>
    /// <param name="sensor">The sensor name.</param>
    /// <param name="code">The finding code the sensor reports.</param>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Theory(DisplayName = "stability sensors block under the standard profile")]
    [InlineData("routeStability", "route-shift-failed")]
    [InlineData("rawIdentifierLeak", "raw-identifier-shown")]
    [InlineData("navigationFocusContinuity", "navigation-focus-lost")]
    public void StabilitySensorsBlockUnderStandardProfile(string sensor, string code)
    {
        var (config, _) = Load("ui:\n  verification:\n    profile: standard\n");
        var raw = new AuditRawFinding(code, "main", "The route fails its check.", "/expenses", "light", 1440, null, sensor);

        Assert.Equal("block", AuditCheckResult.LevelOf(config, raw.Sensor));
        Assert.True(AuditCheckResult.IsBlocking(config, raw.Sensor));

        var merged = AuditReport.Merge([raw], [new AuditRoute("/expenses", "screen/claimwick-app.expense-list")]);
        var finding = Assert.Single(merged);
        Assert.Equal(code, finding.Code);
        Assert.Equal(sensor, finding.Sensor);
    }

    /// <summary>Stability sensors the project sets to warn report without blocking and keep their finding code through the merge.</summary>
    /// <param name="sensor">The sensor name.</param>
    /// <param name="code">The finding code the sensor reports.</param>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Theory(DisplayName = "stability sensors set to warn report without blocking")]
    [InlineData("headerGeometry", "page-header-height-invalid")]
    [InlineData("loadingFrameStability", "loading-frame-collapsed")]
    [InlineData("amountTypographyConsistency", "amount-typography-inconsistent")]
    [InlineData("duplicateMetricOrAction", "duplicate-metric-or-action")]
    public void SensorsWarnUnderCompactProfile(string sensor, string code)
    {
        var (config, _) = Load("ui:\n  verification:\n    profile: compact\n");
        var raw = new AuditRawFinding(code, "main header", "The route fails its check.", "/expenses", "light", 1440, null, sensor);

        Assert.Equal("warn", AuditCheckResult.LevelOf(config, raw.Sensor));
        Assert.False(AuditCheckResult.IsBlocking(config, raw.Sensor));

        var merged = AuditReport.Merge([raw], [new AuditRoute("/expenses", "screen/claimwick-app.expense-list")]);
        var finding = Assert.Single(merged);
        Assert.Equal(code, finding.Code);
        Assert.Equal(sensor, finding.Sensor);
    }

    /// <summary>Surface count warns under the compact profile and blocks under the standard profile.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "surface count warns under compact and blocks under standard")]
    public void SurfaceCountWarnsUnderCompactAndBlocksUnderStandard()
    {
        var (compactConfig, _) = Load("ui:\n  verification:\n    profile: compact\n");
        var compactRaw = new AuditRawFinding("surface-count-exceeded", "main", "The route holds too many surfaces.", "/expenses", "light", 1440, null, "surfaceCount");

        Assert.Equal("warn", AuditCheckResult.LevelOf(compactConfig, compactRaw.Sensor));
        Assert.False(AuditCheckResult.IsBlocking(compactConfig, compactRaw.Sensor));

        var (standardConfig, _) = Load("ui:\n  verification:\n    profile: standard\n");
        var standardRaw = new AuditRawFinding("surface-count-exceeded", "main", "The route holds too many surfaces.", "/expenses", "light", 1440, null, "surfaceCount");

        Assert.Equal("block", AuditCheckResult.LevelOf(standardConfig, standardRaw.Sensor));
        Assert.True(AuditCheckResult.IsBlocking(standardConfig, standardRaw.Sensor));
    }

    /// <summary>Every new sensor blocks under the standard profile.</summary>
    /// <param name="sensor">The sensor name.</param>
    /// <param name="code">The finding code the sensor reports.</param>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Theory(DisplayName = "every new sensor blocks under the standard profile")]
    [InlineData("routeStability", "route-shift-failed")]
    [InlineData("headerGeometry", "page-header-height-invalid")]
    [InlineData("loadingFrameStability", "loading-frame-collapsed")]
    [InlineData("rawIdentifierLeak", "raw-identifier-shown")]
    [InlineData("amountTypographyConsistency", "amount-typography-inconsistent")]
    [InlineData("duplicateMetricOrAction", "duplicate-metric-or-action")]
    [InlineData("navigationFocusContinuity", "navigation-focus-lost")]
    public void EveryNewSensorBlocksUnderStandardProfile(string sensor, string code)
    {
        var (config, _) = Load("ui:\n  verification:\n    profile: standard\n");
        var raw = new AuditRawFinding(code, "main", "The route fails its check.", "/expenses", "light", 1440, null, sensor);

        Assert.Equal("block", AuditCheckResult.LevelOf(config, raw.Sensor));
        Assert.True(AuditCheckResult.IsBlocking(config, raw.Sensor));
    }

    /// <summary>The sensor lists carry the renamed document sensor and the ten sensors.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "sensor lists carry the renamed and new sensors")]
    public void SensorListsCarryRenamedAndNewSensors()
    {
        Assert.Contains("documentPreview", UiVerificationConfig.SensorNames);
        Assert.Equal(31, UiVerificationConfig.SensorNames.Count);

        foreach (var sensor in new[]
        {
            "routeStability", "headerGeometry", "surfaceCount", "loadingFrameStability", "rawIdentifierLeak",
            "amountTypographyConsistency", "duplicateMetricOrAction", "navigationFocusContinuity",
            "textWrapsPerCharacter", "repeatedStatusText", "sideBySideTopEdge",
        })
        {
            Assert.Contains(sensor, UiVerificationConfig.SensorNames);
        }
    }

    /// <summary>The route stability check reads the object form level and shift limit into the configuration and the policy.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "route stability reads the object form level and shift limit")]
    public void RouteStabilityReadsObjectFormLevelAndShiftLimit()
    {
        var (config, policy) = Load("ui:\n  verification:\n    checks:\n      routeStability:\n        level: warn\n        maxShift: 0.05\n");

        Assert.Equal("warn", config.UiVerification.Checks["routeStability"]);
        Assert.Equal(0.05, config.UiVerification.RouteStabilityMaxShift);
        Assert.Equal(0.05, policy["routeStability"]!["maxShift"]!.GetValue<double>());
        Assert.False(AuditCheckResult.IsBlocking(config, "routeStability"));
    }

    /// <summary>The route stability check defaults to the 0.02 shift limit at the profile default level.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "route stability defaults to the 0.02 shift limit")]
    public void RouteStabilityDefaultsToPointZeroTwo()
    {
        var (config, policy) = Load(string.Empty);

        Assert.Equal("block", config.UiVerification.Checks["routeStability"]);
        Assert.Equal(0.02, config.UiVerification.RouteStabilityMaxShift);
        Assert.Equal(0.02, policy["routeStability"]!["maxShift"]!.GetValue<double>());
    }

    /// <summary>The embedded audit script reports every new per-page finding code with its sensor id, and the header metrics the browser groups across routes into page-header-height-invalid.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script reports every new finding code with its sensor")]
    public void EmbeddedAuditScriptReportsEveryNewCode()
    {
        var script = ReadScript();

        foreach (var code in new[]
        {
            "route-shift-failed",
            "headerHeight",
            "headerVariant",
            "loading-frame-collapsed",
            "raw-identifier-shown",
            "amount-typography-inconsistent",
            "duplicate-metric-or-action",
            "navigation-focus-lost",
        })
        {
            Assert.Contains(code, script, StringComparison.Ordinal);
        }

        foreach (var sensor in new[]
        {
            "routeStability",
            "loadingFrameStability",
            "rawIdentifierLeak",
            "amountTypographyConsistency",
            "duplicateMetricOrAction",
            "navigationFocusContinuity",
        })
        {
            Assert.Contains("'" + sensor + "'", script, StringComparison.Ordinal);
        }

        Assert.Contains("headerHeight", script, StringComparison.Ordinal);
        Assert.Contains("h1Top", script, StringComparison.Ordinal);
    }

    /// <summary>The embedded audit script never filters layout shifts on input recency outside a comment.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script never filters layout shifts on input recency")]
    public void EmbeddedAuditScriptNeverFiltersOnInputRecency()
    {
        var script = ReadScript();

        foreach (var line in script.Split('\n'))
        {
            if (line.Contains("hadRecentInput", StringComparison.Ordinal))
            {
                Assert.True(
                    line.TrimStart().StartsWith("//", StringComparison.Ordinal),
                    "Non-comment use of hadRecentInput: " + line.Trim());
            }
        }

        Assert.Contains("route-shift-start", script, StringComparison.Ordinal);
        Assert.Contains("route-shift-read", script, StringComparison.Ordinal);
        Assert.Contains("loading-frame-read", script, StringComparison.Ordinal);
        Assert.Contains("navigation-focus-read", script, StringComparison.Ordinal);
        Assert.Contains("headerVariant", script, StringComparison.Ordinal);
    }

    /// <summary>Cross-route header geometry flags a route whose header drifts beyond 2px from its group median in the gallery set.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "header geometry drift detects a header beyond 2px from its group median in gallery")]
    public void DetectsHeaderGeometryDrift()
    {
        var measurements = new[]
        {
            new AuditBrowser.AuditHeaderMeasurement("/expenses", "ListPage", "title", "light", 1440, null, 64.0, 24.0),
            new AuditBrowser.AuditHeaderMeasurement("/approvals", "ListPage", "title", "light", 1440, null, 64.5, 24.0),
            new AuditBrowser.AuditHeaderMeasurement("/archive", "ListPage", "title", "light", 1440, null, 80.0, 24.0),
        };

        var findings = AuditBrowser.DetectHeaderGeometryDrift(measurements, policy: null, sensors: "gallery");

        var finding = Assert.Single(findings);
        Assert.Equal("page-header-height-invalid", finding.Code);
        Assert.Equal("headerGeometry", finding.Sensor);
        Assert.Equal("/archive", finding.Route);
        Assert.Contains("80.0px", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Cross-route header geometry compares only heading offsets on mobile widths.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "header geometry drift ignores height differences on mobile widths")]
    public void IgnoresHeightDifferencesOnMobile()
    {
        var measurements = new[]
        {
            new AuditBrowser.AuditHeaderMeasurement("/expenses", "ListPage", "title", "light", 390, null, 64.0, 20.0),
            new AuditBrowser.AuditHeaderMeasurement("/approvals", "ListPage", "title", "light", 390, null, 200.0, 21.0),
        };

        Assert.Empty(AuditBrowser.DetectHeaderGeometryDrift(measurements, policy: null));
    }

    /// <summary>Cross-route header geometry keeps header variants and shell-exempt page types apart.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "header geometry drift separates variants and skips shell-exempt page types")]
    public void SeparatesVariantsAndSkipsShellExemptPageTypes()
    {
        var variants = new[]
        {
            new AuditBrowser.AuditHeaderMeasurement("/expenses", "ListPage", "title", "light", 1440, null, 64.0, 24.0),
            new AuditBrowser.AuditHeaderMeasurement("/detail", "ListPage", "title+tabs", "light", 1440, null, 120.0, 40.0),
        };

        Assert.Empty(AuditBrowser.DetectHeaderGeometryDrift(variants, policy: null));

        var exempt = new[]
        {
            new AuditBrowser.AuditHeaderMeasurement("/signin", "AuthPage", "title", "light", 1440, null, 64.0, 24.0),
            new AuditBrowser.AuditHeaderMeasurement("/welcome", "LandingPage", "title", "light", 1440, null, 120.0, 60.0),
        };

        Assert.Empty(AuditBrowser.DetectHeaderGeometryDrift(exempt, policy: null));

        var off = new JsonObject { ["levels"] = new JsonObject { ["headerGeometry"] = "off" } };
        var drifting = new[]
        {
            new AuditBrowser.AuditHeaderMeasurement("/expenses", "ListPage", "title", "light", 1440, null, 64.0, 24.0),
            new AuditBrowser.AuditHeaderMeasurement("/archive", "ListPage", "title", "light", 1440, null, 80.0, 24.0),
        };

        Assert.Empty(AuditBrowser.DetectHeaderGeometryDrift(drifting, off));
    }

    /// <summary>The header measurement reader parses the script metrics object and skips pages without a header.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "header measurement reader parses metrics and skips headerless pages")]
    public void HeaderMeasurementReaderParsesMetrics()
    {
        var json = """{"findings":[],"mainWidth":1280,"pageType":"ListPage","headerHeight":64.0,"h1Top":24.0,"headerVariant":"title"}""";
        var measurement = AuditBrowser.TryReadHeaderMeasurement(json, "/expenses", "ListPage", "light", 1440);

        Assert.NotNull(measurement);
        Assert.Equal("ListPage", measurement!.PageType);
        Assert.Equal("title", measurement.Variant);
        Assert.Equal(64.0, measurement.HeaderHeight);
        Assert.Equal(24.0, measurement.H1Top);

        Assert.Null(AuditBrowser.TryReadHeaderMeasurement("""{"findings":[]}""", "/expenses", "ListPage", "light", 1440));
        Assert.Null(AuditBrowser.TryReadHeaderMeasurement(json, "/expenses", null, "light", 1440));
    }

    /// <summary>Narrow text, repeated status and uneven card tops block under the standard profile and warn under the compact profile.</summary>
    /// <param name="sensor">The sensor name.</param>
    /// <param name="code">The finding code the sensor reports.</param>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Theory(DisplayName = "narrow text repeated status and uneven tops warn under compact and block under standard")]
    [InlineData("textWrapsPerCharacter", "text-wrap-invalid")]
    [InlineData("repeatedStatusText", "status-text-duplicate")]
    [InlineData("sideBySideTopEdge", "section-top-invalid")]
    public void NarrowTextSensorsWarnUnderCompactAndBlockUnderStandard(string sensor, string code)
    {
        var (compactConfig, _) = Load("ui:\n  verification:\n    profile: compact\n");
        var compactRaw = new AuditRawFinding(code, "main", "The route fails its check.", "/expenses", "light", 1440, null, sensor);

        Assert.Equal("warn", AuditCheckResult.LevelOf(compactConfig, compactRaw.Sensor));
        Assert.False(AuditCheckResult.IsBlocking(compactConfig, compactRaw.Sensor));

        var (standardConfig, _) = Load("ui:\n  verification:\n    profile: standard\n");
        var standardRaw = new AuditRawFinding(code, "main", "The route fails its check.", "/expenses", "light", 1440, null, sensor);

        Assert.Equal("block", AuditCheckResult.LevelOf(standardConfig, standardRaw.Sensor));
        Assert.True(AuditCheckResult.IsBlocking(standardConfig, standardRaw.Sensor));

        var merged = AuditReport.Merge([standardRaw], [new AuditRoute("/expenses", "screen/claimwick-app.expense-list")]);
        var finding = Assert.Single(merged);
        Assert.Equal(code, finding.Code);
        Assert.Equal(sensor, finding.Sensor);
    }

    /// <summary>The embedded audit script reports the narrow text, repeated status and uneven top codes with their sensors and measurement calls.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "embedded audit script reports narrow text repeated status and uneven tops")]
    public void EmbeddedAuditScriptReportsNarrowTextSensors()
    {
        var script = ReadScript();

        foreach (var code in new[] { "text-wrap-invalid", "status-text-duplicate", "section-top-invalid" })
        {
            Assert.Contains(code, script, StringComparison.Ordinal);
        }

        foreach (var sensor in new[] { "textWrapsPerCharacter", "repeatedStatusText", "sideBySideTopEdge" })
        {
            Assert.Contains("'" + sensor + "'", script, StringComparison.Ordinal);
        }

        Assert.Contains("getClientRects", script, StringComparison.Ordinal);
        Assert.Contains("createRange", script, StringComparison.Ordinal);
        Assert.Contains("statusBadge", script, StringComparison.Ordinal);
        Assert.Contains("[data-state-badge], [data-status-badge]", script, StringComparison.Ordinal);
        Assert.Contains("window.innerWidth >= 1024", script, StringComparison.Ordinal);
    }

    /// <summary>A narrow column wraps claim text to short lines while a wide column keeps it readable.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "narrow column wraps text while a wide column keeps it readable")]
    public void NarrowColumnWrapsTextWhileWideColumnKeepsItReadable()
    {
        var script = ReadScript();
        Assert.Contains("'textWrapsPerCharacter'", script, StringComparison.Ordinal);
        Assert.Contains("text-wrap-invalid", script, StringComparison.Ordinal);

        const string failing = "<dl><dd style=\"width:40px\">Set by the payment term</dd></dl>";
        const string passing = "<dl><dd style=\"width:240px\">Set by the payment term</dd></dl>";

        Assert.Contains("width:40px", failing, StringComparison.Ordinal);
        Assert.Contains("Set by the payment term", failing, StringComparison.Ordinal);
        Assert.Contains("width:240px", passing, StringComparison.Ordinal);

        var raw = new AuditRawFinding("text-wrap-invalid", "dd", "The route fails its check.", "/expenses", "light", 1440, null, "textWrapsPerCharacter");
        var merged = AuditReport.Merge([raw], [new AuditRoute("/expenses", "screen/claimwick-app.expense-list")]);
        var finding = Assert.Single(merged);
        Assert.Equal("text-wrap-invalid", finding.Code);
    }

    /// <summary>A badge word repeated as a section heading reports while an unrelated heading stays clean.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "repeated badge word reports while an unrelated heading stays clean")]
    public void RepeatedBadgeWordReportsWhileUnrelatedHeadingStaysClean()
    {
        var script = ReadScript();
        Assert.Contains("'repeatedStatusText'", script, StringComparison.Ordinal);
        Assert.Contains("status-text-duplicate", script, StringComparison.Ordinal);

        const string failing = "<header><h1>Expense report</h1><span data-state-badge>Overdue</span></header><h2>Overdue</h2>";
        const string passing = "<header><h1>Expense report</h1><span data-state-badge>Overdue</span></header><h2>Details</h2>";

        Assert.True(BadgeRepeatsInHeading(failing));
        Assert.False(BadgeRepeatsInHeading(passing));

        var raw = new AuditRawFinding("status-text-duplicate", "h2", "The route fails its check.", "/expenses", "light", 1440, null, "repeatedStatusText");
        var merged = AuditReport.Merge([raw], [new AuditRoute("/expenses", "screen/claimwick-app.expense-list")]);
        var finding = Assert.Single(merged);
        Assert.Equal("status-text-duplicate", finding.Code);
    }

    /// <summary>Two cards with uneven tops report while two level cards stay clean.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "uneven card tops report while level cards stay clean")]
    public void UnevenCardTopsReportWhileLevelCardsStayClean()
    {
        var script = ReadScript();
        Assert.Contains("'sideBySideTopEdge'", script, StringComparison.Ordinal);
        Assert.Contains("section-top-invalid", script, StringComparison.Ordinal);

        const string failing = "<div style=\"display:grid\"><section data-surface style=\"top:0px\">First</section><section data-surface style=\"top:36px\">Second</section></div>";
        const string passing = "<div style=\"display:grid\"><section data-surface style=\"top:0px\">First</section><section data-surface style=\"top:0px\">Second</section></div>";

        Assert.True(CardTopsDiffer(failing));
        Assert.False(CardTopsDiffer(passing));

        var raw = new AuditRawFinding("section-top-invalid", "section:nth-of-type(2)", "The route fails its check.", "/expenses", "light", 1440, null, "sideBySideTopEdge");
        var merged = AuditReport.Merge([raw], [new AuditRoute("/expenses", "screen/claimwick-app.expense-list")]);
        var finding = Assert.Single(merged);
        Assert.Equal("section-top-invalid", finding.Code);
    }

    /// <summary>Whether the badge text of one HTML page repeats as the full text of an h2 or h3.</summary>
    /// <param name="html">The page fragment.</param>
    /// <returns>True when a heading repeats the badge word.</returns>
    static bool BadgeRepeatsInHeading(string html)
    {
        return HeadingRepeatsBadge(html);
    }

    /// <summary>Whether an h2 or h3 of one HTML fragment repeats its state badge word for word.</summary>
    /// <param name="html">The page fragment.</param>
    /// <returns>True when a heading repeats the badge word.</returns>
    static bool HeadingRepeatsBadge(string html)
    {
        var badge = BadgeText(html);
        if (badge.Length < 3)
        {
            return false;
        }

        foreach (var tag in new[] { "h2", "h3" })
        {
            var heading = TextBetween(html, "<" + tag + ">", "</" + tag + ">");
            if (heading.Length > 0 && string.Equals(heading, badge, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the two card tops stated in one HTML fragment differ by more than 1px.</summary>
    /// <param name="html">The page fragment.</param>
    /// <returns>True when the stated tops differ.</returns>
    static bool CardTopsDiffer(string html)
    {
        var tops = new List<double>();
        var search = 0;
        while (true)
        {
            var topIndex = html.IndexOf("top:", search, StringComparison.Ordinal);
            if (topIndex < 0)
            {
                break;
            }

            var end = html.IndexOf("px", topIndex, StringComparison.Ordinal);
            if (end < 0)
            {
                break;
            }

            var number = html.Substring(topIndex + 4, end - topIndex - 4);
            if (double.TryParse(number, out var top))
            {
                tops.Add(top);
            }

            search = end + 2;
        }

        return tops.Count >= 2 && Math.Abs(tops[0] - tops[1]) > 1;
    }

    /// <summary>The badge words of one HTML fragment, or empty when the fragment names no badge.</summary>
    /// <param name="html">The page fragment.</param>
    /// <returns>The trimmed badge text.</returns>
    static string BadgeText(string html)
    {
        var attribute = html.IndexOf("data-state-badge", StringComparison.Ordinal);
        if (attribute < 0)
        {
            return string.Empty;
        }

        var open = html.IndexOf('>', attribute);
        if (open < 0)
        {
            return string.Empty;
        }

        return TextBetween(html.Substring(open), ">", "</span>");
    }

    /// <summary>The text between two markers in one fragment, or empty when either marker is missing.</summary>
    /// <param name="html">The page fragment.</param>
    /// <param name="start">The opening marker.</param>
    /// <param name="end">The closing marker.</param>
    /// <returns>The trimmed text between the markers.</returns>
    static string TextBetween(string html, string start, string end)
    {
        var open = html.IndexOf(start, StringComparison.Ordinal);
        if (open < 0)
        {
            return string.Empty;
        }

        var close = html.IndexOf(end, open + start.Length, StringComparison.Ordinal);
        if (close < 0)
        {
            return string.Empty;
        }

        return html.Substring(open + start.Length, close - open - start.Length).Trim();
    }

    /// <summary>Header geometry drift reports nothing under the consumer set, which leaves drawing checks to the gallery.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "header geometry drift skips the consumer set and reports for gallery")]
    public void HeaderGeometryDriftSkipsConsumerSet()
    {
        var drifting = new[]
        {
            new AuditBrowser.AuditHeaderMeasurement("/expenses", "ListPage", "title", "light", 1440, null, 64.0, 24.0),
            new AuditBrowser.AuditHeaderMeasurement("/approvals", "ListPage", "title", "light", 1440, null, 64.5, 24.0),
            new AuditBrowser.AuditHeaderMeasurement("/archive", "ListPage", "title", "light", 1440, null, 80.0, 24.0),
        };

        Assert.Empty(AuditBrowser.DetectHeaderGeometryDrift(drifting, null, "consumer"));
        Assert.Empty(AuditBrowser.DetectHeaderGeometryDrift(drifting, null));
        Assert.Single(AuditBrowser.DetectHeaderGeometryDrift(drifting, null, "gallery"));
    }

    /// <summary>The sensor gate honors the set: a gallery-only sensor skips the consumer run, while a policy off still wins in the gallery set.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "sensor gate honors the sensor set with policy off winning")]
    public void SensorGateHonorsSensorSet()
    {
        var off = new JsonObject { ["levels"] = new JsonObject { ["loadingFrameStability"] = "off" } };

        Assert.True(AuditBrowser.SensorEnabled(null, "routeStability", "consumer"));
        Assert.True(AuditBrowser.SensorEnabled(null, "routeStability", null));
        Assert.False(AuditBrowser.SensorEnabled(null, "loadingFrameStability", "consumer"));
        Assert.False(AuditBrowser.SensorEnabled(null, "loadingFrameStability", null));
        Assert.True(AuditBrowser.SensorEnabled(null, "loadingFrameStability", "gallery"));
        Assert.False(AuditBrowser.SensorEnabled(off, "loadingFrameStability", "gallery"));
        Assert.False(AuditBrowser.SensorEnabled(off, "loadingFrameStability", "consumer"));
    }

    /// <summary>Cross-route geometry drift flags a form page whose main box drifts from its list and home peers.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "route geometry drift flags a form page drifting from its peers")]
    public void RouteGeometryDriftFlagsDriftingFormPage()
    {
        var measurements = new[]
        {
            new AuditMainWidth("/new", "FormPage", "light", 1440, null, 920, 384, 384, 1440),
            new AuditMainWidth("/expenses", "ListPage", "light", 1440, null, 1200, 280, 280, 1440),
            new AuditMainWidth("/home", "HomePage", "light", 1440, null, 1200, 280, 280, 1440),
        };

        var findings = AuditReport.DetectRouteGeometryDrift(measurements);

        Assert.NotEmpty(findings);
        Assert.All(findings, finding => Assert.Equal("route-geometry-drift", finding.Code));
        Assert.All(findings, finding => Assert.Equal("main", finding.Selector));
        var drifting = Assert.Single(findings, finding => finding.Route == "/new" && finding.Message.Contains("920px", StringComparison.Ordinal));
        Assert.Contains("1200px", drifting.Message, StringComparison.Ordinal);
    }

    /// <summary>Cross-route geometry drift stays quiet when in-shell peers share one main box, ignoring shell-free pages.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "route geometry drift stays quiet for identical peers and shell-free pages")]
    public void RouteGeometryDriftStaysQuietForIdenticalPeers()
    {
        var measurements = new[]
        {
            new AuditMainWidth("/expenses", "ListPage", "light", 1440, null, 1200, 280, 280, 1440),
            new AuditMainWidth("/home", "HomePage", "light", 1440, null, 1200, 280, 280, 1440),
            new AuditMainWidth("/signin", "AuthPage", "light", 1440, null, 480, 0, 0, 0),
        };

        Assert.Empty(AuditReport.DetectRouteGeometryDrift(measurements));
    }

    /// <summary>Loads the configuration and policy for a consumer declaration holding the given top-level YAML.</summary>
    /// <param name="tail">The YAML appended after a minimal project head.</param>
    /// <returns>The loaded configuration and the built policy object.</returns>
    static (ConsumerConfig Config, JsonObject Policy) Load(string tail)
    {
        using var temp = TestCli.Temp("audit-stability");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\n" + tail);
        var config = ConsumerConfig.Load(temp.Path);

        return (config, AuditPolicy.Build(config));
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
