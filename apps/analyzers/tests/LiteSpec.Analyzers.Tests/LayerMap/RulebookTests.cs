using System.Collections.Immutable;
using System.Text;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.LayerMap;

/// <summary>Proves a rulebook model file reads as Domain and a variant set file reads as RulebookSet.</summary>
public sealed class RulebookTests
{
    /// <summary>A file in a rulebook model project reads as Domain and sits in no module.</summary>
    /// <proves>litespec/core/rulebooks#read-each-rulebook-through-its-model</proves>
    [Fact]
    public void ModelFileReadsAsDomain()
    {
        const string path = "src/Rulebooks/Claimwick.Travel/Rates/TravelRates.cs";
        var map = MapFor("Claimwick.Travel", path);

        Assert.True(Rulebooks.IsModelFile(path));
        Assert.False(Rulebooks.IsSetFile(path));
        Assert.Equal(ArchitectureLayer.Domain, map.LayerOf(path));
        Assert.Null(map.ModuleOf(path));
    }

    /// <summary>A file in a variant set project reads as the RulebookSet layer and sits in no module.</summary>
    /// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
    [Fact]
    public void SetFileReadsAsTheRulebookSetLayer()
    {
        const string path = "src/Rulebooks/Claimwick.Travel.France/Rates/FranceRates.cs";
        var map = MapFor("Claimwick.Travel.France", path);

        Assert.True(Rulebooks.IsSetFile(path));
        Assert.False(Rulebooks.IsModelFile(path));
        Assert.Equal(ArchitectureLayer.RulebookSet, map.LayerOf(path));
        Assert.Null(map.ModuleOf(path));
    }

    /// <summary>A module file is no rulebooks file and keeps its folder layer.</summary>
    /// <proves>litespec/core/rulebooks#read-each-rulebook-through-its-model</proves>
    [Fact]
    public void ModuleFileIsNoRulebookFile()
    {
        const string path = "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs";
        var map = MapFor("Claimwick.Spending", path);

        Assert.False(Rulebooks.IsModelFile(path));
        Assert.False(Rulebooks.IsSetFile(path));
        Assert.Null(Rulebooks.ProjectOf(path));
        Assert.Equal(ArchitectureLayer.Application, map.LayerOf(path));
    }

    /// <summary>A model name holds a product and an area, a set name adds a variant, and a Contracts name is no set.</summary>
    /// <proves>litespec/core/rulebooks#read-each-rulebook-through-its-model</proves>
    [Fact]
    public void ProjectNamesDecideModelAndSet()
    {
        Assert.True(Rulebooks.IsModelProject("Claimwick.Travel"));
        Assert.False(Rulebooks.IsSetProject("Claimwick.Travel"));
        Assert.True(Rulebooks.IsSetProject("Claimwick.Travel.France"));
        Assert.False(Rulebooks.IsModelProject("Claimwick.Travel.France"));
        Assert.False(Rulebooks.IsSetProject("Claimwick.Spending.Contracts"));
        Assert.Equal("Claimwick.Travel", Rulebooks.ProjectOf("src/Rulebooks/Claimwick.Travel/Rates/TravelRates.cs"));
    }

    /// <summary>A compilation is a model when its assembly names its Rulebooks project, and a set when it also references its model.</summary>
    /// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
    [Fact]
    public void CompilationNamesDecideModelAndSet()
    {
        var model = CompilationFor("Claimwick.Travel", "src/Rulebooks/Claimwick.Travel/Rates/TravelRates.cs");
        var set = CompilationFor(
            "Claimwick.Travel.France",
            "src/Rulebooks/Claimwick.Travel.France/Rates/FranceRates.cs",
            model.ToMetadataReference());
        var module = CompilationFor("Claimwick.Spending", "Claimwick.Spending/Application/SubmitExpense/SubmitExpenseCommandHandler.cs");

        Assert.True(Rulebooks.IsModelCompilation(model));
        Assert.False(Rulebooks.IsSetCompilation(model));
        Assert.True(Rulebooks.IsSetCompilation(set));
        Assert.False(Rulebooks.IsModelCompilation(set));
        Assert.False(Rulebooks.IsModelCompilation(module));
        Assert.False(Rulebooks.IsSetCompilation(module));
    }

    /// <summary>A set-named compilation under Rulebooks that references no model is no set.</summary>
    /// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
    [Fact]
    public void SetCompilationWithoutAModelReferenceIsNoSet()
    {
        var set = CompilationFor("Claimwick.Travel.France", "src/Rulebooks/Claimwick.Travel.France/Rates/FranceRates.cs");

        Assert.False(Rulebooks.IsSetCompilation(set));
    }

    /// <summary>Builds the code map for one compilation holding one file.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <param name="path">The source file path.</param>
    /// <returns>The code map.</returns>
    static CodeMap MapFor(string assemblyName, string path) =>
        CodeMap.For(CompilationFor(assemblyName, path), new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty));

    /// <summary>Builds the compilation holding one file.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <param name="path">The source file path.</param>
    /// <param name="references">The metadata references the compilation reads.</param>
    /// <returns>The compilation.</returns>
    static Compilation CompilationFor(string assemblyName, string path, params MetadataReference[] references)
    {
        var tree = CSharpSyntaxTree.ParseText(SourceText.From("namespace Fixture;\n", Encoding.UTF8), path: path);
        return CSharpCompilation.Create(assemblyName, [tree], references);
    }
}
