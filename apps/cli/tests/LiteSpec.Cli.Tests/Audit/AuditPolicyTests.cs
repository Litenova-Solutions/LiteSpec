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
        using var temp = TestCli.Temp("audit-policy-off");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\nui:\n  verification:\n    checks:\n      casingConsistency: off\n");
        var config = ConsumerConfig.Load(temp.Path);
        var policy = AuditPolicy.Build(config);

        Assert.Equal("off", policy["levels"]!["casingConsistency"]!.GetValue<string>());
        Assert.False(AuditCheckResult.IsBlocking(config, "casingConsistency"));
        Assert.True(AuditCheckResult.IsBlocking(config, "headerAnatomy"));
        Assert.True(AuditCheckResult.IsBlocking(config, null));
    }

    /// <summary>Stated destructive verbs merge with the built-in base verbs in the policy.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "stated destructive verbs merge with the base verbs")]
    public void StatedVerbsMergeWithBaseVerbs()
    {
        var policy = Build("ui:\n  actions:\n    destructiveVerbs: [purge]\n");
        var verbs = policy["actions"]!["destructiveVerbs"]!.AsArray().Select(node => node!.GetValue<string>()).ToList();

        Assert.Contains("purge", verbs, StringComparer.Ordinal);
        Assert.Contains("delete", verbs, StringComparer.Ordinal);
        Assert.Contains("cancel", verbs, StringComparer.Ordinal);
        Assert.True(policy["actions"]!.AsObject().ContainsKey("destructiveSelector"));
        Assert.Null(policy["actions"]!["destructiveSelector"]);
    }

    /// <summary>Stated copy casing and acronyms reach the policy with null role overrides.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "stated copy casing and acronyms reach the policy")]
    public void StatedCopyReachesPolicy()
    {
        var policy = Build("ui:\n  copy:\n    casing: sentence-case\n    buttons: title-case\n    acronyms: [PDF]\n");

        Assert.Equal("sentence-case", policy["copy"]!["casing"]!.GetValue<string>());
        Assert.Equal("title-case", policy["copy"]!["buttons"]!.GetValue<string>());
        Assert.True(policy["copy"]!.AsObject().ContainsKey("headings"));
        Assert.Null(policy["copy"]!["headings"]);
        Assert.Equal(["PDF"], policy["copy"]!["acronyms"]!.AsArray().Select(node => node!.GetValue<string>()));
    }

    /// <summary>Breadcrumb settings reach the policy, and a drawing setting the package fixes never does, even when the project file states one.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "breadcrumb settings reach the policy and drawing settings never do")]
    public void BreadcrumbSettingsReachPolicyAndDrawingSettingsNeverDo()
    {
        var policy = Build("ui:\n  breadcrumbs:\n    mode: section-only\n    includeActiveTab: false\n");

        Assert.Equal("section-only", policy["breadcrumbs"]!["mode"]!.GetValue<string>());
        Assert.False(policy["breadcrumbs"]!["includeActiveTab"]!.GetValue<bool>());

        foreach (var drawing in new[] { "preset", "motion", "surfaces", "header", "overlays", "selectors" })
        {
            Assert.False(policy.ContainsKey(drawing), drawing);
        }
    }

    /// <summary>Builds the policy for a consumer declaration holding the given top-level YAML.</summary>
    /// <param name="tail">The YAML appended after a minimal project head.</param>
    /// <returns>The built policy object.</returns>
    static JsonObject Build(string tail)
    {
        using var temp = TestCli.Temp("audit-policy");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\n" + tail);

        return AuditPolicy.Build(ConsumerConfig.Load(temp.Path));
    }
}
