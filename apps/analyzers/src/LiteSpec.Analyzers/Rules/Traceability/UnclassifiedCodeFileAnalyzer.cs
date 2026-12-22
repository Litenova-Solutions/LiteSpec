using System;
using System.Collections.Immutable;
using System.IO;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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
///     LS3011: a non-generated C# file in a claimed layer declares zero types and is neither an
///     assembly-attribute-only nor a global-using-only file, so the comment-only husk reports an
///     error at its first character instead of surviving as a placeholder with no declaration.
///     This analyzer gates each diagnostic by its own rule number instead of inheriting the
///     single gate from <see cref="LayerAnalyzer"/>: LS5015 runs when Implementation or Proof
///     follows LiteSpec's practice, and LS3011 runs when Implementation follows LiteSpec's
///     practice, as every style rule does, so neither gate silences the other diagnostic.
/// </summary>
/// <follows>litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes</follows>
/// <follows>litespec/core/scope#claim-the-record-layers-the-project-uses</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnclassifiedCodeFileAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS5015, Descriptors.LS3011);

    /// <summary>Registers the analyzer with one claim gate per diagnostic it reports.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var claims = ClaimGate.Declared(start.Options);
            var runsUnclassified = claims.Covers(RecordLayer.Implementation, trace: false)
                || claims.Covers(RecordLayer.Proof, trace: false);
            var runsHusk = claims.Covers(RecordLayer.Implementation, trace: false);
            if (!runsUnclassified && !runsHusk)
            {
                return;
            }

            Register(start, claims, runsUnclassified, runsHusk);
        });
    }

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private static bool AppliesTo(ArchitectureLayer layer) =>
        layer is ArchitectureLayer.Unknown or ArchitectureLayer.None;

    /// <summary>Registers the analysis actions for the unclassified code file rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="claims">The record layers the project claims.</param>
    /// <param name="runsUnclassified">Whether the LS5015 claim gate passes for this compilation.</param>
    /// <param name="runsHusk">Whether the LS3011 claim gate passes for this compilation.</param>
    private static void Register(CompilationStartAnalysisContext context, LayerClaims claims, bool runsUnclassified, bool runsHusk)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var unknownDeclaredLayer = ClaimGate.HasUnknownDeclaredLayer(context.Options.AnalyzerConfigOptionsProvider);
        context.RegisterSyntaxTreeAction(tree => Analyze(tree, scope, claims, unknownDeclaredLayer, runsUnclassified, runsHusk));
    }

    /// <summary>Reports a file inside a claimed root that resolves to no architecture layer, and a husk file in a claimed layer that declares no types.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="claims">The record layers the project claims.</param>
    /// <param name="unknownDeclaredLayer">Whether the declared LiteSpecLayer value names no known layer.</param>
    /// <param name="runsUnclassified">Whether the LS5015 claim gate passes for this compilation.</param>
    /// <param name="runsHusk">Whether the LS3011 claim gate passes for this compilation.</param>
    private static void Analyze(SyntaxTreeAnalysisContext context, FileScope scope, LayerClaims claims, bool unknownDeclaredLayer, bool runsUnclassified, bool runsHusk)
    {
        var path = context.Tree.FilePath;
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        var layer = scope.LayerOf(context.Tree);

        if (runsUnclassified && !FileClassification.IsExemptGeneratedOrRootFile(path))
        {
            var unclassified = unknownDeclaredLayer
                || layer == ArchitectureLayer.Unknown
                || (layer == ArchitectureLayer.None && ClaimsCoverFile(claims, path, scope.AssemblyName));
            if (unclassified)
            {
                var location = Location.Create(context.Tree, new TextSpan(0, 0));
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS5015, location, path, scope.AssemblyName));
            }
        }

        if (runsHusk)
        {
            AnalyzeHusk(context, layer, path);
        }
    }

    /// <summary>Reports a non-generated husk file in a claimed layer that declares zero types.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <param name="path">The file path as the host reports it.</param>
    private static void AnalyzeHusk(SyntaxTreeAnalysisContext context, ArchitectureLayer layer, string path)
    {
        if (layer is ArchitectureLayer.None or ArchitectureLayer.Unknown
            || FileClassification.IsExemptGeneratedOrRootFile(path)
            || IsHuskExemptFileName(path))
        {
            return;
        }

        var root = (CompilationUnitSyntax)context.Tree.GetRoot(context.CancellationToken);
        if (HasTypeDeclaration(root) || IsAssemblyAttributeOnly(root) || IsGlobalUsingOnly(root) || HasDisabledCodeTrivia(root))
        {
            return;
        }

        var location = Location.Create(context.Tree, new TextSpan(0, 0));
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS3011, location, path));
    }

    /// <summary>Returns true when the file name names a conventional file that declares no types by design; otherwise false.</summary>
    /// <param name="path">The file path as the host reports it.</param>
    /// <returns>True for an AssemblyInfo or GlobalUsings file name; otherwise false.</returns>
    private static bool IsHuskExemptFileName(string path)
    {
        var fileName = Path.GetFileName(path);
        return fileName.Equals("AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("GlobalUsings.cs", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns true when the compilation unit declares any type; otherwise false.</summary>
    /// <param name="root">The compilation unit under inspection.</param>
    /// <returns>True when a type or delegate declaration stands anywhere in the file, nested included; otherwise false.</returns>
    private static bool HasTypeDeclaration(CompilationUnitSyntax root)
    {
        foreach (var node in root.DescendantNodes())
        {
            if (node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the compilation unit holds preprocessor-disabled code (such as a file wrapped in <c>#if DEBUG</c>).</summary>
    /// <param name="root">The compilation unit under inspection.</param>
    /// <returns>True when any <c>DisabledTextTrivia</c> stands in the tree; otherwise false.</returns>
    private static bool HasDisabledCodeTrivia(CompilationUnitSyntax root)
    {
        if (!root.ContainsDirectives)
        {
            return false;
        }

        foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
        {
            if (trivia.IsKind(SyntaxKind.DisabledTextTrivia))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when every compilation-unit attribute targets the assembly, at least one stands, and the file declares no member; otherwise false.</summary>
    /// <param name="root">The compilation unit under inspection.</param>
    /// <returns>True when the file carries assembly attributes only, with no namespace declaration or top-level statement; otherwise false.</returns>
    private static bool IsAssemblyAttributeOnly(CompilationUnitSyntax root)
    {
        if (root.AttributeLists.Count == 0 || root.Members.Count != 0 || root.Externs.Count != 0)
        {
            return false;
        }

        foreach (var list in root.AttributeLists)
        {
            if (list.Target is null
                || !list.Target.Identifier.ValueText.Equals("assembly", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when every using directive is global, at least one stands, and the file declares no member; otherwise false.</summary>
    /// <param name="root">The compilation unit under inspection.</param>
    /// <returns>True when the file carries global using directives only, with no namespace declaration or top-level statement; otherwise false.</returns>
    private static bool IsGlobalUsingOnly(CompilationUnitSyntax root)
    {
        if (root.Usings.Count == 0 || root.Members.Count != 0 || root.Externs.Count != 0)
        {
            return false;
        }

        foreach (var usingDirective in root.Usings)
        {
            if (!usingDirective.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword))
            {
                return false;
            }
        }

        return true;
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
