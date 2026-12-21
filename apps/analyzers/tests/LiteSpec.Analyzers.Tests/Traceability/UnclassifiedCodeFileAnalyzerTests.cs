using System.Collections.Immutable;
using System.Text;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Analyzers.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.Traceability;

/// <summary>
///     Tests for LS5015, the fail-loud layer classification of code files, and LS3011, the
///     comment-only husk ban, with the structured project claim reading, the Contracts event
///     exclusion, and the shared layer mapping that feed them.
/// </summary>
public sealed class UnclassifiedCodeFileAnalyzerTests
{
    /// <summary>The project file that claims an own Implementation and LiteSpec's Proof.</summary>
    private const string OwnImplementationProject =
        "schemaVersion: 1\nlayers:\n  intent: litespec\n  behavior: litespec\n  implementation: own\n  proof: litespec\n";

    /// <summary>LS5015 reports a file in a lowercase domain folder, which no layer folder matches.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports a file in a lowercase domain folder")]
    public Task ReportsALowercaseDomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/domain/Expense.cs",
                "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 accepts a file in a Domain folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 accepts a file in a Domain folder")]
    public Task AcceptsADomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports a file in an uppercase DOMAIN folder: the case mismatch classifies nothing.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports a file in an uppercase DOMAIN folder")]
    public Task ReportsAnUppercaseDomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/DOMAIN/Expense.cs",
                "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports a test file whose assembly misses the Tests segment its folder names.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports a test file whose assembly misses the Tests segment")]
    public Task ReportsATestFileWhoseAssemblyMissesTheTestsSegment() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending.Tests/Expenses/ExpenseTests.cs",
                "{|LS5015:|}namespace Claimwick.Spending.Tests;\n\ninternal sealed class ExpenseTests\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 accepts a test file whose assembly names the Tests segment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 accepts a test file whose assembly names the Tests segment")]
    public Task AcceptsATestFileWhoseAssemblyNamesTheTestsSegment() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending.Tests/Expenses/ExpenseTests.cs",
                "namespace Claimwick.Spending.Tests;\n\ninternal sealed class ExpenseTests\n{\n}\n")],
            assemblyName: "Claimwick.Spending.Tests");

    /// <summary>LS5015 skips generated files, root files, and a host Program file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 skips generated files, root files, and a host Program file")]
    public Task SkipsGeneratedAndRootFiles() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [
                ("Claimwick.Spending/domain/Expense.g.cs",
                    "namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n"),
                ("Claimwick.Spending/Helpers/AssemblyInfo.cs",
                    "namespace Claimwick.Spending;\n\ninternal sealed class AssemblyInfoMarker\n{\n}\n"),
                ("Claimwick.Spending/Hosts/Program.cs",
                    "namespace Claimwick.Spending;\n\ninternal static class Program\n{\n}\n"),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 stays silent on a production file when Implementation follows the project's own practice.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 stays silent on a production file with an own implementation")]
    public Task SkipsAProductionFileWithAnOwnImplementation() =>
        Verify.AnalyzerWithRecordsAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/domain/Expense.cs",
                "namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            [("Claimwick/.litespec/project.yaml", OwnImplementationProject)],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 reports a test file with an own Implementation when Proof follows LiteSpec's practice.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports a test file with an own implementation when proof is litespec")]
    public Task ReportsATestFileWithAnOwnImplementation() =>
        Verify.AnalyzerWithRecordsAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending.Tests/Expenses/ExpenseTests.cs",
                "{|LS5015:|}namespace Claimwick.Spending.Tests;\n\ninternal sealed class ExpenseTests\n{\n}\n")],
            [("Claimwick/.litespec/project.yaml", OwnImplementationProject)],
            assemblyName: "Claimwick.Spending");

    /// <summary>The structured claim reads a block mapping with comments around the practices.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void StructuredBlockYamlWithCommentsIsRead()
    {
        var claims = ClaimGate.Declared(OptionsFor(
            "# The Claimwick spending module\nschemaVersion: 1\nlayers:\n  # Practices this project follows\n  implementation: own # built by the project\n  proof: litespec\n"));

        Assert.False(claims.Intent);
        Assert.False(claims.Behavior);
        Assert.Equal(LayerPractice.Own, claims.Implementation);
        Assert.Equal(LayerPractice.LiteSpec, claims.Proof);
    }

    /// <summary>The structured claim reads a flow mapping on one line.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void StructuredFlowYamlIsRead()
    {
        var claims = ClaimGate.Declared(OptionsFor(
            "schemaVersion: 1\nlayers: { intent: litespec, behavior: litespec, implementation: own, proof: litespec }\n"));

        Assert.True(claims.Intent);
        Assert.True(claims.Behavior);
        Assert.Equal(LayerPractice.Own, claims.Implementation);
        Assert.Equal(LayerPractice.LiteSpec, claims.Proof);
    }

    /// <summary>The build properties decide the claim when no project file is present.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void BuildPropertyFallsBackWhenNoProjectFileIsPresent()
    {
        var claims = ClaimGate.Declared(OptionsFor(
            null,
            new Dictionary<string, string>
            {
                [ClaimGate.ImplementationKey] = "own",
                [ClaimGate.ProofKey] = string.Empty,
            }));

        Assert.Equal(LayerPractice.Own, claims.Implementation);
        Assert.Null(claims.Proof);
    }

    /// <summary>An explicit build property overrides the practice the project file names.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void ExplicitBuildPropertyOverridesTheProjectFile()
    {
        var claims = ClaimGate.Declared(OptionsFor(
            "schemaVersion: 1\nlayers:\n  implementation: litespec\n  proof: litespec\n",
            new Dictionary<string, string> { [ClaimGate.ImplementationKey] = "own" }));

        Assert.Equal(LayerPractice.Own, claims.Implementation);
        Assert.Equal(LayerPractice.LiteSpec, claims.Proof);
    }

    /// <summary>A project file with no layers block claims every layer with LiteSpec's practice.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void ProjectFileWithoutLayersClaimsEveryLayer()
    {
        var claims = ClaimGate.Declared(OptionsFor("schemaVersion: 1\n"));

        Assert.Equal(LayerClaims.All, claims);
    }

    /// <summary>A type in a flat Contracts Events folder is a fact, never a public query or public command.</summary>
    /// <proves>litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project</proves>
    [Fact]
    public void FlatEventsFolderIsNoPublicQueryOrCommand()
    {
        Assert.False(Contracts.IsPublicQueryOrCommand(
            "Modules/Claimwick.Spending.Contracts/Expenses/Events/ExpenseApprovedModuleEvent.cs", "ExpenseApprovedModuleEvent"));
        Assert.False(Contracts.IsPublicQueryOrCommand(
            "Claimwick.Modules/Spending/Contracts/Expenses/Events/ExpenseApprovedQuery.cs", "ExpenseApprovedQuery"));
        Assert.False(Contracts.IsPublicQueryOrCommand(
            "Modules/Claimwick.Spending.Contracts/Events/ExpenseApprovedQuery.cs", "ExpenseApprovedQuery"));
        Assert.False(Contracts.IsPublicQueryOrCommand(
            "Modules/Claimwick.Spending.Contracts/Expenses/Events/OnExpenseApproved/ExpenseApprovedQuery.cs", "ExpenseApprovedQuery"));
        Assert.True(Contracts.IsPublicQueryOrCommand(
            "Modules/Claimwick.Spending.Contracts/Expenses/ApproveExpense/ApproveExpenseCommand.cs", "ApproveExpenseCommand"));
    }

    /// <summary>A transport Mcp file maps to the Mcp layer in both the code map and the file scope.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpFileMapsToTheMcpLayer()
    {
        const string path = "Claimwick.Modules/Spending/Mcp/Expenses/ReimburseExpense/ReimburseExpenseTool.cs";
        var tree = CSharpSyntaxTree.ParseText(SourceText.From("namespace Fixture;\n", Encoding.UTF8), path: path, cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create(
            "Claimwick.Modules", [tree, CSharpSyntaxTree.ParseText(SourceText.From("namespace Fixture;\n", Encoding.UTF8), path: "Claimwick.Modules/Spending/Domain/Expenses/Expense.cs", cancellationToken: TestContext.Current.CancellationToken)]);
        var options = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty);

        Assert.Equal(ArchitectureLayer.Mcp, CodeMap.For(compilation, options).LayerOf(path));
        Assert.Equal(ArchitectureLayer.Mcp, FileScope.For(compilation, options, _ => true).LayerOf(tree));
    }

    /// <summary>A rulebook model file maps to Domain and a variant set file maps to RulebookSet.</summary>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void RulebookModelAndVariantSetMapToTheirLayers()
    {
        Assert.Equal(
            ArchitectureLayer.Domain,
            MapFor("Claimwick.Pricing", "Claimwick/Rulebooks/Claimwick.Pricing/Rate.cs").LayerOf("Claimwick/Rulebooks/Claimwick.Pricing/Rate.cs"));
        Assert.Equal(
            ArchitectureLayer.RulebookSet,
            MapFor("Claimwick.Pricing.Standard", "Claimwick/Rulebooks/Claimwick.Pricing.Standard/RateTable.cs").LayerOf("Claimwick/Rulebooks/Claimwick.Pricing.Standard/RateTable.cs"));
    }

    /// <summary>A file in a lowercase domain folder maps to Unknown in both the code map and the file scope.</summary>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void LowercaseDomainMapsToUnknown()
    {
        const string path = "Claimwick.Spending/domain/Expense.cs";
        var tree = CSharpSyntaxTree.ParseText(SourceText.From("namespace Fixture;\n", Encoding.UTF8), path: path, cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create("Claimwick.Spending", [tree]);
        var options = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty);

        Assert.Equal(ArchitectureLayer.Unknown, CodeMap.For(compilation, options).LayerOf(path));
        Assert.Equal(ArchitectureLayer.Unknown, FileScope.For(compilation, options, _ => true).LayerOf(tree));
    }

    /// <summary>LS5015 reports an AssemblyInfo file in a lowercase domain folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 reports an AssemblyInfo file in a lowercase domain folder")]
    public Task ReportsAnAssemblyInfoFileInALowercaseDomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/domain/AssemblyInfo.cs",
                "{|LS5015:|}namespace Claimwick.Spending;\n\ninternal sealed class AssemblyInfoMarker\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>An AssemblyInfo file inside any layer folder, in any case, is not exempt, while one outside every layer folder stays exempt.</summary>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void AssemblyInfoInALayerFolderIsNotExempt()
    {
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/Domain/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/domain/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/Application/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/application/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/Ports/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/Infrastructure/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/WebApi/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/ReadModels/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/Mcp/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/Rulebooks/AssemblyInfo.cs"));
        Assert.False(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/Contracts/AssemblyInfo.cs"));
        Assert.True(FileClassification.IsExemptGeneratedOrRootFile("Claimwick.Spending/Helpers/AssemblyInfo.cs"));
        Assert.True(FileClassification.IsExemptGeneratedOrRootFile("AssemblyInfo.cs"));
        Assert.Equal(
            ArchitectureLayer.Unknown,
            MapFor("Claimwick.Spending", "Claimwick.Spending/domain/AssemblyInfo.cs").LayerOf("Claimwick.Spending/domain/AssemblyInfo.cs"));
    }

    /// <summary>Files under src, Hosts, and Modules roots with no layer folder map to Unknown in both the code map and the file scope.</summary>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void SrcHostsAndModulesRootsMapToUnknown()
    {
        const string srcPath = "apps/api/src/Helpers/Expense.cs";
        const string hostsPath = "Hosts/CustomHost/Expense.cs";
        const string modulesPath = "Modules/CustomModule/Expense.cs";

        Assert.Equal(ArchitectureLayer.Unknown, MapFor("Claimwick.Spending", srcPath).LayerOf(srcPath));
        Assert.Equal(ArchitectureLayer.Unknown, MapFor("Claimwick.Spending", hostsPath).LayerOf(hostsPath));
        Assert.Equal(ArchitectureLayer.Unknown, MapFor("Claimwick.Spending", modulesPath).LayerOf(modulesPath));

        var tree = CSharpSyntaxTree.ParseText(SourceText.From("namespace Fixture;\n", Encoding.UTF8), path: srcPath, cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create("Claimwick.Spending", [tree]);
        var options = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty);

        Assert.Equal(ArchitectureLayer.Unknown, FileScope.For(compilation, options, _ => true).LayerOf(tree));
    }

    /// <summary>LS5015 stays silent on a src file when Implementation follows the project's own practice.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 stays silent on a src file with an own implementation")]
    public Task StaysSilentForASrcFileWithAnOwnImplementationInTraceabilityTests() =>
        Verify.AnalyzerWithRecordsAsync<UnclassifiedCodeFileAnalyzer>(
            [("apps/api/src/Helpers/Expense.cs",
                "namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            [("Claimwick/.litespec/project.yaml", OwnImplementationProject)],
            assemblyName: "Claimwick.Spending");

    /// <summary>The declared LiteSpecLayer property decides the layer of a lowercase domain file.</summary>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void DeclaredLayerOverridesALowercaseDomainFolder()
    {
        var options = OptionsFor(
            null,
            new Dictionary<string, string> { [ClaimGate.LayerKey] = "Domain" });

        Assert.Equal(
            ArchitectureLayer.Domain,
            MapFor("Claimwick.Spending", "Claimwick.Spending/domain/Expense.cs", options).LayerOf("Claimwick.Spending/domain/Expense.cs"));
    }

    /// <summary>Shared Mcp plumbing in the Platform project maps to Infrastructure.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void PlatformMcpMapsToInfrastructure()
    {
        Assert.Equal(
            ArchitectureLayer.Infrastructure,
            MapFor("Claimwick.Platform", "Platform/Mcp/Shared/McpHosting.cs").LayerOf("Platform/Mcp/Shared/McpHosting.cs"));
    }

    /// <summary>LS5015 stays silent for a linked compile item outside the project root with no layer, assembly, or test segment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 stays silent for a linked file outside the project root")]
    public Task StaysSilentForALinkedFileOutsideTheProjectRoot() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("/shared/Helpers/Expense.cs",
                "namespace Claimwick.Spending;\n\ninternal sealed class Expense\n{\n}\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>An absolute path holding the assembly folder still counts as claimed, so its lowercase domain folder maps to Unknown.</summary>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void AbsolutePathWithAssemblySegmentMapsToUnknown()
    {
        const string path = "/home/user/Claimwick.Spending/domain/Expense.cs";

        Assert.Equal(ArchitectureLayer.Unknown, MapFor("Claimwick.Spending", path).LayerOf(path));
        Assert.Equal(ArchitectureLayer.None, MapFor("Claimwick.Spending", "/shared/Helpers/Expense.cs").LayerOf("/shared/Helpers/Expense.cs"));
    }

    /// <summary>A partial type applies through any of its declaring files, not only its first.</summary>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact]
    public void PartialTypeAppliesThroughAnyDeclaringFile()
    {
        const string source = "namespace Fixture;\n\npublic partial class PartialExpense\n{\n}\n";
        var domainTree = CSharpSyntaxTree.ParseText(SourceText.From(source, Encoding.UTF8), path: "Claimwick.Spending/Domain/PartialExpense.cs", cancellationToken: TestContext.Current.CancellationToken);
        var applicationTree = CSharpSyntaxTree.ParseText(SourceText.From(source, Encoding.UTF8), path: "Claimwick.Spending/Application/PartialExpense.cs", cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create("Claimwick.Spending", [domainTree, applicationTree]);
        var options = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty);
        var type = compilation.GetTypeByMetadataName("Fixture.PartialExpense");

        Assert.NotNull(type);
        Assert.True(FileScope.For(compilation, options, layer => layer == ArchitectureLayer.Application).AppliesTo(type!));
        Assert.True(FileScope.For(compilation, options, layer => layer == ArchitectureLayer.Domain).AppliesTo(type!));
        Assert.False(FileScope.For(compilation, options, layer => layer == ArchitectureLayer.Infrastructure).AppliesTo(type!));
    }

    /// <summary>LS3011 reports a comment-only file in a Domain folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 reports a comment-only file in a Domain folder")]
    public Task ReportsACommentOnlyFileInADomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "{|LS3011:|}// The expense record lands here.\nnamespace Claimwick.Spending;\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 reports a file with only regular using directives in a Domain folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 reports a file with only regular using directives in a Domain folder")]
    public Task ReportsAFileWithOnlyRegularUsingsInADomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "{|LS3011:|}using System;\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 accepts an assembly-attribute-only file in a Domain folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 accepts an assembly-attribute-only file in a Domain folder")]
    public Task AcceptsAnAssemblyAttributeOnlyFileInADomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "[assembly: System.Reflection.AssemblyVersion(\"1.0.0\")]\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 accepts a global-using-only file and a GlobalUsings file in a Domain folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 accepts a global-using-only file in a Domain folder")]
    public Task AcceptsAGlobalUsingOnlyFileInADomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expense.cs",
                    "global using System;\n"),
                ("Claimwick.Spending/Domain/GlobalUsings.cs",
                    "global using System.Threading.Tasks;\n"),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 reports an assembly-attribute file that also declares a namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 reports an assembly-attribute file that also declares a namespace")]
    public Task ReportsAnAssemblyAttributeFileWithANamespaceDeclaration() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "{|LS3011:|}[assembly: System.Reflection.AssemblyVersion(\"1.0.0\")]\nnamespace Claimwick.Spending;\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 reports an assembly-attribute file that also carries a top-level statement.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 reports an assembly-attribute file that also carries a top-level statement")]
    public Task ReportsAnAssemblyAttributeFileWithATopLevelStatement() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "{|LS3011:|}[assembly: System.Reflection.AssemblyVersion(\"1.0.0\")]\nSystem.Console.WriteLine(\"ready\");\n")],
            assemblyName: "Claimwick.Spending",
            outputKind: Microsoft.CodeAnalysis.OutputKind.ConsoleApplication);

    /// <summary>LS3011 reports a global-using file that also declares a namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 reports a global-using file that also declares a namespace")]
    public Task ReportsAGlobalUsingFileWithANamespaceDeclaration() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "{|LS3011:|}global using System;\nnamespace Claimwick.Spending;\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 reports a global-using file that also carries a top-level statement.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 reports a global-using file that also carries a top-level statement")]
    public Task ReportsAGlobalUsingFileWithATopLevelStatement() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "{|LS3011:|}global using System;\nSystem.Console.WriteLine(\"ready\");\n")],
            assemblyName: "Claimwick.Spending",
            outputKind: Microsoft.CodeAnalysis.OutputKind.ConsoleApplication);

    /// <summary>LS3011 accepts a delegate-only file in a Domain folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 accepts a delegate-only file in a Domain folder")]
    public Task AcceptsADelegateOnlyFileInADomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "namespace Claimwick.Spending;\n\ninternal delegate void ExpenseRecorded(int expenseId);\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 accepts a comment-only generated sync file in a Domain folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 accepts a comment-only generated sync file in a Domain folder")]
    public Task AcceptsACommentOnlyGeneratedSyncFileInADomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.generated.cs",
                "// <auto-generated/>\nnamespace Claimwick.Spending;\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 reports a comment-only file in a test folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 reports a comment-only file in a test folder")]
    public Task ReportsACommentOnlyFileInATestFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending.Tests/Expenses/ExpenseTests.cs",
                "{|LS3011:|}// The expense scenario lands here.\nnamespace Claimwick.Spending.Tests;\n")],
            assemblyName: "Claimwick.Spending.Tests");

    /// <summary>LS3011 stays silent on a linked file outside the project root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 stays silent on a linked file outside the project root")]
    public Task StaysSilentForACommentOnlyLinkedFileOutsideTheProjectRoot() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("/shared/Helpers/Expense.cs",
                "// The expense record lands here.\nnamespace Claimwick.Spending;\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS5015 alone reports a comment-only file in a lowercase domain folder, which resolves to no layer.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS5015 alone reports a comment-only file in a lowercase domain folder")]
    public Task ReportsOnlyLS5015ForACommentOnlyFileInALowercaseDomainFolder() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/domain/Expense.cs",
                "{|LS5015:|}// The expense record lands here.\nnamespace Claimwick.Spending;\n")],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 stays silent on a Domain husk when Implementation follows the project's own practice.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 stays silent on a Domain husk with an own implementation")]
    public Task StaysSilentForADomainHuskWithAnOwnImplementation() =>
        Verify.AnalyzerWithRecordsAsync<UnclassifiedCodeFileAnalyzer>(
            [("Claimwick.Spending/Domain/Expense.cs",
                "// The expense record lands here.\nnamespace Claimwick.Spending;\n")],
            [("Claimwick/.litespec/project.yaml", OwnImplementationProject)],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS3011 accepts a file whose only declarations sit inside #if DEBUG, while a plain comment-only husk beside it still reports.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</proves>
    [Fact(DisplayName = "LS3011 accepts a file whose declarations sit inside #if DEBUG")]
    public Task AcceptsAFileWhoseDeclarationsSitInsideIfDebug() =>
        Verify.AnalyzerAsync<UnclassifiedCodeFileAnalyzer>(
            [
                ("Claimwick.Spending/Domain/ExpenseDebugOnly.cs",
                    "#if DEBUG\nnamespace Claimwick.Spending;\n\ninternal sealed class ExpenseDebugOnly\n{\n}\n#endif\n"),
                ("Claimwick.Spending/Domain/ExpenseHusk.cs",
                    "{|LS3011:|}// The expense record lands here.\nnamespace Claimwick.Spending;\n"),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>Builds analyzer options from an optional project file text and build properties.</summary>
    /// <param name="projectYaml">The project file text, or null for none.</param>
    /// <param name="build">The build properties, or null for none.</param>
    /// <returns>The analyzer options.</returns>
    private static AnalyzerOptions OptionsFor(string? projectYaml, IReadOnlyDictionary<string, string>? build = null)
    {
        var additional = projectYaml is null
            ? ImmutableArray<AdditionalText>.Empty
            : ImmutableArray.Create<AdditionalText>(new TestAdditionalText("Claimwick/.litespec/project.yaml", projectYaml));

        return new AnalyzerOptions(
            additional,
            new BuildOptionsProvider(build ?? new Dictionary<string, string>()));
    }

    /// <summary>Builds the code map for one compilation holding one file.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <param name="path">The source file path.</param>
    /// <param name="options">The analyzer options, or null for none.</param>
    /// <returns>The code map.</returns>
    private static CodeMap MapFor(string assemblyName, string path, AnalyzerOptions? options = null)
    {
        var tree = CSharpSyntaxTree.ParseText(SourceText.From("namespace Fixture;\n", Encoding.UTF8), path: path, cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create(assemblyName, [tree]);

        return CodeMap.For(compilation, options ?? new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty));
    }

    /// <summary>Supplies the build properties a test sets; a property the test leaves out is absent.</summary>
    private sealed class BuildOptionsProvider : AnalyzerConfigOptionsProvider
    {
        /// <summary>Initializes a new instance of the <see cref="BuildOptionsProvider"/> class.</summary>
        /// <param name="values">The build properties.</param>
        public BuildOptionsProvider(IReadOnlyDictionary<string, string> values)
        {
            GlobalOptions = new BuildOptions(values);
        }

        /// <inheritdoc />
        public override AnalyzerConfigOptions GlobalOptions { get; }

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        /// <inheritdoc />
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

        /// <summary>Reads build properties by key.</summary>
        private sealed class BuildOptions : AnalyzerConfigOptions
        {
            /// <summary>Holds the build properties the test sets.</summary>
            private readonly IReadOnlyDictionary<string, string> values;

            /// <summary>Initializes a new instance of the <see cref="BuildOptions"/> class.</summary>
            /// <param name="values">The build properties.</param>
            public BuildOptions(IReadOnlyDictionary<string, string> values)
            {
                this.values = values;
            }

            /// <inheritdoc />
            public override bool TryGetValue(string key, out string value)
            {
                if (values.TryGetValue(key, out var found))
                {
                    value = found;
                    return true;
                }

                value = string.Empty;
                return false;
            }
        }
    }

    /// <summary>An additional file by path and text, for the project file.</summary>
    private sealed class TestAdditionalText : AdditionalText
    {
        /// <summary>Holds the file text.</summary>
        private readonly SourceText text;

        /// <summary>Initializes a new instance of the <see cref="TestAdditionalText"/> class.</summary>
        /// <param name="path">The file path, as the host reports it.</param>
        /// <param name="source">The file text.</param>
        public TestAdditionalText(string path, string source)
        {
            Path = path;
            text = SourceText.From(source, Encoding.UTF8);
        }

        /// <inheritdoc />
        public override string Path { get; }

        /// <inheritdoc />
        public override SourceText? GetText(CancellationToken cancellationToken = default) => text;
    }
}
