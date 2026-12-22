using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> lists the writing provisions for explanation files.</summary>
public sealed class RulesExplanationTests
{
    /// <summary>An explanation file lists the writing provisions with its record type as artifact.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesExplanationListsWritingProvisions()
    {
        using var fixture = ModelFixture.Prepare("small");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            ".litespec/intent/problems/slow-desk-loans/slow-desk-loans.md",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains(
            "Rules for .litespec/intent/problems/slow-desk-loans/slow-desk-loans.md (concern: records, artifact: problem)",
            result.Output);
        Assert.Contains("litespec/core/writing#write-human-docs-for-the-cold-reader", result.Output);
        Assert.Contains("litespec/core/writing#write-machine-read-fields-in-present-tense", result.Output);
    }

    /// <summary>A decision explanation lists the decision writing provision through its sibling record type.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesDecisionExplanationListsDecisionWritingProvision()
    {
        using var fixture = ModelFixture.Prepare("small");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            ".litespec/intent/decisions/0001-loan-period/0001-loan-period.md",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains(
            "Rules for .litespec/intent/decisions/0001-loan-period/0001-loan-period.md (concern: records, artifact: decision)",
            result.Output);
        Assert.Contains("litespec/core/intent#record-each-decision-option-with-pros-and-cons", result.Output);
    }
}
