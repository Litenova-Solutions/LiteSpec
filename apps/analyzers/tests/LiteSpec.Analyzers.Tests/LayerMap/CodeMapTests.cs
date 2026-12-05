using System.Collections.Immutable;
using System.Text;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.LayerMap;

/// <summary>Proves a transport Mcp file reads as WebApi and maps to its module and use case, while Platform Mcp plumbing stays Infrastructure.</summary>
public sealed class CodeMapTests
{
    /// <summary>A transport Mcp file maps to the WebApi layer.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpFileMapsToTheWebApiLayer()
    {
        const string path = "Claimwick.Modules/Spending/Mcp/Expenses/ReimburseExpense/ReimburseExpenseTool.cs";
        var map = MapFor(
            "Claimwick.Modules",
            (path, "namespace Fixture;\n"),
            ("Claimwick.Modules/Spending/Domain/Expenses/Expense.cs", "namespace Fixture;\n"));

        Assert.True(CodeMap.IsMcp(path));
        Assert.False(CodeMap.IsMcp("Claimwick.Modules/Spending/WebApi/Expenses/ReimburseExpense/ReimburseExpenseEndpoint.cs"));
        Assert.Equal(ArchitectureLayer.WebApi, map.LayerOf(path));
    }

    /// <summary>A transport Mcp file under an aggregate maps to its module and shares its use case key with the WebApi sibling.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpFileMapsToItsModuleAndUseCase()
    {
        const string path = "Claimwick.Modules/Spending/Mcp/Expenses/ReimburseExpense/ReimburseExpenseTool.cs";
        var map = MapFor(
            "Claimwick.Modules",
            (path, "namespace Fixture;\n"),
            ("Claimwick.Modules/Spending/Domain/Expenses/Expense.cs", "namespace Fixture;\n"));

        Assert.Equal("Claimwick.Modules/Spending", map.ModuleOf(path));
        Assert.Equal("Claimwick.Modules/Spending/Expenses/ReimburseExpense", map.UseCaseOf(path));
    }

    /// <summary>A module holding only a transport Mcp folder still reads as a module, so the Mcp file maps to it.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpOnlyModuleStillReadsAsAModule()
    {
        const string path = "Claimwick.Modules/Spending/Mcp/ReimburseExpense/ReimburseExpenseTool.cs";
        var map = MapFor("Claimwick.Modules", (path, "namespace Fixture;\n"));

        Assert.Equal(ArchitectureLayer.WebApi, map.LayerOf(path));
        Assert.Equal("Claimwick.Modules/Spending", map.ModuleOf(path));
        Assert.Equal("Claimwick.Modules/Spending/ReimburseExpense", map.UseCaseOf(path));
    }

    /// <summary>A file directly in a module Mcp folder reads as WebApi and sits in no use case.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void FileDirectlyInMcpFolderSitsInNoUseCase()
    {
        const string path = "Claimwick.Modules/Spending/Mcp/SharedTool.cs";
        var map = MapFor(
            "Claimwick.Modules",
            (path, "namespace Fixture;\n"),
            ("Claimwick.Modules/Spending/Domain/Expenses/Expense.cs", "namespace Fixture;\n"));

        Assert.Equal(ArchitectureLayer.WebApi, map.LayerOf(path));
        Assert.Equal("Claimwick.Modules/Spending", map.ModuleOf(path));
        Assert.Null(map.UseCaseOf(path));
    }

    /// <summary>Shared Mcp plumbing in the Platform project reads as Infrastructure, not as a transport file.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void PlatformMcpFileStaysInfrastructure()
    {
        const string path = "Platform/Mcp/Shared/McpHosting.cs";
        var map = MapFor("Claimwick.Platform", (path, "namespace Fixture;\n"));

        Assert.True(CodeMap.IsMcp(path));
        Assert.Equal(ArchitectureLayer.Infrastructure, map.LayerOf(path));
        Assert.Null(map.ModuleOf(path));
    }

    /// <summary>An Mcp folder below a module's Infrastructure folder is Infrastructure plumbing, not a transport layer.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpFolderInsideInfrastructureStaysInfrastructure()
    {
        const string path = "Claimwick.Modules/Spending/Infrastructure/Pipeline/Mcp/McpAuthenticationMiddleware.cs";
        var map = MapFor(
            "Claimwick.Modules",
            (path, "namespace Fixture;\n"),
            ("Claimwick.Modules/Spending/Domain/Expenses/Expense.cs", "namespace Fixture;\n"));

        Assert.False(CodeMap.IsMcp(path));
        Assert.Equal(ArchitectureLayer.Infrastructure, map.LayerOf(path));
    }

    /// <summary>Builds the code map for one compilation holding the named files.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <param name="files">The source files, each with its path and text.</param>
    /// <returns>The code map.</returns>
    private static CodeMap MapFor(string assemblyName, params (string Path, string Source)[] files)
    {
        var trees = new List<SyntaxTree>();
        foreach (var file in files)
        {
            trees.Add(CSharpSyntaxTree.ParseText(SourceText.From(file.Source, Encoding.UTF8), path: file.Path));
        }

        var compilation = CSharpCompilation.Create(assemblyName, trees);

        return CodeMap.For(compilation, new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty));
    }
}
