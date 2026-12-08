using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for the audit session states, the sensor gate, the axe-core sensor, and console error mapping.</summary>
public sealed class AuditSensorsAndStatesTests
{
    /// <summary>The --states option accepts valid state names and preserves order without duplicates.</summary>
    /// <proves>litespec/core/ui-verification#audit-each-route-in-its-application-states</proves>
    [Fact(DisplayName = "states option parses anonymous, authenticated, and no-workspace cleanly")]
    public void ParsesValidStates()
    {
        var (states, error) = AuditOptions.ParseStates("anonymous,authenticated,no-workspace,anonymous");

        Assert.Null(error);
        Assert.Equal(["anonymous", "authenticated", "no-workspace"], states);
    }

    /// <summary>Omitting --states keeps States null for single-pass runs.</summary>
    /// <proves>litespec/core/ui-verification#audit-each-route-in-its-application-states</proves>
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

    /// <summary>A sensor runs unless the resolved policy states it off; an absent policy runs everything.</summary>
    /// <param name="level">The stated policy level, or null for an absent policy.</param>
    /// <param name="expected">Whether the sensor runs.</param>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Theory(DisplayName = "a sensor runs unless the policy states it off")]
    [InlineData(null, true)]
    [InlineData("block", true)]
    [InlineData("warn", true)]
    [InlineData("off", false)]
    public void SensorGateHonorsPolicyOff(string? level, bool expected)
    {
        JsonObject? policy = level is null
            ? null
            : new JsonObject { ["levels"] = new JsonObject { ["visibleFocus"] = level } };

        Assert.Equal(expected, AuditBrowser.SensorEnabled(policy, "visibleFocus"));
    }

    /// <summary>The axe-core sensor runs unless the resolved policy states it off.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "axe-core sensor runs unless the policy states it off")]
    public void AxeCoreSensorRunsUnlessPolicyStatesItOff()
    {
        Assert.True(AuditBrowser.SensorEnabled(null, AuditBrowser.AxeSensor));

        var off = new JsonObject { ["levels"] = new JsonObject { [AuditBrowser.AxeSensor] = "off" } };

        Assert.False(AuditBrowser.SensorEnabled(off, AuditBrowser.AxeSensor));
        Assert.Equal("@axe-core/playwright", AuditBrowser.AxePackageId);
    }

    /// <summary>Axe-core violations map to findings for critical and serious impacts, dropping lower impacts.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "axe violations map to findings for critical and serious impacts only")]
    public void AxeViolationsMapToFindingsForCriticalAndSeriousImpactsOnly()
    {
        const string json = """[{"id":"color-contrast","impact":"serious","help":"Elements must meet contrast minimums","nodes":[{"target":["main","button"]}]},{"id":"image-alt","impact":"critical","help":"Images must have alternate text","nodes":[]},{"id":"landmark-one-main","impact":"moderate","help":"Page should contain a main landmark","nodes":[{"target":["main"]}]},{"id":"region","impact":"minor","help":"Page content should sit in landmarks","nodes":[{"target":["div"]}]}]""";

        var findings = AuditBrowser.AxeFindingsFromJson(json, "/expenses", "light", 1440, "authenticated");

        Assert.Equal(2, findings.Count);

        var serious = findings[0];
        Assert.Equal("page-accessibility-failed", serious.Code);
        Assert.Equal("main button", serious.Selector);
        Assert.Equal("axeCore", serious.Sensor);
        Assert.Equal("authenticated", serious.State);
        Assert.Contains("color-contrast", serious.Message, StringComparison.Ordinal);
        Assert.Contains("serious", serious.Message, StringComparison.Ordinal);

        var critical = findings[1];
        Assert.Equal("page-accessibility-failed", critical.Code);
        Assert.Equal("page", critical.Selector);
        Assert.Contains("image-alt", critical.Message, StringComparison.Ordinal);
    }

    /// <summary>Axe-core mapping ignores malformed payloads and reports a violation with no nodes against the page.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "axe mapping ignores malformed payloads and node-free violations")]
    public void AxeMappingIgnoresMalformedPayloads()
    {
        Assert.Empty(AuditBrowser.AxeFindingsFromJson("oops", "/expenses", "light", 1440, null));
        Assert.Empty(AuditBrowser.AxeFindingsFromJson("[]", "/expenses", "light", 1440, null));
        Assert.Empty(AuditBrowser.AxeFindingsFromJson("""[{"id":"color-contrast"}]""", "/expenses", "light", 1440, null));
    }

    /// <summary>Axe-core resolves from the consumer's own node modules, preferring the minified script.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "axe-core resolves from the consumer node modules")]
    public void AxeCoreResolvesFromConsumerNodeModules()
    {
        using var consumer = TestCli.Temp("audit-axe");
        var dir = Path.Combine(consumer.Path, "node_modules", "axe-core");
        Directory.CreateDirectory(dir);
        var minified = Path.Combine(dir, "axe.min.js");
        File.WriteAllText(minified, "/* axe */");

        Assert.Equal(minified, AuditBrowser.FindAxeSource(consumer.Path));
        Assert.Equal("/* axe */", AuditBrowser.RequireAxeSource(minified));
    }

    /// <summary>A consumer without axe-core fails the audit naming the package to install instead of skipping.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "missing axe-core fails naming the package to install")]
    public void MissingAxeCoreFailsNamingThePackageToInstall()
    {
        using var bare = TestCli.Temp("audit-no-axe");
        Assert.Null(AuditBrowser.FindAxeSource(bare.Path));

        Exception? error = null;

        try
        {
            AuditBrowser.RequireAxeSource(null);
        }
        catch (InvalidOperationException exception)
        {
            error = exception;
        }

        Assert.NotNull(error);
        Assert.Contains("@axe-core/playwright", error!.Message, StringComparison.Ordinal);
        Assert.Contains("axe-core", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Storage state filtering clears state for anonymous and strips workspace keys for no-workspace.</summary>
    /// <proves>litespec/core/ui-verification#audit-each-route-in-its-application-states</proves>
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

    /// <summary>ConsoleErrorText extracts error messages only for console.error events.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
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

}
