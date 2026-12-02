using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2044: Application and WebApi code injects the execution context instead of reading the ambient state.</summary>
/// <follows>litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AmbientExecutionContextAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2044);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.WebApi;

    /// <summary>
    ///     Registers the analysis actions for the ambient execution context analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => AnalyzeProperty(c, scope), OperationKind.PropertyReference);
    }

    /// <summary>Analyzes the property.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeProperty(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var reference = (IPropertyReferenceOperation)context.Operation;
        if (!IsAmbientRead(reference.Property))
        {
            return;
        }

        if (reference.Syntax is not null && IsInsideNameof(reference.Syntax))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2044, MemberLocation(reference.Syntax), reference.Syntax?.ToString() ?? reference.Property.Name));
    }

    /// <summary>Returns true when the property reads the ambient execution context; otherwise false.</summary>
    /// <param name="property">The property declaration under inspection.</param>
    /// <returns>True when the property is the Current read of AmbientExecutionContext; otherwise false.</returns>
    private static bool IsAmbientRead(IPropertySymbol property) =>
        property.Name == "Current"
        && property.ContainingType is { Name: "AmbientExecutionContext" };

    /// <summary>Returns true when the syntax is inside nameof; otherwise false.</summary>
    /// <param name="syntax">The syntax node under inspection.</param>
    /// <returns>True when the syntax is inside nameof; otherwise false.</returns>
    private static bool IsInsideNameof(SyntaxNode syntax)
    {
        for (var node = syntax.Parent; node is not null; node = node.Parent)
        {
            if (node is InvocationExpressionSyntax invocation
                && invocation.Expression is IdentifierNameSyntax name
                && name.Identifier.ValueText == "nameof")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the location.</summary>
    /// <param name="syntax">The syntax node under inspection, or null when the operation has none.</param>
    /// <returns>The location.</returns>
    private static Location MemberLocation(SyntaxNode? syntax) =>
        syntax is MemberAccessExpressionSyntax access ? access.Name.GetLocation() : syntax?.GetLocation() ?? Location.None;
}
