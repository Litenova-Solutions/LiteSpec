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
}
