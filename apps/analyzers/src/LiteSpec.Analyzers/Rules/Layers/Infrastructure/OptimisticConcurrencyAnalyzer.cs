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

/// <summary>LS2066: every stored aggregate configuration enables optimistic concurrency through Marten UseOptimisticConcurrency(true) or EF Core IsConcurrencyToken or IsRowVersion.</summary>
/// <follows>litespec/core/backend-persistence#version-every-stored-aggregate</follows>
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

        if (!IsStoredAggregateConfiguration(type))
        {
            return;
        }

        if (type.Locations.Length == 0 || !type.Locations[0].IsInSource)
        {
            return;
        }

        if (!ConfiguresOptimisticConcurrency(type, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2066, type.Locations[0], type.Name, AggregateNameOf(type)));
        }
    }

    /// <summary>Returns true when the type is a stored aggregate configuration: its name ends in Configuration, or it implements IEntityTypeConfiguration; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type configures stored aggregate persistence.</returns>
    private static bool IsStoredAggregateConfiguration(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("Configuration", StringComparison.Ordinal) && type.Name.Length > "Configuration".Length)
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IEntityTypeConfiguration", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the aggregate a configuration names: the entity type argument when it implements IEntityTypeConfiguration, otherwise its class name without the configuration suffix.</summary>
    /// <param name="type">The configuration type under inspection.</param>
    /// <returns>The aggregate name the configuration stores.</returns>
    private static string AggregateNameOf(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IEntityTypeConfiguration", StringComparison.Ordinal) && contract.TypeArguments.Length == 1)
            {
                return contract.TypeArguments[0].Name;
            }
        }

        foreach (var suffix in new[] { "StoreConfiguration", "ModelConfiguration", "Configuration" })
        {
            if (type.Name.EndsWith(suffix, StringComparison.Ordinal) && type.Name.Length > suffix.Length)
            {
                return type.Name.Substring(0, type.Name.Length - suffix.Length);
            }
        }

        return type.Name;
    }

    /// <summary>Returns true when any declaration of the type calls UseOptimisticConcurrency with true or no argument, IsConcurrencyToken, or IsRowVersion; otherwise false.</summary>
    /// <param name="type">The configuration type under inspection.</param>
    /// <param name="cancellationToken">The cancellation token the analysis honors.</param>
    /// <returns>True when the configuration enables optimistic concurrency.</returns>
    private static bool ConfiguresOptimisticConcurrency(INamedTypeSymbol type, System.Threading.CancellationToken cancellationToken)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is not TypeDeclarationSyntax declaration)
            {
                continue;
            }

            foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (IsConcurrencyCall(invocation))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the invocation enables optimistic concurrency; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True for UseOptimisticConcurrency with no argument or the literal true, IsConcurrencyToken and IsRowVersion.</returns>
    private static bool IsConcurrencyCall(InvocationExpressionSyntax invocation)
    {
        var name = MemberNameOf(invocation);
        if (name.Equals("IsConcurrencyToken", StringComparison.Ordinal)
            || name.Equals("IsRowVersion", StringComparison.Ordinal))
        {
            return true;
        }

        if (!name.Equals("UseOptimisticConcurrency", StringComparison.Ordinal))
        {
            return false;
        }

        if (invocation.ArgumentList.Arguments.Count == 0)
        {
            return true;
        }

        var first = invocation.ArgumentList.Arguments[0].Expression;
        return first.IsKind(SyntaxKind.TrueLiteralExpression);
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
