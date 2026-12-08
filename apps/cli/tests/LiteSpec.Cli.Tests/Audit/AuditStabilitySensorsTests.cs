using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for the audit finding levels: the policy sensor levels decide blocking, and the merge keeps them.</summary>
public sealed class AuditStabilitySensorsTests
{
    /// <summary>A finding the policy does not name blocks the audit.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an unnamed finding blocks the audit")]
    public void UnnamedFindingBlocks()
    {
        var (config, _) = Load(string.Empty);

        Assert.Equal("block", AuditCheckResult.LevelOf(config, null));
        Assert.True(AuditCheckResult.IsBlocking(config, null));
    }

    /// <summary>A sensor the project sets off reads off in the policy levels and never blocks.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "a sensor set off reads off in levels and never blocks")]
    public void SensorSetOffReadsOffAndNeverBlocks()
    {
        var probe = Load(string.Empty).Config.UiVerification.Checks.Keys.First();
        var (config, policy) = Load($"ui:\n  verification:\n    checks:\n      {probe}: off\n");

        Assert.Equal("off", policy["levels"]![probe]!.GetValue<string>());
        Assert.Equal("off", AuditCheckResult.LevelOf(config, probe));
        Assert.False(AuditCheckResult.IsBlocking(config, probe));

        var merged = AuditReport.Merge(
            [new AuditRawFinding("card-nesting-invalid", "section", "A card is nested inside another card.", "/expenses", "light", 1440, null, probe)],
            [new AuditRoute("/expenses", "screen/claimwick-app.expense-list")]);

        var finding = Assert.Single(merged);
        Assert.Equal(probe, finding.Sensor);
        Assert.False(AuditCheckResult.IsBlocking(config, finding.Sensor));
    }

    /// <summary>A sensor the project sets to warn reports without blocking; stated block blocks.</summary>
    /// <param name="level">The stated level.</param>
    /// <param name="blocks">Whether the level blocks the audit.</param>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Theory(DisplayName = "a stated warn reports without blocking and a stated block blocks")]
    [InlineData("warn", false)]
    [InlineData("block", true)]
    public void StatedLevelDecidesBlocking(string level, bool blocks)
    {
        var probe = Load(string.Empty).Config.UiVerification.Checks.Keys.First();
        var (config, policy) = Load($"ui:\n  verification:\n    checks:\n      {probe}: {level}\n");

        Assert.Equal(level, policy["levels"]![probe]!.GetValue<string>());
        Assert.Equal(blocks, AuditCheckResult.IsBlocking(config, probe));
    }

    /// <summary>An override changes only its own sensor: every other sensor keeps the profile default.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "an override changes only its own sensor")]
    public void OverrideChangesOnlyItsOwnSensor()
    {
        var names = Load(string.Empty).Config.UiVerification.Checks.Keys.ToList();
        var probe = names[0];
        var (config, policy) = Load($"ui:\n  verification:\n    checks:\n      {probe}: off\n");

        foreach (var name in names.Skip(1))
        {
            Assert.Equal(config.UiVerification.DefaultLevel, policy["levels"]![name]!.GetValue<string>());
            Assert.Equal(config.UiVerification.DefaultLevel, AuditCheckResult.LevelOf(config, name));
        }
    }

    /// <summary>The policy levels mirror the resolved configuration checks for every sensor.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "the policy levels mirror the resolved configuration checks")]
    public void PolicyLevelsMirrorConfigurationChecks()
    {
        var (config, policy) = Load(string.Empty);

        Assert.Equal(config.UiVerification.Checks.Count, policy["levels"]!.AsObject().Count);

        foreach (var pair in config.UiVerification.Checks)
        {
            Assert.Equal(pair.Value, policy["levels"]![pair.Key]!.GetValue<string>());
        }
    }

    /// <summary>Every Tier 2 finding code merges with its sensor and blocks unless the policy states otherwise.</summary>
    /// <param name="code">The finding code.</param>
    /// <param name="sensor">The policy sensor id, or null when the finding names none.</param>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Theory(DisplayName = "every Tier 2 finding code merges with its sensor and blocks by default")]
    [InlineData("page-exception-unhandled", null)]
    [InlineData("page-console-error", null)]
    [InlineData("page-request-failed", null)]
    [InlineData("page-accessibility-failed", "axeCore")]
    [InlineData("horizontal-overflow", null)]
    [InlineData("heading-missing", null)]
    [InlineData("heading-duplicate", null)]
    [InlineData("card-nesting-invalid", null)]
    [InlineData("raw-text-leak", null)]
    [InlineData("default-locale-mismatch", null)]
    [InlineData("focus-visible-missing", "visibleFocus")]
    [InlineData("overlay-open-failed", null)]
    [InlineData("overlay-escape-failed", null)]
    [InlineData("overlay-scroll-locked", null)]
    [InlineData("overlay-focus-lost", null)]
    public void Tier2FindingCodesMergeWithTheirSensors(string code, string? sensor)
    {
        var (config, _) = Load(string.Empty);
        var raw = new AuditRawFinding(code, "main", "The page fails its check.", "/expenses", "light", 1440, null, sensor);

        var merged = AuditReport.Merge([raw], [new AuditRoute("/expenses", "screen/claimwick-app.expense-list")]);

        var finding = Assert.Single(merged);
        Assert.Equal(code, finding.Code);
        Assert.Equal(sensor, finding.Sensor);
        Assert.True(AuditCheckResult.IsBlocking(config, finding.Sensor));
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
}
