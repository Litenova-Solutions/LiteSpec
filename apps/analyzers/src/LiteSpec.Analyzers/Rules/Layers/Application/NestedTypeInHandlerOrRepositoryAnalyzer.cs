using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2099: forbids nested type declarations inside handler classes or repository interfaces.</summary>
/// <follows>litespec/packs/dotnet/naming#match-c-files-and-primary-types</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NestedTypeInHandlerOrRepositoryAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2099);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer is ArchitectureLayer.Application or ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxTreeAction(c => Analyze(c, scope));
    }

    /// <summary>Flags any nested type declared inside a handler class or repository interface.</summary>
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
        foreach (var parent in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            var name = parent.Identifier.ValueText;
            var isHandler = parent is ClassDeclarationSyntax && name.EndsWith("Handler", StringComparison.Ordinal);
            var isRepository = parent is InterfaceDeclarationSyntax && name.EndsWith("Repository", StringComparison.Ordinal);

            if (!isHandler && !isRepository)
            {
                continue;
            }

            foreach (var nested in parent.Members.OfType<BaseTypeDeclarationSyntax>())
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2099,
                    nested.Identifier.GetLocation(),
                    name,
                    nested.Identifier.ValueText));
            }
        }
    }
}
