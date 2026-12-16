using System;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.LayerMap;

/// <summary>
///     Whether a rule applies to one file: the rule's layer predicate over the
///     file's layer. Built once per compilation; every analysis action gates through it.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
internal sealed class FileScope
{
    /// <summary>Initializes a new instance of the <see cref="FileScope"/> class.</summary>
    /// <param name="assemblyName">The assembly name that names the module or modules project.</param>
    /// <param name="applies">The rule's layer predicate.</param>
    /// <param name="declaredLayer">The declared LiteSpecLayer build property, or null when the build sets none.</param>
    /// <param name="claims">The record layers the project claims.</param>
    private FileScope(string assemblyName, Func<ArchitectureLayer, bool> applies, string? declaredLayer, LayerClaims claims)
    {
        AssemblyName = assemblyName;
        Applies = applies;
        DeclaredLayer = declaredLayer;
        Claims = claims;
    }

    /// <summary>Gets the assembly name that names the module or modules project.</summary>
    public string AssemblyName { get; }

    /// <summary>Gets the rule's layer predicate.</summary>
    private Func<ArchitectureLayer, bool> Applies { get; }

    /// <summary>Gets the declared LiteSpecLayer build property, or null when the build sets none.</summary>
    private string? DeclaredLayer { get; }

    /// <summary>Gets the record layers the project claims.</summary>
    private LayerClaims Claims { get; }

    /// <summary>Builds the scope for one compilation and one rule.</summary>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="options">The analyzer options carrying the additional files.</param>
    /// <param name="applies">The rule's layer predicate.</param>
    /// <returns>The scope.</returns>
    public static FileScope For(Compilation compilation, AnalyzerOptions options, Func<ArchitectureLayer, bool> applies) =>
        new(
            compilation.AssemblyName ?? string.Empty,
            applies,
            ClaimGate.DeclaredLayer(options.AnalyzerConfigOptionsProvider),
            ClaimGate.Declared(options));

    /// <summary>Returns true when the rule applies to the tree's file; otherwise false.</summary>
    /// <param name="tree">The syntax tree, or null when the element has none.</param>
    /// <returns>True when the rule applies to the tree's file; otherwise false.</returns>
    public bool AppliesTo(SyntaxTree? tree) => Applies(LayerOf(tree));

    /// <summary>Returns true when the rule applies to any source file declaring the symbol, so every part of a partial type counts; otherwise false.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>True when any declaring file of the symbol sits in a layer the rule applies to; otherwise false.</returns>
    public bool AppliesTo(ISymbol symbol)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (Applies(LayerOf(reference.SyntaxTree)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the layer of the tree's file, classified by the shared file classification.</summary>
    /// <param name="tree">The syntax tree, or null when the element has none.</param>
    /// <returns>The layer.</returns>
    public ArchitectureLayer LayerOf(SyntaxTree? tree) =>
        CodeMap.Classify(tree?.FilePath, AssemblyName, DeclaredLayer, Claims);

    /// <summary>Returns the layer of the symbol's first source file, or None when it has none.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The layer.</returns>
    public ArchitectureLayer LayerOf(ISymbol symbol)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            return LayerOf(reference.SyntaxTree);
        }

        return ArchitectureLayer.None;
    }
}
