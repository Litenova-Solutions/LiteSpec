using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Consumer;

/// <summary>Consumer validator cases for documentation paths and page frontmatter.</summary>
public sealed partial class ConsumerValidatorTests
{
    /// <summary>Documentation root that is on disk.</summary>
    /// <proves>litespec/core/model#classify-every-specification-file</proves>
    [Fact(DisplayName = "documentation root that is on disk")]
    public void DocumentationRootThatIsOnDisk()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => PathsOf(project)["docs"] = ".litespec");
        AssertClean(RunConsumer(folder.Path));
    }

    /// <summary>Documentation root that holds no Markdown.</summary>
    /// <proves>litespec/core/model#classify-every-specification-file</proves>
    [Fact(DisplayName = "documentation root that holds no Markdown")]
    public void DocumentationRootThatHoldsNoMarkdown()
    {
        using var folder = ConsumerFixture.Create();
        Directory.CreateDirectory(Path.Combine(folder.Path, "empty-docs"));
        ConsumerFixture.MutateProject(folder.Path, project => PathsOf(project)["docs"] = "empty-docs");
        AssertProblem(RunConsumer(folder.Path), "Scanned no record or Markdown files");
    }

    /// <summary>Project naming a stack the release does not ship.</summary>
    /// <proves>litespec/core/scope#select-a-size-a-shape-and-stacks</proves>
    [Fact(DisplayName = "project naming a stack the release does not ship")]
    public void ProjectNamingUnknownStack()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => project["stacks"] = new JsonArray("dotnet", "cobol"));
        AssertProblem(RunConsumer(folder.Path), "stack 'cobol' is not a stack the pinned LiteSpec release ships");
    }

    internal static TempFolder HomeWithDotnetScopedExtension() =>
        ConsumerFixture.CreateHome(manifest =>
        {
            var extensions = (JsonObject)manifest["extensions"]!;
            extensions["fixture-scoped"] = new JsonObject { ["path"] = "docs/packs/dotnet/fixture.md" };
        });

    /// <summary>Stack-scoped extension with its stack.</summary>
    /// <proves>litespec/core/scope#record-selected-extensions</proves>
    [Fact(DisplayName = "stack-scoped extension with its stack")]
    public void StackScopedExtensionWithItsStack()
    {
        using var folder = ConsumerFixture.Create();
        using var home = HomeWithDotnetScopedExtension();
        ConsumerFixture.MutateProject(folder.Path, project =>
            project["selectedExtensions"] = new JsonArray(new JsonObject { ["id"] = "fixture-scoped", ["criterion"] = "orders need scenario coverage" }));
        AssertAbsent(RunConsumer(folder.Path, home), "supports only the dotnet stack");
    }

    /// <summary>Glossary path that is not on disk.</summary>
    /// <proves>litespec/core/language#record-the-project-vocabulary-as-data</proves>
    [Fact(DisplayName = "glossary path that is not on disk")]
    public void GlossaryPathThatIsNotOnDisk()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateProject(folder.Path, project => PathsOf(project)["glossary"] = ".litespec/missing.yaml");
        AssertProblem(RunConsumer(folder.Path), "paths.glossary '.litespec/missing.yaml' does not exist");
    }

    /// <summary>Page under the documentation root is scanned.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "page under the documentation root is scanned")]
    public void PageUnderTheDocumentationRootIsScanned()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.WriteFile(
            folder.Path,
            ".litespec/behavior/modules/orders/unscanned.md",
            ConsumerFixture.Page(
                ConsumerFixture.Meta("""{"type":"workflow","id":"unscanned","title":"Unscanned"}"""),
                "# Unscanned\n"));
        AssertProblem(RunConsumer(folder.Path), "matches 0 of");
    }

    /// <summary>Removed hand-written status field.</summary>
    /// <proves>litespec/core/principles#compute-completion-from-code-and-tests</proves>
    [Fact(DisplayName = "removed hand-written status field")]
    public void RemovedHandWrittenStatusField()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(
            folder.Path,
            ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml",
            meta => meta["implementationStatus"] = "planned");
        AssertProblem(RunConsumer(folder.Path), "unknown property 'implementationStatus'");
    }

    /// <summary>Result entry without its outcome.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "result entry without its outcome")]
    public void ResultEntryWithoutItsOutcome()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.MutateMeta(
            folder.Path,
            ".litespec/behavior/modules/orders/aggregates/order-claims/use-cases/cancel-order/cancel-order.yaml",
            meta => ((JsonObject)((JsonArray)meta["results"]!)[0]!).Remove("outcome"));
        AssertProblem(RunConsumer(folder.Path), "/results/0");
    }

    /// <summary>Page with no frontmatter block.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "page with no frontmatter block")]
    public void PageWithNoFrontmatterBlock()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.WriteFile(
            folder.Path,
            ".litespec/behavior/modules/orders/plain.md",
            "# Plain\n\nA page with no record.\n");
        AssertProblem(RunConsumer(folder.Path), "no frontmatter block");
    }

    /// <summary>Page with a broken frontmatter block.</summary>
    /// <proves>litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema</proves>
    [Fact(DisplayName = "page with a broken frontmatter block")]
    public void PageWithABrokenFrontmatterBlock()
    {
        using var folder = ConsumerFixture.Create();
        ConsumerFixture.WriteFile(
            folder.Path,
            ".litespec/behavior/modules/orders/broken.md",
            "---\n{bad json\n---\n\n# Broken\n");
        AssertProblem(RunConsumer(folder.Path), "frontmatter is not YAML");
    }
}
