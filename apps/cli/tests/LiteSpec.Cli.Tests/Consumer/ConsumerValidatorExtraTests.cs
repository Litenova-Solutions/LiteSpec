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
}
