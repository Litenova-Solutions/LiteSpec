using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static LiteSpec.Cli.Tests.Consumer.ConsumerValidatorTests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Proves the project shape, stack selection, page encoding and record link cases of the consumer pass inside <c>litespec model check</c> against the fixture consumer.</summary>
public sealed class ConsumerValidatorSchemaSecondTests
{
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
    /// <proves>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</proves>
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

    /// <summary>Query-handlers sync target with tenantFilterMode validates against the project schema without project-invalid.</summary>
    /// <proves>litespec/core/scope#write-every-hand-written-litespec-file-in-yaml</proves>
    [Fact(DisplayName = "query-handlers sync target tenantFilterMode validates cleanly")]
    public void QueryHandlersTenantFilterModeValidatesCleanly()
    {
        foreach (var mode in new[] { "explicit-input", "ambient-context" })
        {
            using var folder = ConsumerFixture.Create();
            ConsumerFixture.MutateProject(folder.Path, project =>
            {
                project["sync"] = new JsonArray(
                    new JsonObject
                    {
                        ["kind"] = "query-handlers",
                        ["stack"] = "dotnet",
                        ["path"] = "apps/api/src/Modules/Claimwick.{Module}",
                        ["namespace"] = "Claimwick.{Module}",
                        ["tenantFilterMode"] = mode,
                    });
            });

            AssertAbsent(RunConsumer(folder.Path), "project-invalid");
        }
    }
}
