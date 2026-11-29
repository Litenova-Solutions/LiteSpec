using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for the geometry sensors, session states, cross-route archetype width drift, locale checks, and interactive overlay checks.</summary>
public sealed class AuditSensorsAndStatesTests
{
    /// <summary>The --states option accepts valid state names and preserves order without duplicates.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "states option parses anonymous, authenticated, and no-workspace cleanly")]
    public void ParsesValidStates()
    {
        var (states, error) = AuditOptions.ParseStates("anonymous,authenticated,no-workspace,anonymous");

        Assert.Null(error);
        Assert.Equal(["anonymous", "authenticated", "no-workspace"], states);
    }

    /// <summary>Omitting --states keeps States null for backwards-compatible single-pass runs.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "omitting --states keeps null states")]
    public void OmittingStatesKeepsNull()
    {
        var (states, error) = AuditOptions.ParseStates(null);

        Assert.Null(error);
        Assert.Null(states);
    }

    /// <summary>Invalid or empty --states values report usage errors.</summary>
    /// <param name="raw">The invalid --states argument.</param>
    /// <param name="expected">The expected error message substring.</param>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Theory(DisplayName = "invalid or empty --states reports a usage error")]
    [InlineData("", "Option --states needs a value.")]
    [InlineData("guest", "Unknown state 'guest'. Use anonymous, authenticated, or no-workspace.")]
    public void RejectsInvalidStates(string raw, string expected)
    {
        var result = TestCli.Run("ui", "audit", "--base-url", "http://localhost:4173", "--states", raw);

        Assert.Equal(2, result.Status);
        Assert.Contains(expected, result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Storage state filtering clears state for anonymous and strips workspace keys for no-workspace.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "storage state filters anonymous and no-workspace passes")]
    public void FiltersStorageStatePerPass()
    {
        var state = new AuditStorage.State(
            [
                new AuditStorage.Cookie("session", "abc", "localhost", "/", null, true, false, "Lax"),
                new AuditStorage.Cookie("active_workspace", "ws-1", "localhost", "/", null, false, false, "Lax"),
            ],
            [
                new AuditStorage.Origin(
                    "http://localhost:4173",
                    [
                        new AuditStorage.LocalEntry("theme", "dark"),
                        new AuditStorage.LocalEntry("workspaceId", "ws-1"),
                    ]),
            ]);

        Assert.Null(AuditBrowser.StorageForState(state, "anonymous"));

        var noWorkspace = AuditBrowser.StorageForState(state, "no-workspace");
        Assert.NotNull(noWorkspace);
        var cookie = Assert.Single(noWorkspace!.Cookies);
        Assert.Equal("session", cookie.Name);
        var entry = Assert.Single(Assert.Single(noWorkspace.Origins).Entries);
        Assert.Equal("theme", entry.Name);

        var authenticated = AuditBrowser.StorageForState(state, "authenticated");
        Assert.Same(state, authenticated);
    }

    /// <summary>Merging, formatting, and screenshot naming keep findings separate per state when states are active.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "report merging and formatting separate findings by state when present")]
    public void SeparatesFindingsByState()
    {
        var routes = new[] { new AuditRoute("/loans", "screen/library-app.loan-list") };
        var raw = new[]
        {
            new AuditRawFinding("default-locale-mismatch", "html", "Expected 'nl'.", "/loans", "light", 1440, "anonymous"),
            new AuditRawFinding("default-locale-mismatch", "html", "Expected 'nl'.", "/loans", "light", 390, "anonymous"),
            new AuditRawFinding("heading-missing", "main", "No h1.", "/loans", "light", 1440, "authenticated"),
        };

        var merged = AuditReport.Merge(raw, routes);

        Assert.Equal(2, merged.Count);
        Assert.Equal("anonymous", merged[0].State);
        Assert.Equal([390, 1440], merged[0].Widths);
        Assert.Equal("/loans [anonymous light 390,1440] [default-locale-mismatch] Expected 'nl'. (html)", AuditReport.Line(merged[0]));
        Assert.Equal("loans--anonymous--light--390.png", AuditReport.FileName("/loans", "light", 390, "anonymous"));
        Assert.Equal("loans--light--390.png", AuditReport.FileName("/loans", "light", 390, null));
    }

