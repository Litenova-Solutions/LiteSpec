using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2108: forbids inline string literals and interpolated strings in LitePersist document and table map schema/column/index/constraint calls.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PersistenceMapConstantsAnalyzer : LayerAnalyzer
{
    /// <summary>LitePersist fluent mapping method names whose string arguments must be constants or static readonly fields.</summary>
    private static readonly ImmutableHashSet<string> SchemaMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ToTable",
        "Column",
        "GeneratedColumn",
        "Index",
        "UniqueIndex",
        "Unique",
        "PrimaryKey",
        "HasConstraintName");

    /// <summary>Persistence map interface simple names inspected by LS2108.</summary>
    private static readonly ImmutableHashSet<string> MapInterfaces = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "IDocumentMap",
        "ITableMap");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2108);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(
            c => AnalyzeInvocation(c, scope),
            SyntaxKind.InvocationExpression);
    }

    /// <summary>Inspects invocations inside methods of IDocumentMap or ITableMap classes for inline string literals.</summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var tree = context.Node.SyntaxTree;
        if (!scope.AppliesTo(tree))
        {
            return;
        }

        var path = tree.FilePath ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (context.ContainingSymbol is not IMethodSymbol method
            || method.ContainingType is not INamedTypeSymbol containingType
            || containingType.TypeKind != TypeKind.Class
            || containingType.IsAbstract
            || !IsPersistenceMap(containingType))
        {
            return;
        }

        var invocation = (InvocationExpressionSyntax)context.Node;
        var methodName = GetInvokedMethodName(invocation);
        if (methodName is null || !SchemaMethods.Contains(methodName))
        {
            return;
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is LiteralExpressionSyntax literal
                && literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2108,
                    literal.GetLocation(),
                    containingType.Name,
                    methodName,
                    literal.Token.ValueText));
            }
            else if (argument.Expression is InterpolatedStringExpressionSyntax interpolated)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2108,
                    interpolated.GetLocation(),
                    containingType.Name,
                    methodName,
                    interpolated.ToString()));
            }
        }
    }

    /// <summary>Returns the simple method name invoked by an invocation expression, or null when unavailable.</summary>
    /// <param name="invocation">The invocation expression.</param>
    /// <returns>The invoked method name, or null.</returns>
    private static string? GetInvokedMethodName(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => null,
        };

    /// <summary>Returns true when the type implements IDocumentMap&lt;T&gt; or ITableMap&lt;T&gt;.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True for a persistence map class.</returns>
    private static bool IsPersistenceMap(INamedTypeSymbol type)
    {
        foreach (var iface in type.AllInterfaces)
        {
            if (MapInterfaces.Contains(iface.OriginalDefinition.Name))
            {
                return true;
            }
        }

        return false;
    }
}
