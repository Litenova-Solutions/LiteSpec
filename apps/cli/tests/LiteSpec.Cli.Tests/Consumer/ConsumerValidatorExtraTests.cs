using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static LiteSpec.Cli.Tests.Consumer.ConsumerValidatorTests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Proves the second half of the consumer pass inside litespec model check against the fixture consumer.</summary>
public sealed class ConsumerValidatorExtraTests
{
    /// <summary>A template placeholder left in the project file.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "a template placeholder left in the project file")]
    public void TemplatePlaceholderLeftInTheProjectFile()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => ((JsonObject)project["project"]!)["name"] = "__PROJECT__");
        AssertProblem(RunConsumer(folder.Path), "template placeholder '__PROJECT__' is not filled");
    }

    /// <summary>Reviewed version outside its form.</summary>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "reviewed version outside its form")]
    public void ReviewedVersionOutsideItsForm()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => project["reviewedLiteSpecVersion"] = "v3");
        AssertProblem(RunConsumer(folder.Path), "/reviewedLiteSpecVersion");
    }

    /// <summary>Frontend platform outside the stacks.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "frontend platform outside the stacks")]
    public void FrontendPlatformOutsideTheStacks()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["frontends"] = new JsonArray(
                new JsonObject { ["name"] = "web", ["path"] = "apps/web", ["platform"] = "winforms" });
        });
        AssertProblem(RunConsumer(folder.Path), "/frontends/0/platform");
    }

    /// <summary>A candidate of the installed release is reviewed for that release, so it is not drift.</summary>
    /// <proves>litespec/core/authoring#record-the-reviewed-litespec-release</proves>
    [Fact(DisplayName = "reviewed candidate of the installed release")]
    public void ReviewedCandidateOfTheInstalledRelease()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => project["reviewedLiteSpecVersion"] = ConsumerFixture.ManifestVersion + "-rc.1");
        var problems = Problems(RunConsumer(folder.Path));
        Assert.DoesNotContain(problems, problem => problem.Contains("does not match the installed LiteSpec tool release", StringComparison.Ordinal));
    }

    /// <summary>Extension the manifest does not ship.</summary>
    /// <proves>litespec/core/scope#record-selected-extensions</proves>
    [Fact(DisplayName = "extension the manifest does not ship")]
    public void ExtensionTheManifestDoesNotShip()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["selectedExtensions"] = new JsonArray(
                new JsonObject
                {
                    ["id"] = "no-such-extension",
                    ["criterion"] = "Nothing needs it.",
                });
        });
        AssertProblem(RunConsumer(folder.Path), "is not an extension in the pinned LiteSpec release");
    }

    /// <summary>Access carrying a self scope without its identity input.</summary>
    /// <proves>litespec/core/access#name-the-caller-identity-of-a-self-scope</proves>
    [Fact(DisplayName = "access carrying a self scope without its identity")]
    public void AccessCarryingScopeWithoutIdentity()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            AccessUseCasePath,
            UseCaseWith(""""access":{"grant":"permission/cancel-order","tenant":"own","scope":"self"}""""));
        AssertProblem(RunConsumer(folder.Path), "missing required property 'identityInput'");
    }

    /// <summary>Access carrying a scope outside self.</summary>
    /// <proves>litespec/core/access#name-the-caller-identity-of-a-self-scope</proves>
    [Fact(DisplayName = "access carrying a scope outside self")]
    public void AccessCarryingScopeOutsideSelf()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            AccessUseCasePath,
            UseCaseWith(""""access":{"grant":"permission/cancel-order","tenant":"own","scope":"tenant","identityInput":"customer"}""""));
        AssertProblem(RunConsumer(folder.Path), "access/scope");
    }

    /// <summary>Access carrying the retired window field.</summary>
    /// <proves>litespec/core/access#limit-the-age-of-a-sign-in</proves>
    [Fact(DisplayName = "access carrying the retired window field")]
    public void AccessCarryingTheRetiredWindowField()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            AccessUseCasePath,
            UseCaseWith(""""access":{"grant":"permission/cancel-order","tenant":"own","recentSignInLimit":"setting/orders.sign-in-window"}""""));
        AssertProblem(RunConsumer(folder.Path), "unknown property 'recentSignInLimit'");
    }

    /// <summary>Glossary with the old version.</summary>
    /// <proves>litespec/core/language#record-the-project-vocabulary-as-data</proves>
    [Fact(DisplayName = "glossary with the old version")]
    public void GlossaryFileWithTheOldVersion()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateYaml(folder.Path, GlossaryFile, record => record["schemaVersion"] = 1);
        AssertProblem(RunConsumer(folder.Path), "/schemaVersion");
    }

    /// <summary>Flow carrying a field its type does not declare.</summary>
    /// <proves>litespec/core/intent#lead-each-flow-toward-the-record-it-exists-for</proves>
    [Fact(DisplayName = "flow carrying a field its type does not declare")]
    public void FlowCarryingAnUndeclaredField()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/flows/submit-and-reimburse/submit-and-reimburse.yaml",
            """{"type":"flow","id":"flow/submit-and-reimburse","title":"Submit and Reimburse","actor":"actor/customer","serves":["goal/faster-delivery"],"destination":"The customer is reimbursed.","summary":"A customer submits a claim and is reimbursed.","finishedWhen":"The customer holds the reimbursement.","startedWhen":"The customer has a claim to submit.","steps":[{"id":"step/submit-and-reimburse.submit-claim","title":"Submit Claim","statement":"The customer submits the order.","actor":"actor/customer","carries":["requirement/pricing.flat-fee"],"branches":[{"when":"The shop refuses the claim.","ends":"The claim is refused and nothing is reimbursed."}]}]}""");
        AssertProblem(RunConsumer(folder.Path), "unknown property 'destination'");
    }

    /// <summary>Feature carrying a field its type does not declare.</summary>
    /// <proves>litespec/core/intent#state-each-feature-with-its-offering</proves>
    [Fact(DisplayName = "feature carrying a field its type does not declare")]
    public void FeatureCarryingAnUndeclaredField()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/intent/problems/slow-delivery/features/approval-reminders/approval-reminders.yaml",
            """{"type":"feature","id":"feature/approval-reminders","title":"Approval Reminders","summary":"Managers get a reminder for claims waiting past three days.","offering":"Managers get a reminder for claims waiting past three days.","state":"shipped","advances":["goal/faster-delivery"],"successCriteria":["The product sends one reminder for each claim that waits past three days.","The reminder names the claim and its waiting time."],"excludes":["Claims decided in time never trigger a reminder.","The reminder carries no other claim data."]}""");
        AssertProblem(RunConsumer(folder.Path), "unknown property 'state'");
    }

    /// <summary>Scenario ending in a module-prefixed derived refusal.</summary>
    /// <proves>litespec/core/use-cases#derive-generic-refusals-instead-of-writing-them</proves>
    [Fact(DisplayName = "scenario ending in a module-prefixed derived refusal")]
    public void ScenarioEndingInAModulePrefixedDerivedRefusal()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml", meta => ScenarioResult(meta, "result/orders.cancel-order.forbidden"));
        AssertProblem(RunConsumer(folder.Path), "matches none of the 2 allowed shapes");
    }

    /// <summary>Documentation root that is not on disk.</summary>
    /// <proves>litespec/core/model#classify-every-specification-file</proves>
    [Fact(DisplayName = "documentation root that is not on disk")]
    public void DocumentationRootThatIsNotOnDisk()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => PathsOf(project)["docs"] = "documentation");
        AssertProblem(RunConsumer(folder.Path), "paths.docs 'documentation' does not exist");
    }

    /// <summary>Project naming no backend stack.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "project naming no backend stack")]
    public void ProjectNamingNoBackendStack()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => project["stacks"] = new JsonArray("svelte"));
        AssertProblem(RunConsumer(folder.Path), "stacks name 0 backend stacks; name exactly one of dotnet");
    }

    /// <summary>Stack-scoped extension without its stack.</summary>
    /// <proves>litespec/core/scope#record-selected-extensions</proves>
    [Fact(DisplayName = "stack-scoped extension without its stack")]
    public void StackScopedExtensionWithoutItsStack()
    {
        using var folder = ConsumerFixture.Create();
        using var home = HomeWithDotnetScopedExtension();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["stacks"] = new JsonArray("svelte");
            project["selectedExtensions"] = new JsonArray(new JsonObject { ["id"] = "fixture-scoped", ["criterion"] = "orders need scenario coverage" });
        });
        AssertProblem(RunConsumer(folder.Path, home), "extensions 'fixture-scoped' supports only the dotnet stack, which the project does not name in stacks");
    }

    /// <summary>Frontend declaring the backend stack as its platform.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "frontend declaring the backend stack as its platform")]
    public void FrontendDeclaringBackendStackAsPlatform()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => ((JsonArray)project["frontends"]!).Add(new JsonObject { ["name"] = "web", ["path"] = "apps/web", ["platform"] = "dotnet" }));
        AssertProblem(RunConsumer(folder.Path), "/frontends/0/platform");
    }

    /// <summary>Frontend path that is not on disk.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "frontend path that is not on disk")]
    public void FrontendPathThatIsNotOnDisk()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project =>
        {
            project["frontends"] = new JsonArray(
                new JsonObject { ["name"] = "web", ["path"] = "apps/missing", ["platform"] = "svelte" });
        });
        AssertProblem(RunConsumer(folder.Path), "frontend 'web' path 'apps/missing' does not exist");
    }

    /// <summary>Missing required title.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "missing required title")]
    public void MissingRequiredTitle()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(
            folder.Path,
            ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml",
            meta => meta.Remove("title"));
        AssertProblem(RunConsumer(folder.Path), "missing required property 'title'");
    }

    /// <summary>Use-case kind outside command and query.</summary>
    /// <proves>litespec/core/use-cases#give-each-use-case-a-command-or-query-kind</proves>
    [Fact(DisplayName = "use-case kind outside command and query")]
    public void UseCaseKindOutsideCommandAndQuery()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(
            folder.Path,
            ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml",
            meta => meta["kind"] = "mutation");
        AssertProblem(RunConsumer(folder.Path), "/kind");
    }

    /// <summary>Retired page type from the old model.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "retired page type from the old model")]
    public void RetiredPageTypeFromTheOldModel()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(
            folder.Path,
            ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml",
            meta => meta["type"] = "business-record");
        AssertProblem(RunConsumer(folder.Path), "matches 0 of");
    }

    /// <summary>A report Markdown file the verify, audit or explore command writes is tool output, not a page.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "tool report Markdown is not a page")]
    public void ToolReportMarkdownIsNotAPage()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.WriteFile(folder.Path, ".litespec/audit/semantic/orders.place-order.md", "# Place Order\n\nA review packet.\n");
        ConsumerFixture.WriteFile(folder.Path, ".litespec/verify/notes.md", "# Notes\n\nA run note.\n");
        ConsumerFixture.WriteFile(folder.Path, ".litespec/explore/2026-11-27.md", "# Walk\n\nA walk report.\n");
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Quality requirement missing a scenario field.</summary>
    /// <param name="field">The quality scenario field the case removes, such as stimulus or measure.</param>
    /// <proves>litespec/core/intent#state-each-quality-requirement-as-a-scenario</proves>
    [Theory(DisplayName = "quality requirement missing a scenario field")]
    [InlineData("stimulus")]
    [InlineData("environment")]
    [InlineData("response")]
    [InlineData("measure")]
    // The InlineData values name each scenario field case.
    public void QualityRequirementMissingScenarioField(string field)
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, ".litespec/intent/problems/slow-delivery/features/pricing/requirements/flat-fee/flat-fee.yaml", meta => QualityRecord(meta, [field]));
        AssertProblem(RunConsumer(folder.Path), $"missing required property '{field}'");
    }

    /// <summary>Technical decision naming a requirement in basedOn.</summary>
    /// <proves>litespec/core/model#keep-rules-and-targets-out-of-technical-decisions</proves>
    [Fact(DisplayName = "technical decision naming a requirement in basedOn")]
    public void TechnicalDecisionNamingRequirement()
    {
        using var folder = ConsumerFixture.Create();
        TestRecords.Write(
            folder.Path,
            ".litespec/implementation/decisions/0002-order-claim-store.yaml",
            """{"type":"decision","id":"decision/0002-order-claim-store","title":"Store order claims as documents","options":[{"name":"Documents","pros":"Each claim reads as one record.","cons":"Cross-claim reports need an index."}],"choice":"Documents","consequences":"The document store owns claim persistence.","reopenedWhen":"Cross-claim reports pass one hundred a day.","basedOn":["requirement/pricing.flat-fee"],"context":"Each claim reads as one record with no joins."}""");
        TestRecords.Explain(
            folder.Path,
            ".litespec/implementation/decisions/0002-order-claim-store.md",
            """
            # Store Order Claims as Documents

            The shop chooses how to store each order claim.

            ## Context

            Each claim reads as one record with no joins.

            ## Options

            Documents keep each claim whole, or rows split each claim across tables.

            ## Decision

            The shop stores each claim as one document.

            ## Consequences

            Cross-claim reports need an index.

            ## Revisit Conditions

            Reports across claims slow down past the index's size.

            """);
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Consumer findings carry their level and code.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact(DisplayName = "consumer findings carry their level and code")]
    public void ConsumerFindingsCarryTheirLevelAndCode()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, BriefPage, meta => meta.Remove("summary"));
        var problems = Problems(RunConsumer(folder.Path));
        Assert.NotEmpty(problems);
        Assert.All(problems, problem =>
        {
            Assert.Contains("[G]", problem);
            Assert.Contains("[record-invalid]", problem);
        });
    }

    /// <summary>Pricing feature that omits its offering.</summary>
    /// <proves>litespec/core/intent#state-each-feature-with-its-offering</proves>
    [Fact(DisplayName = "pricing feature that omits its offering")]
    public void PricingFeatureThatOmitsItsOffering()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(folder.Path, RequirementPage, meta => meta.Remove("offering"));
        AssertProblem(RunConsumer(folder.Path), "missing required property 'offering'");
    }
}
