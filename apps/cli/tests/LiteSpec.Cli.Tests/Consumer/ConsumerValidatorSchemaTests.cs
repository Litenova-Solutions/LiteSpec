using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static LiteSpec.Cli.Tests.Consumer.ConsumerValidatorTests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Proves the schema and record-shape cases of the consumer pass inside <c>litespec model check</c> against the fixture consumer.</summary>
public sealed class ConsumerValidatorSchemaTests
{
    /// <summary>Decision that omits its consequences.</summary>
    /// <proves>litespec/core/intent#state-each-decision-with-context-and-choice</proves>
    [Fact(DisplayName = "decision that omits its consequences")]
    public void DecisionThatOmitsItsConsequences()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, DecisionPage, meta => meta.Remove("consequences"));
        AssertProblem(RunConsumer(folder.Path), "missing required property 'consequences'");
    }

    /// <summary>Actor that omits its summary.</summary>
    /// <proves>litespec/core/use-cases#summarize-every-use-case</proves>
    [Fact(DisplayName = "actor that omits its summary")]
    public void ActorThatOmitsItsSummary()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, ActorPage, meta => meta.Remove("summary"));
        AssertProblem(RunConsumer(folder.Path), "missing required property 'summary'");
    }

    /// <summary>Problem that omits its summary.</summary>
    /// <proves>litespec/core/intent#admit-only-outside-pains-as-problems</proves>
    [Fact(DisplayName = "problem that omits its summary")]
    public void ProblemThatOmitsItsSummary()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/problems/slow-delivery/slow-delivery.yaml",
            """{"type":"problem","id":"problem/slow-delivery","title":"Slow Delivery","statement":"Orders take weeks to arrive.","affects":["actor/customer"],"failureCases":["An order waits weeks for delivery while the customer asks the shop where it is."],"workaround":"Customers call the shop to ask where the order is.","cost":"Each waiting order costs the shop one support call.","resolutionCriteria":["Every order reaches its customer within two days."]}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'summary'");
    }

    /// <summary>Constraint that omits its summary.</summary>
    /// <proves>litespec/core/intent#answer-every-constraint</proves>
    [Fact(DisplayName = "constraint that omits its summary")]
    public void ConstraintThatOmitsItsSummary()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/constraints/tax-retention/tax-retention.yaml",
            """{"type":"constraint","id":"constraint/tax-retention","title":"Tax Retention","authority":"Tax office guidance.","sources":[{"name":"tax-guidance","url":"https://example.com/tax","readOn":"2026-01-01"}],"kind":"technical","applies":true,"appliesBecause":"The shop keeps receipts.","scope":"The rule covers receipts. The shop holds only the receipts of orders it sells.","obligations":[{"statement":"The shop keeps its receipts for seven years.","sources":["tax-guidance"]}],"productEffect":"The shop keeps each receipt for seven years."}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'summary'");
    }

    /// <summary>Research whose source publication date is not an ISO date.</summary>
    /// <proves>litespec/core/intent#record-research-with-its-question-conclusion-and-sources</proves>
    [Fact(DisplayName = "research whose source publication date is not an ISO date")]
    public void ResearchWithAPublicationDateThatIsNotADate()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/research/delivery-benchmarks/delivery-benchmarks.yaml",
            """{"type":"research","id":"research/delivery-benchmarks","title":"Delivery Benchmarks","question":"How fast do rivals deliver?","conclusion":"Rivals deliver in two days.","sources":[{"name":"delivery-benchmarks","url":"https://example.com/benchmarks","readOn":"2026-01-01","publishedOn":"January 2026"}],"findings":[{"statement":"Rivals deliver in two days.","sources":["delivery-benchmarks"]}]}""");
        TestRecords.Explain(folder.Path, ".litespec/intent/research/delivery-benchmarks/delivery-benchmarks.md", "# Delivery Benchmarks\n\nRivals deliver in two days.\n\n## Findings\n\nThe benchmarks state it [delivery benchmarks][delivery-benchmarks].\n\n## Source Notes\n\nOne report.\n");
        AssertProblem(RunConsumer(folder.Path), "publishedOn");
    }

    /// <summary>Flow that omits where it starts.</summary>
    /// <proves>litespec/core/intent#state-when-each-flow-starts</proves>
    [Fact(DisplayName = "flow that omits where it starts")]
    public void FlowThatOmitsWhereItStarts()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/flows/submit-and-reimburse/submit-and-reimburse.yaml",
            """{"type":"flow","id":"flow/submit-and-reimburse","title":"Submit and Reimburse","actor":"actor/customer","serves":["goal/faster-delivery"],"summary":"A customer submits a claim and is reimbursed.","finishedWhen":"The customer holds the reimbursement.","steps":[{"id":"step/submit-and-reimburse.submit-claim","title":"Submit Claim","statement":"The customer submits the order.","actor":"actor/customer"}]}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'startedWhen'");
    }

    /// <summary>External system that omits its summary.</summary>
    /// <proves>litespec/core/use-cases#summarize-every-use-case</proves>
    [Fact(DisplayName = "external system that omits its summary")]
    public void ExternalSystemThatOmitsItsSummary()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/behavior/systems/payout-bank.yaml",
            """{"type":"external-system","id":"external-system/payout-bank","title":"Payout Bank"}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'summary'");
    }

    /// <summary>Lasting waiver that omits its reason.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "waiver that omits its reason")]
    public void WaiverThatOmitsItsReason()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/governance/waivers/export-review-bypass.yaml",
            """{"type":"waiver","id":"waiver/export-review-bypass","title":"Export Review Bypass","kind":"lasting","waives":["litespec/core/scope#select-a-size-a-shape-and-stacks"],"appliesTo":["use-case/orders.cancel-order"],"consequences":"The export runs outside review."}""");
        AssertProblem(RunConsumer(folder.Path), "missing required property 'reason'");
    }

    /// <summary>Gap waiver carrying its exit has no H2 requirement.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "gap waiver carrying its exit")]
    public void GapWaiverCarryingItsExit()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/governance/waivers/export-review-bypass.yaml",
            """{"type":"waiver","id":"waiver/export-review-bypass","title":"Export Review Bypass","kind":"gap","waives":["litespec/core/scope#select-a-size-a-shape-and-stacks"],"appliesTo":["use-case/orders.cancel-order"],"reason":"The export runs once.","consequences":"The export runs once outside review.","closedBy":["use-case/orders.cancel-order"],"expiresOn":"2027-01-01","exitWhen":"The export moves into review."}""");
        TestRecords.Write(
            folder.Path,
            ".litespec/governance/waivers/export-unimplemented.yaml",
            """{"type":"waiver","id":"waiver/export-unimplemented","title":"Export Unimplemented","kind":"gap","waives":["behavior-unrecorded"],"appliesTo":["use-case/orders.cancel-order"],"reason":"The export ships later.","closedBy":["use-case/orders.cancel-order"],"exitWhen":"The export ships before the date.","expiresOn":"2027-01-01"}""");
        AssertAbsent(RunReview(folder.Path), "requires an H2");
    }

    /// <summary>Tutorial that omits what the reader built.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "tutorial that omits what the reader built")]
    public void TutorialThatOmitsWhatTheReaderBuilt()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, TutorialPage, raw => WithoutSection(raw, "What You Built"));
        AssertReview(folder.Path, "requires an H2 'What You Built'");
    }

    /// <summary>Command page hiding its mechanism.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "command page hiding its mechanism")]
    public void CommandPageHidingItsMechanism()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(
            folder.Path,
            CommandPage,
            raw => raw.Substring(0, raw.IndexOf("## Underneath", StringComparison.Ordinal)));
        AssertReview(folder.Path, "requires an H2 'Underneath'");
    }

    /// <summary>Configuration page with no precedence.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "configuration page with no precedence")]
    public void ConfigurationPageWithNoPrecedence()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, ConfigurationPage, raw => ReplaceFirst(raw, "## Precedence", "## Notes"));
        AssertReview(folder.Path, "requires an H2 'Precedence'");
    }

    /// <summary>Tutorial page title outside Title Case.</summary>
    /// <proves>litespec/core/authoring#use-controlled-capitalization</proves>
    [Fact(DisplayName = "tutorial page title outside Title Case")]
    public void TutorialPageTitleOutsideTitleCase()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, TutorialPage, raw => ReplaceFirst(raw, "# Run It for the First Time", "# run it for the first time"));
        AssertReview(folder.Path, "H1 'run it for the first time' must use Title Case");
    }

    /// <summary>Small word capitalized in the middle of a tutorial title.</summary>
    /// <proves>litespec/core/authoring#use-controlled-capitalization</proves>
    [Fact(DisplayName = "small word capitalized in the middle of a tutorial title")]
    public void SmallWordCapitalizedInTheMiddleOfATutorialTitle()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateBody(folder.Path, TutorialPage, raw => ReplaceFirst(raw, "# Run It for the First Time", "# Run It For The First Time"));
        AssertReview(folder.Path, "must use Title Case");
    }

    /// <summary>Tutorial example longer than the bound.</summary>
    /// <proves>litespec/core/authoring#use-the-declared-page-contract</proves>
    [Fact(DisplayName = "tutorial example longer than the bound")]
    public void TutorialExampleLongerThanTheBound()
    {
        using var folder = ConsumerFixture.Create();
        var longExample = string.Join(" ", Enumerable.Repeat("word", 121));
        ConsumerFixture.MutateBody(
            folder.Path,
            TutorialPage,
            raw => $"{raw}\n## Example\n\n{longExample}\n");
        AssertReview(folder.Path, "over the 120 word bound");
    }

    /// <summary>Server project with a backend and no frontend.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "server project with a backend and no frontend")]
    public void ServerProjectWithABackendAndNoFrontend()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["stacks"] = new JsonArray("dotnet");
            project.Remove("frontends");
        });
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Client-only project with svelte and no backend.</summary>
    /// <proves>litespec/core/scope#declare-a-consumer-that-has-no-backend</proves>
    [Fact(DisplayName = "client-only project with svelte and no backend")]
    public void ClientOnlyProjectWithSvelteAndNoBackend()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["shape"] = "client-only";
            project["stacks"] = new JsonArray("svelte");
        });
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Frontend platform the project does not name.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "frontend platform the project does not name")]
    public void FrontendPlatformTheProjectDoesNotName()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["frontends"] = new JsonArray(
                new JsonObject { ["name"] = "web", ["path"] = "apps/web", ["platform"] = "svelte" });
        });
        AssertProblem(RunConsumer(folder.Path), "platform 'svelte' is not a stack the project names in stacks");
    }

    /// <summary>Stack whose requires the project does not name.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "stack whose requires the project does not name")]
    public void StackWhoseRequiresTheProjectDoesNotName()
    {
        using var folder = ConsumerFixture.Create();
        using var home = HomeRequiringDotnetForSvelte();
        ConsumerFixture.MutateProject(folder.Path, project => project["stacks"] = new JsonArray("svelte"));
        AssertProblem(RunConsumer(folder.Path, home), "stack 'svelte' requires 'dotnet'");
    }

    /// <summary>Frontend stack whose pairsWith excludes the backend.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "frontend stack whose pairsWith excludes the backend")]
    public void FrontendStackWhosePairsWithExcludesTheBackend()
    {
        using var folder = ConsumerFixture.Create();
        using var home = HomePairingSvelteWith("cobol");
        ConsumerFixture.MutateProject(folder.Path, project => project["stacks"] = new JsonArray("dotnet", "svelte"));
        AssertProblem(RunConsumer(folder.Path, home), "pairs only with cobol, not with backend stack 'dotnet'");
    }

    /// <summary>Child validator findings merge with their prefix.</summary>
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks</proves>
    [Fact(DisplayName = "child validator findings merge with their prefix")]
    public void ChildValidatorFindingsMergeWithTheirPrefix()
    {
        using var folder = ConsumerFixture.Create();
        // A controlled frontend whose stylesheet does not exist fails the child
        // validator, and its findings merge into this validator's list.
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["stacks"] = new JsonArray("dotnet", "svelte");
            project["frontends"] = new JsonArray(
                new JsonObject
                {
                    ["name"] = "web",
                    ["path"] = "apps/web",
                    ["platform"] = "svelte",
                    ["ui"] = new JsonObject
                    {
                        ["profile"] = "application-balanced",
                        ["globalCss"] = "apps/web/src/app.css",
                    },
                });
        });
        ConsumerFixture.WriteFile(folder.Path, "apps/web/package.json", "{}\n");
        AssertProblem(RunConsumer(folder.Path), "controlled UI:");
    }

    /// <summary>Failing run writes its problems as an array.</summary>
    /// <proves>litespec/core/intent#state-each-decision-with-context-and-choice</proves>
    [Fact(DisplayName = "failing run writes its problems as an array")]
    public void FailingRunWritesItsProblemsAsAnArray()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, DecisionPage, meta => meta.Remove("consequences"));
        var result = RunConsumer(folder.Path, "--format", "json");
        Assert.Equal(1, result.Status);
        var parsed = (JsonObject)JsonNode.Parse(result.Stdout)!;
        var messages = parsed["findings"]!.AsArray()
            .Select(finding => (JsonObject)finding!)
            .Where(finding => (string?)finding["code"] == "record-invalid")
            .Select(finding => (string?)finding["message"] ?? string.Empty);
        Assert.Contains(messages, message => message.Contains("missing required property 'consequences'", StringComparison.Ordinal));
    }

    /// <summary>Page with a leading byte-order mark.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "page with a leading byte-order mark")]
    public void PageWithALeadingByteOrderMark()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.WriteFile(
            folder.Path,
            ".litespec/behavior/modules/orders/bom-page.md",
            char.ConvertFromUtf32(0xFEFF) + ConsumerFixture.Page(
                ConsumerFixture.Meta("""{"type":"reference","id":"bom-page","title":"BOM Page"}"""),
                """
                # BOM Page

                ## Intent

                This page carries a leading mark.

                ## Reference

                | Name | Value |
                |:---|:---|
                | `mark` | `strip` |

                """));
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Controlled frontend with inline UI primitives and no shared UI package passes cleanly.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-upstream-primitives-inline-from-the-registry</proves>
    [Fact(DisplayName = "controlled frontend without a shared package passes cleanly")]
    public void ControlledFrontendWithoutSharedPackagePassesCleanly()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["stacks"] = new JsonArray("dotnet", "svelte");
            project["frontends"] = new JsonArray(
                new JsonObject
                {
                    ["name"] = "web",
                    ["path"] = "apps/web",
                    ["platform"] = "svelte",
                    ["ui"] = new JsonObject
                    {
                        ["profile"] = "application-balanced",
                        ["globalCss"] = "apps/web/src/app.css",
                    },
                });
        });
        ConsumerFixture.WriteFile(folder.Path, "apps/web/package.json", "{}\n");
        ConsumerFixture.WriteFile(folder.Path, "apps/web/src/app.css", "@import \"tailwindcss\";\n");
        AssertAbsent(RunConsumer(folder.Path), "project-invalid");
    }

    /// <summary>Flow carrying its steps and goal serves.</summary>
    /// <proves>litespec/core/intent#lead-each-flow-toward-the-record-it-exists-for</proves>
    [Fact(DisplayName = "flow carrying its steps and goal serves")]
    public void FlowCarryingItsStepsAndGoalServes()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/flows/submit-and-reimburse/submit-and-reimburse.yaml",
            """{"type":"flow","id":"flow/submit-and-reimburse","title":"Submit and Reimburse","actor":"actor/customer","serves":["goal/faster-delivery"],"summary":"A customer submits a claim and is reimbursed.","finishedWhen":"The customer holds the reimbursement.","startedWhen":"The customer has a claim to submit.","steps":[{"id":"step/submit-and-reimburse.submit-claim","title":"Submit Claim","statement":"The customer submits the order.","actor":"actor/customer","carries":["requirement/pricing.flat-fee"],"branches":[{"when":"The shop refuses the claim.","ends":"The claim is refused and nothing is reimbursed."}]}]}""");
        TestRecords.Explain(
            folder.Path,
            ".litespec/intent/flows/submit-and-reimburse/submit-and-reimburse.md",
            "# Submit and Reimburse\n\n## Example\n\nAlex submits a claim on Monday and is reimbursed by Friday.\n");
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Feature carrying its offering and advances.</summary>
    /// <proves>litespec/core/intent#state-each-feature-with-its-offering</proves>
    [Fact(DisplayName = "feature carrying its offering and advances")]
    public void FeatureCarryingItsOfferingAndAdvances()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/problems/slow-delivery/features/approval-reminders/approval-reminders.yaml",
            """{"type":"feature","id":"feature/approval-reminders","title":"Approval Reminders","summary":"Managers get a reminder for claims waiting past three days.","offering":"Managers get a reminder for claims waiting past three days.","advances":["goal/faster-delivery"],"successCriteria":["The product sends one reminder for each claim that waits past three days.","The reminder names the claim and its waiting time."],"excludes":["Claims decided in time never trigger a reminder.","The reminder carries no other claim data."]}""");
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Scenario ending in a derived generic refusal.</summary>
    /// <proves>litespec/core/use-cases#derive-generic-refusals-instead-of-writing-them</proves>
    [Fact(DisplayName = "scenario ending in a derived generic refusal")]
    public void ScenarioEndingInADerivedGenericRefusal()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml", meta => ScenarioResult(meta, "result/cancel-order.forbidden"));
        AssertClean(RunConsumer(folder.Path));
    }
}
