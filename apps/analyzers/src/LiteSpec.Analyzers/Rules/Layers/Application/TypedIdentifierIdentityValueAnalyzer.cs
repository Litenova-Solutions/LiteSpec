using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2037: a Marten or Npgsql queryable expression never reads the underlying value of the document's own typed identifier.</summary>
/// <follows>litespec/packs/dotnet/persistence#compare-typed-identifiers-by-their-underlying-values-in-queries</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypedIdentifierIdentityValueAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2037);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the typed identifier identity value analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => Analyze(c, scope), OperationKind.PropertyReference, OperationKind.FieldReference);
    }

    /// <summary>Analyzes the member access.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        var value = (IMemberReferenceOperation)context.Operation;
        if (!value.Member.Name.Equals("Value", StringComparison.Ordinal))
        {
            return;
        }

        if (value.Instance is not IMemberReferenceOperation identity
            || !identity.Member.Name.Equals("Id", StringComparison.Ordinal))
        {
            return;
        }

        if (identity.Type is not INamedTypeSymbol identifier || !MartenQuerySurface.IsTypedIdentifier(identifier))
        {
            return;
        }

        if (identity.Instance is not IParameterReferenceOperation parameter || !IsLambdaParameter(parameter))
        {
            return;
        }

        if (!MartenQuerySurface.InsideMartenQueryableExpression(value))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2037, MemberLocation(value), parameter.Parameter.Type.Name, identifier.Name));
    }

    /// <summary>Returns true when the parameter belongs to a lambda; otherwise false.</summary>
    /// <param name="parameter">The parameter reference the identity member hangs off.</param>
    /// <returns>True when the parameter is declared by an anonymous function; otherwise false.</returns>
    private static bool IsLambdaParameter(IParameterReferenceOperation parameter) =>
        parameter.Parameter.ContainingSymbol is IMethodSymbol method
        && method.MethodKind == MethodKind.AnonymousFunction;

    /// <summary>Returns the location.</summary>
    /// <param name="value">The member access operation whose Value name the check reports.</param>
    /// <returns>The location.</returns>
    private static Location MemberLocation(IMemberReferenceOperation value) =>
        value.Syntax is MemberAccessExpressionSyntax access
            ? access.Name.GetLocation()
            : value.Syntax.GetLocation();
}
