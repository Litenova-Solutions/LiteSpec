using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for the UI settings the browser audit passes to the audit script.</summary>
public sealed class AuditPolicyTests
{
    /// <summary>A sensor the project sets off reads off in the policy levels and never blocks.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "sensor set off reads off in levels and never blocks")]
    public void SensorSetOffReadsOffInLevels()
    {
        var probe = Load(string.Empty).UiVerification.Checks.Keys.First();
        var tail = $"ui:\n  verification:\n    checks:\n      {probe}: off\n";
        using var temp = TestCli.Temp("audit-policy-off");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\n" + tail);
        var config = ConsumerConfig.Load(temp.Path);
        var policy = AuditPolicy.Build(config);

        Assert.Equal("off", policy["levels"]![probe]!.GetValue<string>());
        Assert.False(AuditCheckResult.IsBlocking(config, probe));
        Assert.True(AuditCheckResult.IsBlocking(config, null));
    }

    /// <summary>The policy carries the sensor levels: no drawing, copy, or page vocabulary reaches the script.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "policy carries the sensor levels and no drawing vocabulary")]
    public void PolicyCarriesSensorLevelsAndNoDrawingVocabulary()
    {
        var policy = Build(string.Empty);

        Assert.True(policy.ContainsKey("levels"), "levels");

        foreach (var drawing in new[] { "actions", "copy", "breadcrumbs", "preset", "motion", "surfaces", "header", "overlays", "selectors" })
        {
            Assert.False(policy.ContainsKey(drawing), drawing);
        }
    }

    /// <summary>A drawing setting the package fixes never reaches the policy, even when the project file states one.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "drawing settings never reach the policy")]
    public void DrawingSettingsNeverReachPolicy()
    {
        var policy = Build("ui:\n  actions:\n    destructiveVerbs: [purge]\n    destructiveSelector: '[data-tone]'\n");

        Assert.False(policy.ContainsKey("actions"), "actions");
    }

    /// <summary>The policy levels mirror the resolved configuration checks for every sensor.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "policy levels mirror the resolved configuration checks")]
    public void PolicyLevelsMirrorConfigurationChecks()
    {
        var config = Load(string.Empty);
        var policy = AuditPolicy.Build(config);

        Assert.Equal(config.UiVerification.Checks.Count, policy["levels"]!.AsObject().Count);

        foreach (var pair in config.UiVerification.Checks)
        {
            Assert.Equal(pair.Value, policy["levels"]![pair.Key]!.GetValue<string>());
        }
    }

    /// <summary>Each route-health code reads the level the 8.2 table states: the enforced codes block and the warn codes warn.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "route-health codes read the level the table states")]
    public void RouteHealthCodesReadTheStatedLevel()
    {
        var config = Load(string.Empty);

        foreach (var code in new[] { "frame-left-edge-drift", "text-too-small", "target-too-small", "command-missing", "inner-vertical-scrollbar" })
        {
            Assert.Equal("block", AuditPolicy.LevelOf(config, code));
        }

        foreach (var code in new[] { "spacing-off-scale", "chrome-doubled", "fact-repeated", "primary-action-count", "command-zone", "card-row-height" })
        {
            Assert.Equal("warn", AuditPolicy.LevelOf(config, code));
        }
    }

    /// <summary>A code the table does not name reads block, so a finding with no stated level never passes silently.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a code the table does not name reads block")]
    public void UnnamedCodeReadsBlock()
    {
        var config = Load(string.Empty);

        Assert.Equal("block", AuditPolicy.LevelOf(config, "not-a-route-health-code"));
        Assert.Equal("block", AuditPolicy.LevelOf(config, null));
    }

    /// <summary>A project cannot lower a route-health code below its floor, in the policy levels or in blocking.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a project cannot lower a route-health code below its floor")]
    public void ProjectCannotLowerRouteHealthCodeBelowItsFloor()
    {
        var config = Load("ui:\n  verification:\n    checks:\n      text-too-small: off\n      inner-vertical-scrollbar: warn\n      spacing-off-scale: off\n");
        var policy = AuditPolicy.Build(config);

        Assert.Equal("block", AuditPolicy.LevelOf(config, "text-too-small"));
        Assert.Equal("block", AuditPolicy.LevelOf(config, "inner-vertical-scrollbar"));
        Assert.Equal("warn", AuditPolicy.LevelOf(config, "spacing-off-scale"));
        Assert.True(AuditCheckResult.IsBlocking(config, "text-too-small"));
        Assert.True(AuditCheckResult.IsBlocking(config, "inner-vertical-scrollbar"));
        Assert.False(AuditCheckResult.IsBlocking(config, "spacing-off-scale"));
        Assert.Equal("block", policy["levels"]!["text-too-small"]!.GetValue<string>());
        Assert.Equal("block", policy["levels"]!["inner-vertical-scrollbar"]!.GetValue<string>());
        Assert.Equal("warn", policy["levels"]!["spacing-off-scale"]!.GetValue<string>());
    }

    /// <summary>A warn route-health code the project raises to block passes through to the policy.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a warn route-health code raised to block passes through")]
    public void ProjectCanRaiseWarnRouteHealthCodeToBlock()
    {
        var config = Load("ui:\n  verification:\n    checks:\n      spacing-off-scale: block\n");

        Assert.Equal("block", AuditPolicy.LevelOf(config, "spacing-off-scale"));
        Assert.Equal("block", AuditPolicy.Build(config)["levels"]!["spacing-off-scale"]!.GetValue<string>());
    }

    /// <summary>Stated visible-focus and axe-core levels pass through to the policy instead of being dropped.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "visible-focus and axe-core levels pass through to the policy")]
    public void VisibleFocusAndAxeCoreLevelsPassThrough()
    {
        var config = Load("ui:\n  verification:\n    checks:\n      visibleFocus: off\n      axeCore: warn\n");
        var policy = AuditPolicy.Build(config);

        Assert.Equal("off", policy["levels"]!["visibleFocus"]!.GetValue<string>());
        Assert.Equal("warn", policy["levels"]!["axeCore"]!.GetValue<string>());
        Assert.Equal("off", AuditPolicy.LevelOf(config, "visibleFocus"));
        Assert.Equal("warn", AuditPolicy.LevelOf(config, "axeCore"));
        Assert.False(AuditCheckResult.IsBlocking(config, "visibleFocus"));
        Assert.False(AuditCheckResult.IsBlocking(config, "axeCore"));

        var defaults = Load(string.Empty);

        Assert.Equal("block", AuditPolicy.LevelOf(defaults, "visibleFocus"));
        Assert.Equal("block", AuditPolicy.LevelOf(defaults, "axeCore"));
    }

    /// <summary>Builds the policy for a consumer declaration holding the given top-level YAML.</summary>
    /// <param name="tail">The YAML appended after a minimal project head.</param>
    /// <returns>The built policy object.</returns>
    static JsonObject Build(string tail) => AuditPolicy.Build(Load(tail));

    /// <summary>Loads the consumer configuration for a consumer declaration holding the given top-level YAML.</summary>
    /// <param name="tail">The YAML appended after a minimal project head.</param>
    /// <returns>The loaded configuration.</returns>
    static ConsumerConfig Load(string tail)
    {
        using var temp = TestCli.Temp("audit-policy");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\n" + tail);

        return ConsumerConfig.Load(temp.Path);
    }
}
