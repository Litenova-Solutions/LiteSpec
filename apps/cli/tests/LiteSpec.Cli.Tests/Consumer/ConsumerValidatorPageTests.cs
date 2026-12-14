using System.Text.Json.Nodes;
using static LiteSpec.Cli.Tests.Consumer.ConsumerValidatorTests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Proves the page, glossary and prose cases of the consumer pass inside <c>litespec model check</c> against the fixture consumer.</summary>
public sealed class ConsumerValidatorPageTests
{
    /// <summary>Product brief that omits its summary.</summary>
    /// <proves>litespec/core/intent#state-one-product</proves>
    [Fact(DisplayName = "product brief that omits its summary")]
    public void ProductBriefThatOmitsItsSummary()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, BriefPage, meta => meta.Remove("summary"));
        AssertProblem(RunConsumer(folder.Path), "missing required property 'summary'");
    }

    /// <summary>Feature explanation without an example stays clean.</summary>
    /// <proves>litespec/core/intent#state-each-feature-with-its-offering</proves>
    [Fact(DisplayName = "feature explanation without an example stays clean")]
    public void FeatureExplanationWithoutAnExampleStaysClean()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, RequirementExplanation, raw => WithoutSection(raw, "Example"));
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Decision explanation that omits its context stays clean: no check reads the explanation.</summary>
    /// <proves>litespec/core/intent#state-each-decision-with-context-and-choice</proves>
    [Fact(DisplayName = "decision explanation without a context section stays clean")]
    public void DecisionExplanationWithoutAContextSectionStaysClean()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, DecisionExplanation, raw => WithoutSection(raw, "Context"));
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Decision without an options section.</summary>
    /// <proves>litespec/core/intent#state-each-decision-with-context-and-choice</proves>
    [Fact(DisplayName = "decision without an options section")]
    public void DecisionWithoutAnOptionsSection()
    {
        using var folder = ConsumerFixture.Create();
        AssertAbsent(RunReview(folder.Path), "requires an H2 'Options'");
    }

    /// <summary>Aggregate without transitions and data sections.</summary>
    /// <proves>litespec/core/domain-model#connect-every-state-through-transitions</proves>
    [Fact(DisplayName = "aggregate without transitions and data sections")]
    public void AggregateWithoutTransitionsAndDataSections()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(
            folder.Path,
            AggregateExplanation,
            raw => WithoutSection(WithoutSection(raw, "Transitions"), "Data"));
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Feature that omits its offering.</summary>
    /// <proves>litespec/core/intent#state-each-feature-with-its-offering</proves>
    [Fact(DisplayName = "feature that omits its offering")]
    public void FeatureThatOmitsItsOffering()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/problems/slow-delivery/features/approval-reminders/approval-reminders.yaml",
            """{"type":"feature","id":"feature/approval-reminders","title":"Approval Reminders","advances":["goal/faster-delivery"],"successCriteria":["The product sends one reminder for each claim that waits past three days."],"excludes":["Claims decided in time never trigger a reminder."]}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'offering'");
    }

    /// <summary>Constraint that names no source.</summary>
    /// <proves>litespec/core/intent#cite-a-source-for-each-constraint-rule</proves>
    [Fact(DisplayName = "constraint that names no source")]
    public void ConstraintThatNamesNoSource()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/constraints/tax-retention/tax-retention.yaml",
            """{"type":"constraint","id":"constraint/tax-retention","title":"Tax Retention","summary":"The tax office requires receipts for seven years.","authority":"Tax office guidance.","kind":"technical","applies":true,"appliesBecause":"The shop keeps receipts.","scope":"The rule covers receipts. The shop holds only the receipts of orders it sells.","obligations":[{"statement":"The shop keeps its receipts for seven years.","sources":["tax-guidance"]}],"productEffect":"The shop keeps each receipt for seven years."}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'sources'");
    }

    /// <summary>Research explanation without a findings section stays clean: no check reads the explanation.</summary>
    /// <proves>litespec/core/intent#record-research-with-its-question-conclusion-and-sources</proves>
    [Fact(DisplayName = "research explanation without a findings section stays clean")]
    public void ResearchExplanationWithoutAFindingsSectionStaysClean()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/research/delivery-benchmarks/delivery-benchmarks.yaml",
            """{"type":"research","id":"research/delivery-benchmarks","title":"Delivery Benchmarks","question":"How fast do rivals deliver?","conclusion":"Rivals deliver in two days.","sources":[{"name":"delivery-benchmarks","url":"https://example.com/benchmarks","readOn":"2026-01-01"}],"findings":[{"statement":"Rivals deliver in two days.","sources":["delivery-benchmarks"]}]}""");
        TestRecords.Explain(folder.Path, ".litespec/intent/research/delivery-benchmarks/delivery-benchmarks.md", "# Delivery Benchmarks\n");
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Rule explanation without a rationale section stays clean: no check reads the explanation.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "rule explanation without a rationale section stays clean")]
    public void RuleExplanationWithoutARationaleSectionStaysClean()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, RulePage, meta => meta["rationale"] = "The rule keeps every cancel inside the shipment window.");
        TestRecords.Explain(
            folder.Path,
            RuleExplanation,
            "# Cancel Before Shipment Only\n\nA customer cancels an order claim only before its shipment leaves.\n\n## Example\n\nAlex cancels an order while the shipment still waits at the shop.\n");
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Runbook that omits its escalation.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "runbook that omits its escalation")]
    public void RunbookThatOmitsItsEscalation()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/runbooks/clear-stuck-reimbursements.yaml",
            """{"type":"runbook","id":"runbook/clear-stuck-reimbursements","title":"Clear Stuck Reimbursements","trigger":"A reimbursement sits past its date.","impact":"Stuck claims block payment.","prerequisites":"The reader holds the payments role.","procedure":"Clear the stuck claim and rerun payment.","verification":"The claim leaves the stuck list.","recovery":"Restore the claim from its snapshot."}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'escalation'");
    }

    /// <summary>Gap waiver that omits its exit.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "gap waiver that omits its exit")]
    public void GapWaiverThatOmitsItsExit()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/governance/waivers/export-unimplemented.yaml",
            """{"type":"waiver","id":"waiver/export-unimplemented","title":"Export Unimplemented","kind":"gap","waives":["behavior-unrecorded"],"appliesTo":["use-case/orders.cancel-order"],"reason":"The export ships later.","closedBy":["use-case/orders.cancel-order"],"expiresOn":"2027-01-01"}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'exitWhen'");
    }

    /// <summary>A cast person that names no actor fails the record schema.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "cast person without an actor fails the record schema")]
    public void CastPersonWithoutAnActorFailsTheSchema()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.WriteFile(
            folder.Path,
            ".litespec/cast.yaml",
            """
            type: cast
            id: cast/shop
            title: Shop Cast
            people:
            - type: person
              id: person/alex
              name: Alex
              does: Orders printed books.
            """);
        AssertProblem(RunConsumer(folder.Path), "actor");
    }

    /// <summary>How-to with no check.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "how-to with no check")]
    public void HowToWithNoCheck()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, HowToPage, raw => WithoutSection(raw, "Check"));
        AssertReview(folder.Path, "requires an H2 'Check'");
    }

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
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks</proves>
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
