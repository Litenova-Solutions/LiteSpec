using System.Text.Json.Nodes;
using static LiteSpec.Cli.Tests.Consumer.ConsumerValidatorTests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Proves the heading, glossary, quality scenario and project file cases of the consumer pass inside <c>litespec model check</c> against the fixture consumer.</summary>
public sealed class ConsumerValidatorPageSecondTests
{
    /// <summary>Reference page with no reference section.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "reference page with no reference section")]
    public void ReferencePageWithNoReferenceSection()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, ReferencePage, raw => ReplaceFirst(raw, "## Reference", "## Procedure"));
        AssertReview(folder.Path, "requires an H2 'Reference'");
    }

    /// <summary>Module page keeps free body prose.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "module page keeps free body prose")]
    public void ModulePageKeepsFreeBodyProse()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, ModuleExplanation, raw => $"{raw}\nA note with no heading.\n");
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Tutorial section heading outside Title Case.</summary>
    /// <proves>litespec/core/authoring#use-controlled-capitalization</proves>
    [Fact(DisplayName = "tutorial section heading outside Title Case")]
    public void TutorialSectionHeadingOutsideTitleCase()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, TutorialPage, raw => $"{raw}\n## known limits\n\nThe shop sets no other limits.\n");
        AssertReview(folder.Path, "H2 'known limits' must use Title Case");
    }

    /// <summary>Document headings carry their line.</summary>
    /// <proves>litespec/core/authoring#use-controlled-capitalization</proves>
    [Fact(DisplayName = "document headings carry their line")]
    public void DocumentHeadingsCarryTheirLine()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, TutorialPage, raw => $"{raw}\n## known limits\n\nThe shop sets no other limits.\n");
        var problems = Problems(RunReview(folder.Path));
        Assert.Contains(problems, problem => problem.Contains(".litespec/implementation/first-run.md:", StringComparison.Ordinal)
            && problem.Contains("[page-heading-invalid]", StringComparison.Ordinal));
        Assert.All(Problems(RunConsumer(folder.Path)), problem => Assert.DoesNotContain("[page-heading-invalid]", problem));
    }

    /// <summary>Glossary without its version.</summary>
    /// <proves>litespec/core/language#record-the-project-vocabulary-as-data</proves>
    [Fact(DisplayName = "glossary without its version")]
    public void GlossaryFileWithoutItsVersion()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateYaml(folder.Path, GlossaryFile, record => record.Remove("schemaVersion"));
        AssertProblem(RunConsumer(folder.Path), "schemaVersion");
    }

    /// <summary>Glossary findings carry their code.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact(DisplayName = "glossary findings carry their code")]
    public void GlossaryFindingsCarryTheirCode()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateYaml(folder.Path, GlossaryFile, record => record.Remove("schemaVersion"));
        var problems = Problems(RunConsumer(folder.Path));
        Assert.NotEmpty(problems);
        Assert.Contains(problems, problem => problem.Contains("[glossary-invalid]", StringComparison.Ordinal));
    }

    /// <summary>Quality requirement carrying its scenario.</summary>
    /// <proves>litespec/core/intent#state-each-quality-requirement-as-a-scenario</proves>
    [Fact(DisplayName = "quality requirement carrying its scenario")]
    public void QualityRequirementCarryingItsScenario()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, ".litespec/intent/problems/slow-delivery/features/pricing/requirements/flat-fee/flat-fee.yaml", meta => QualityRecord(meta, []));
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Functional requirement without scenario fields.</summary>
    /// <proves>litespec/core/intent#state-each-quality-requirement-as-a-scenario</proves>
    [Fact(DisplayName = "functional requirement without scenario fields")]
    public void FunctionalRequirementWithoutScenarioFields()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, ".litespec/intent/problems/slow-delivery/features/pricing/requirements/flat-fee/flat-fee.yaml", meta =>
        {
            var record = meta;
            record["kind"] = "functional";
            record.Remove("values");
        });
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Controlled frontend without its shared package.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
    [Fact(DisplayName = "controlled frontend without its shared package")]
    public void ControlledFrontendWithoutItsSharedPackage()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["stacks"] = new JsonArray("dotnet", "svelte");
            project["frontends"] = new JsonArray(
                new JsonObject { ["name"] = "web", ["path"] = "apps/web", ["platform"] = "svelte" });
        });
        AssertProblem(RunConsumer(folder.Path), "missing required property 'ui'");
    }

    /// <summary>Malformed project file keeps the machine-readable contract.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "malformed project file keeps the machine-readable contract")]
    public void MalformedProjectFileKeepsTheMachineReadableContract()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.WriteFile(folder.Path, ".litespec/project.yaml", "{\n");
        var result = RunConsumer(folder.Path, "--format", "json");
        Assert.Equal(2, result.Status);
        Assert.Contains("not valid YAML or JSON", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Machine-readable review problems carry their code and level.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact(DisplayName = "machine-readable review problems carry their code and level")]
    public void MachineReadableReviewProblemsCarryTheirCodeAndLevel()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(
            folder.Path,
            TutorialPage,
            raw => ReplaceFirst(raw, "## What You Built", "## Notes"));
        var result = RunReview(folder.Path, "--format", "json");
        Assert.Equal(0, result.Status);
        var parsed = (JsonObject)JsonNode.Parse(result.Stdout)!;
        var findings = parsed["findings"]!.AsArray()
            .Select(finding => (JsonObject)finding!)
            .Where(finding => (string?)finding["code"] == "page-section-missing")
            .ToList();
        Assert.NotEmpty(findings);
        Assert.All(findings, finding =>
        {
            Assert.Equal("R", (string?)finding["level"]);
            Assert.Equal("page-section-missing", (string?)finding["code"]);
            Assert.Equal("reported", (string?)finding["outcome"]);
            Assert.Contains("requires an H2 'What You Built'", (string?)finding["message"] ?? string.Empty, StringComparison.Ordinal);
            Assert.Equal(".litespec/implementation/first-run.md", (string?)finding["path"]);
            Assert.Equal(1, (int?)finding["line"]);
            Assert.Equal("first-run", (string?)finding["subject"]);
        });
    }

    /// <summary>Project file with a leading byte-order mark.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "project file with a leading byte-order mark")]
    public void ProjectFileWithALeadingByteOrderMark()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.WriteFile(
            folder.Path,
            ".litespec/project.yaml",
            char.ConvertFromUtf32(0xFEFF) + ConsumerFixture.ReadFile(folder.Path, ".litespec/project.yaml"));
        AssertClean(RunConsumer(folder.Path));
    }
}
