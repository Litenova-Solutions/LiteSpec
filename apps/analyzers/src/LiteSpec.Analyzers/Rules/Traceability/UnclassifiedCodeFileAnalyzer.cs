using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Rules.Traceability;

/// <summary>
///     LS5015: a non-generated C# file inside a claimed source or test root resolves to no
///     architecture layer, so every layer rule would silently skip it. The file fails loud
///     instead: when Implementation or Proof follows LiteSpec's practice, the file reports
///     an error at its first character. A declared <c>LiteSpecLayer</c> value no known layer
///     names reports the same way, so an unknown declared layer fails the build instead of
///     resolving to no layer.
/// </summary>
/// <follows>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</follows>
/// <follows>litespec/core/scope#claim-the-record-layers-the-project-uses</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnclassifiedCodeFileAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS5015);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer is ArchitectureLayer.Unknown or ArchitectureLayer.None;

    /// <summary>Registers the analysis actions for the unclassified code file rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var claims = ClaimGate.Declared(context.Options);
        var unknownDeclaredLayer = ClaimGate.HasUnknownDeclaredLayer(context.Options.AnalyzerConfigOptionsProvider);
        context.RegisterSyntaxTreeAction(tree => Analyze(tree, scope, claims, unknownDeclaredLayer));
    }

    /// <summary>Reports a file inside a claimed root that resolves to no architecture layer.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="claims">The record layers the project claims.</param>
    /// <param name="unknownDeclaredLayer">Whether the declared LiteSpecLayer value names no known layer.</param>
    private static void Analyze(SyntaxTreeAnalysisContext context, FileScope scope, LayerClaims claims, bool unknownDeclaredLayer)
    {
        var path = context.Tree.FilePath;
        if (string.IsNullOrEmpty(path) || FileClassification.IsExemptGeneratedOrRootFile(path))
        {
            return;
        }

        var layer = scope.LayerOf(context.Tree);
        var unclassified = unknownDeclaredLayer
            || layer == ArchitectureLayer.Unknown
            || (layer == ArchitectureLayer.None && ClaimsCoverFile(claims, path, scope.AssemblyName));
        if (!unclassified)
        {
            return;
        }

        var location = Location.Create(context.Tree, new TextSpan(0, 0));
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS5015, location, path, scope.AssemblyName));
    }

    /// <summary>Returns true when the claim covers the file's kind with LiteSpec's practice; otherwise false.</summary>
    /// <param name="claims">The record layers the project claims.</param>
    /// <param name="path">The file path as the host reports it.</param>
    /// <param name="assemblyName">The assembly name that names the application project.</param>
    /// <returns>True when a test file's Proof claim or a source file's Implementation claim follows LiteSpec's practice and a claimed root holds the file; otherwise false.</returns>
    private static bool ClaimsCoverFile(LayerClaims claims, string path, string assemblyName)
    {
        if (CodeMap.IsInClaimedRoot(path, assemblyName, claims))
        {
            return true;
        }

        var layer = CodeMap.IsTestFile(path, assemblyName) ? RecordLayer.Proof : RecordLayer.Implementation;
        if (!claims.Covers(layer, trace: false))
        {
            return false;
        }

        foreach (var segment in path.Split('/', '\\'))
        {
            if (segment.Equals("src", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Hosts", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("Modules", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
