using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2098: forbids file-scoped types smuggled inside Application or Domain source files.</summary>
/// <follows>litespec/packs/dotnet/naming#match-c-files-and-primary-types</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FileScopedTypeSmugglingAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2098);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer is ArchitectureLayer.Application or ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxTreeAction(c => Analyze(c, scope));
    }

    /// <summary>Flags every file-scoped type declaration in a non-generated Application or Domain file.</summary>
    /// <param name="context">The syntax-tree analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void Analyze(SyntaxTreeAnalysisContext context, FileScope scope)
    {
        var tree = context.Tree;
        var path = tree.FilePath ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
            || !scope.AppliesTo(tree))
        {
            return;
        }

        var root = tree.GetRoot(context.CancellationToken);
        var fileName = string.IsNullOrWhiteSpace(path) ? "<source>" : Path.GetFileName(path);

        foreach (var type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        {
            if (type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.FileKeyword)))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2098,
                    type.Identifier.GetLocation(),
                    type.Identifier.ValueText,
                    fileName));
            }
        }
    }
}