    /// <summary>Cross-route archetype width drift flags routes whose rendered main width diverges from peers sharing the same archetype.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "archetype width drift detects divergent main widths across routes sharing an archetype")]
    public void DetectsArchetypeWidthDrift()
    {
        var measurements = new[]
        {
            new AuditMainWidth("/expenses", "ListPage", "light", 1440, null, 1280),
            new AuditMainWidth("/approvals", "ListPage", "light", 1440, null, 1280),
            new AuditMainWidth("/archive", "ListPage", "light", 1440, null, 960),
            new AuditMainWidth("/expenses/new", "FormPage", "light", 1440, null, 672),
        };

        var findings = AuditReport.DetectArchetypeWidthDrift(measurements);

        var finding = Assert.Single(findings);
        Assert.Equal("archetype-width-drift", finding.Code);
        Assert.Equal("/archive", finding.Route);
        Assert.Contains("960px", finding.Message, StringComparison.Ordinal);
        Assert.Contains("1280px", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Routes sharing an archetype within 2px tolerance do not trigger archetype-width-drift.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "matching main widths within tolerance produce no archetype width drift")]
    public void IgnoresConsistentArchetypeWidths()
    {
        var measurements = new[]
        {
            new AuditMainWidth("/expenses", "ListPage", "light", 1440, null, 1280),
            new AuditMainWidth("/approvals", "ListPage", "light", 1440, null, 1281),
        };

        Assert.Empty(AuditReport.DetectArchetypeWidthDrift(measurements));
    }

    /// <summary>ReadScriptResult parses both metrics-wrapped objects and legacy finding arrays.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "ReadScriptResult parses both wrapped metrics objects and plain arrays")]
    public void ParsesWrappedAndArrayScriptResults()
    {
        var wrapped = """{"findings":[{"code":"horizontal-overflow","selector":"html","message":"Overflow."}],"mainWidth":1280,"archetype":"ListPage"}""";
        var (wrappedFindings, mainWidth, archetype) = AuditBrowser.ReadScriptResult(wrapped, "/loans", "light", 1440, "anonymous");

        var item = Assert.Single(wrappedFindings);
        Assert.Equal("horizontal-overflow", item.Code);
        Assert.Equal("anonymous", item.State);
        Assert.Equal(1280, mainWidth);
        Assert.Equal("ListPage", archetype);

        var plain = """[{"code":"heading-missing","selector":"main","message":"No h1."}]""";
        var (plainFindings, plainWidth, plainArchetype) = AuditBrowser.ReadScriptResult(plain, "/loans", "dark", 390);

        Assert.Single(plainFindings);
        Assert.Null(plainWidth);
        Assert.Null(plainArchetype);
    }

    /// <summary>ConsoleErrorText extracts error messages only for console.error events.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "ConsoleErrorText captures error console calls and ignores warnings or logs")]
    public void ExtractsConsoleErrors()
    {
        var errorEvent = new JsonObject
        {
            ["type"] = "error",
            ["args"] = new JsonArray((JsonNode)new JsonObject { ["value"] = "Unhandled store state" }),
        };
        var logEvent = new JsonObject
        {
            ["type"] = "log",
            ["args"] = new JsonArray((JsonNode)new JsonObject { ["value"] = "Loaded" }),
        };

        Assert.Equal("Unhandled store state", AuditBrowser.ConsoleErrorText(errorEvent));
        Assert.Null(AuditBrowser.ConsoleErrorText(logEvent));
    }

    /// <summary>The embedded audit.js implements all 7 geometry sensors, viewport padding, default locale check, and interactive overlay escape checks.</summary>
    /// <proves>litespec/core/ui-verification#run-geometry-sensors-on-every-route</proves>
    [Fact(DisplayName = "embedded audit.js declares every required geometry sensor and overlay check code")]
    public void EmbeddedAuditScriptIncludesAllSensors()
    {
        using var stream = typeof(AuditCommand).Assembly.GetManifestResourceStream("LiteSpec.Audit.audit.js");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!, Encoding.UTF8);
        var script = reader.ReadToEnd();

        foreach (var expectedCode in new[]
        {
            "column-edge-misaligned",
            "control-uniformity-invalid",
            "action-group-invalid",
            "grid-symmetry-invalid",
            "form-width-exceeded",
            "vertical-bloat-exceeded",
            "surface-count-exceeded",
            "surface-nesting-invalid",
            "horizontal-overflow",
            "heading-missing",
            "heading-duplicate",
            "contrast-insufficient",
            "viewport-padding-missing",
            "default-locale-mismatch",
            "overlay-open-failed",
            "overlay-position-invalid",
            "overlay-escape-failed",
            "overlay-scroll-locked",
            "overlay-focus-lost",
        })
        {
            Assert.Contains(expectedCode, script, StringComparison.Ordinal);
        }

        Assert.Contains("[data-dialog-trigger]", script, StringComparison.Ordinal);
        Assert.Contains("document.body.style.overflow", script, StringComparison.Ordinal);
    }
}
