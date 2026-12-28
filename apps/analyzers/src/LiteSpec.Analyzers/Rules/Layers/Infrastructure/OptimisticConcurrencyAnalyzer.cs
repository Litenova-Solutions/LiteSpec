using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2066: every stored aggregate LitePersist <c>IDocumentMap&lt;T&gt;</c> or <c>ITableMap&lt;T&gt;</c> preserves optimistic concurrency.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OptimisticConcurrencyAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2066);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Infrastructure;

    /// <summary>
    ///     Registers the analysis actions for the optimistic concurrency analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the type declaration.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.ContainingType is not null)
        {
            return;
        }

        if (!IsLitePersistAggregateMap(type, out var mappedAggregate))
        {
            return;
        }

        if (DisablesLitePersistConcurrency(type, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2066, type.Locations[0], type.Name, mappedAggregate));
        }
    }

    /// <summary>Returns true when the type implements LitePersist IDocumentMap&lt;T&gt; or ITableMap&lt;T&gt; for an aggregate; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="aggregateName">The mapped aggregate type name when matched.</param>
    /// <returns>True when the type is a LitePersist aggregate map; otherwise false.</returns>
    private static bool IsLitePersistAggregateMap(INamedTypeSymbol type, out string aggregateName)
    {
        aggregateName = type.Name;
        foreach (var contract in type.AllInterfaces)
        {
            if ((contract.Name.Equals("IDocumentMap", StringComparison.Ordinal)
                    || contract.Name.Equals("ITableMap", StringComparison.Ordinal))
                && contract.TypeArguments.Length == 1
                && !IsNonAggregateEntity(contract.TypeArguments[0]))
            {
                aggregateName = contract.TypeArguments[0].Name;
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a LitePersist map explicitly disables optimistic concurrency; otherwise false.</summary>
    /// <param name="type">The map type under inspection.</param>
    /// <param name="cancellationToken">The analysis cancellation token.</param>
    /// <returns>True when concurrency is explicitly disabled; otherwise false.</returns>
    private static bool DisablesLitePersistConcurrency(INamedTypeSymbol type, System.Threading.CancellationToken cancellationToken)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not TypeDeclarationSyntax declaration)
            {
                continue;
            }

            foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var name = MemberNameOf(invocation);
                if (name.Equals("WithoutConcurrency", StringComparison.Ordinal)
                    || name.Equals("DisableOptimisticConcurrency", StringComparison.Ordinal))
                {
                    return true;
                }

                if (name.Equals("UseOptimisticConcurrency", StringComparison.Ordinal)
                    && invocation.ArgumentList.Arguments.Count > 0
                    && invocation.ArgumentList.Arguments[0].Expression.IsKind(SyntaxKind.FalseLiteralExpression))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when a mapped type is a read projection or technical infrastructure row rather than a Domain aggregate; otherwise false.</summary>
    /// <param name="entityType">The mapped entity type argument.</param>
    /// <returns>True when the entity is not a stored aggregate.</returns>
    private static bool IsNonAggregateEntity(ITypeSymbol entityType)
    {
        if (entityType.Name.EndsWith("ReadModel", StringComparison.Ordinal)
            || entityType.Name.EndsWith("Record", StringComparison.Ordinal)
            || entityType.Name.EndsWith("Row", StringComparison.Ordinal)
            || entityType.Name.EndsWith("Projection", StringComparison.Ordinal))
        {
            return true;
        }

        var ns = entityType.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        foreach (var segment in ns.Split('.'))
        {
            if (segment.Equals("ReadModels", StringComparison.Ordinal)
                || segment.Equals("Infrastructure", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the simple name of the invoked member, or an empty string when the invocation has none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The invoked member name.</returns>
    private static string MemberNameOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };
}
