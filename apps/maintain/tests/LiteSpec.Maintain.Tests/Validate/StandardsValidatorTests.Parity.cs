using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Parity cases: analyzer rule pages, checked-share completeness, product examples, and decision links.</summary>
public sealed partial class StandardsValidatorTests
{
    /// <summary>A declared diagnostic with no rule page drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer rule page missing")]
    public void AnalyzerRulePageMissing()
    {
        var codes = LayerCodes(root =>
        {
            WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme);
            StandardsFixture.Write(root, "docs/analyzers/rules/README.md", "# Rules\n\nNo rule pages yet.\n");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>A declared diagnostic whose rule page states its category and severity agrees.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer rule page in agreement")]
    public void AnalyzerRulePageInAgreement()
    {
        var codes = LayerCodes(root =>
        {
            WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme);
            StandardsFixture.Write(root, "docs/analyzers/rules/ls1011.md",
                "# LS1011: Public Domain Contract Is Undocumented\n\nLS1011 enforces one provision. Its category is `LiteSpec.Domain`. The rule reports at warning severity.\n");
            StandardsFixture.Write(root, "docs/analyzers/rules/README.md", "# Rules\n\n- [LS1011: Public Domain Contract Is Undocumented](ls1011.md): reports an undocumented contract.\n");
        });
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>A rule page for an undeclared diagnostic drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer rule page orphan")]
    public void AnalyzerRulePageOrphan()
    {
        var codes = LayerCodes(root =>
        {
            WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme);
            StandardsFixture.Write(root, "docs/analyzers/rules/ls1011.md",
                "# LS1011: Public Domain Contract Is Undocumented\n\nLS1011 enforces one provision. Its category is `LiteSpec.Domain`. The rule reports at warning severity.\n");
            StandardsFixture.Write(root, "docs/analyzers/rules/ls9999.md", "# LS9999: Unknown Rule\n");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>A standards page with Standards sections and no provision holds no checked-share row and is flagged.</summary>
    /// <proves>litespec/core/authoring#regenerate-the-provision-index</proves>
    [Fact(DisplayName = "zero-provision standards page unlisted")]
    public void ZeroProvisionPageUnlisted()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/quiet.md",
            "# Quiet Topic\n\n**Stack:** any\n**Concern:** records\n\nThis page declares standards and holds none.\n\n## Standards\n\nNone.\n\n## Conventions\n\nNone.\n");
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.Contains(MaintainerDiagnostics.Codes.ProvisionPageUnlisted, codes);
    }

    /// <summary>A zero-provision standards page holds a checked-share row once the index is rebuilt.</summary>
    /// <proves>litespec/core/authoring#regenerate-the-provision-index</proves>
    [Fact(DisplayName = "zero-provision standards page listed after rebuild")]
    public void ZeroProvisionPageListedAfterRebuild()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/quiet.md",
            "# Quiet Topic\n\n**Stack:** any\n**Concern:** records\n\nThis page declares standards and holds none.\n\n## Standards\n\nNone.\n\n## Conventions\n\nNone.\n");
        StandardsFixture.Write(temp.Path, "docs/README.md", StandardsFixture.Readme(extra: "- [Quiet Topic](core/quiet.md)\n"));
        StandardsFixture.RebuildIndex(root: temp.Path);
        var index = File.ReadAllText(Path.Combine(temp.Path, "docs/reference/provisions.md"));
        Assert.Contains("| [core/quiet](../core/quiet.md) | 0 | 0 | - |", index);
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ProvisionPageUnlisted, codes);
    }

    /// <summary>The base tree lists every standards page and flags none.</summary>
    /// <proves>litespec/core/authoring#regenerate-the-provision-index</proves>
    [Fact(DisplayName = "base tree checked share complete")]
    public void BaseTreeCheckedShareComplete()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ProvisionPageUnlisted, codes);
    }

    /// <summary>A named product example outside Claimwick and the library product is flagged.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "unknown product example")]
    public void UnknownProductExample()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/topic.md",
            StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "This page defines one repository topic.", "This page defines one repository topic. In the Acme product, the topic stays bounded."));
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.Contains(MaintainerDiagnostics.Codes.ExampleProductUnknown, codes);
    }

    /// <summary>The Claimwick product example is allowed.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "claimwick product example allowed")]
    public void ClaimwickProductExampleAllowed()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/topic.md",
            StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "This page defines one repository topic.", "This page defines one repository topic. In the Claimwick product, the topic stays bounded."));
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ExampleProductUnknown, codes);
    }

    /// <summary>A named console example outside Claimwick and the library product is flagged.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "unknown console example")]
    public void UnknownConsoleExample()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/topic.md",
            StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "This page defines one repository topic.", "This page defines one repository topic. The topic stays bounded in the Acme console."));
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.Contains(MaintainerDiagnostics.Codes.ExampleProductUnknown, codes);
    }

    /// <summary>A sentence-initial named product example outside Claimwick and the library product is flagged.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "sentence-initial unknown product example")]
    public void SentenceInitialProductExample()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/topic.md",
            StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "This page defines one repository topic.", "This page defines one repository topic. The Acme product keeps the topic bounded."));
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.Contains(MaintainerDiagnostics.Codes.ExampleProductUnknown, codes);
    }

    /// <summary>A multi-word named product example outside Claimwick and the library product is flagged.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "multi-word unknown product example")]
    public void MultiWordProductExample()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/topic.md",
            StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "This page defines one repository topic.", "This page defines one repository topic. In the Acme Corp product, the topic stays bounded."));
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.Contains(MaintainerDiagnostics.Codes.ExampleProductUnknown, codes);
    }

    /// <summary>The Claimwick console example is allowed.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "claimwick console example allowed")]
    public void ClaimwickConsoleExampleAllowed()
    {
        using var temp = Cli.Temp("parity");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "docs/core/topic.md",
            StandardsFixture.ReplaceFirst(StandardsFixture.TopicPage, "This page defines one repository topic.", "This page defines one repository topic. The Claimwick console shows the topic."));
        var codes = StandardsValidator.Validate(temp.Path).Diagnostics.Select(diagnostic => diagnostic.Code).ToList();
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.ExampleProductUnknown, codes);
    }

    /// <summary>A decision superseding an unknown decision carries a broken decision link.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "decision supersedes unknown decision")]
    public void DecisionSupersedesUnknown()
    {
        var codes = LayerCodes(root =>
        {
            StandardsFixture.Base(root);
            var later = StandardsFixture.DecisionJson
                .Replace("decision/0001-sample-choice", "decision/0002-later-choice", StringComparison.Ordinal)
                .Replace("\"title\": \"Sample Choice\",", "\"title\": \"Later Choice\",\n  \"supersedes\": [\"decision/0009-missing-choice\"],", StringComparison.Ordinal);
            StandardsFixture.WriteDecision(root, "docs/intent/decisions/0002-later-choice", later);
        });
        Assert.Contains(MaintainerDiagnostics.Codes.RecordUnknownReference, codes);
    }
}
