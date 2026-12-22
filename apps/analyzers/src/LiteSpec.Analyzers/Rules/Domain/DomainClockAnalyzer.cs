using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS2080: Domain types never depend on clock ports or read system time directly.</summary>
/// <follows>litespec/core/backend-domain#pass-nondeterministic-values-into-domain</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
#pragma warning disable SA1600, SA1611, SA1615
public sealed class DomainClockAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2080);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
        context.RegisterSyntaxNodeAction(c => AnalyzeMemberAccess(c, scope), SyntaxKind.SimpleMemberAccessExpression);
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not IMethodSymbol method || !scope.AppliesTo(method))
        {
            return;
        }

        foreach (var parameter in method.Parameters)
        {
            var typeName = parameter.Type.Name;
            if (string.Equals(typeName, "TimeProvider", StringComparison.Ordinal)
                || string.Equals(typeName, "IHandledClock", StringComparison.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2080,
                    parameter.Locations[0],
                    method.ContainingType.Name + "." + method.Name,
                    typeName));
            }
        }
    }

    private static void AnalyzeMemberAccess(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var access = (MemberAccessExpressionSyntax)context.Node;
        var member = access.Name.Identifier.ValueText;
        if (member is not ("Now" or "UtcNow"))
        {
            return;
        }

        if (access.Expression is IdentifierNameSyntax id
            && id.Identifier.ValueText is "DateTime" or "DateTimeOffset")
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2080,
                access.GetLocation(),
                id.Identifier.ValueText,
                id.Identifier.ValueText + "." + member));
        }
    }
}
#pragma warning restore SA1600, SA1611, SA1615
