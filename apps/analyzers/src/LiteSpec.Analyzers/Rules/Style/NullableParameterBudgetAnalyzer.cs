using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Style;

/// <summary>LS3007: a method or constructor takes at most 2 nullable parameters.</summary>
/// <follows>litespec/packs/dotnet/naming#keep-implementation-style-consistent</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullableParameterBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>The maximum nullable parameters a method or constructor takes.</summary>
    private const int MaxNullableParameters = 2;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS3007);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test && layer != ArchitectureLayer.Unknown;

    /// <summary>
    ///     Registers the analysis actions for the nullable parameter budget analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
    }

    /// <summary>Analyzes the method.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var method = (IMethodSymbol)context.Symbol;
        if (method.MethodKind != MethodKind.Ordinary && method.MethodKind != MethodKind.Constructor)
        {
            return;
        }

        if (method.IsImplicitlyDeclared || method.DeclaringSyntaxReferences.Length == 0)
        {
            return;
        }

        if (CodeMap.IsWireType(method.DeclaringSyntaxReferences[0].SyntaxTree.FilePath))
        {
            return;
        }

        if (method.IsStatic
            && method.Name.Equals("ForSystem", StringComparison.Ordinal)
            && (method.ContainingType.Name.EndsWith("Command", StringComparison.Ordinal)
                || method.ContainingType.Name.EndsWith("CommandDispatch", StringComparison.Ordinal)))
        {
            return;
        }

        // A record primary constructor arrives as a constructor symbol declared by the
        // record declaration, so it counts like any other constructor.
        var count = CountNullableParameters(method);
        if (count <= MaxNullableParameters)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS3007, method.Locations[0], DisplayName(method), count));
    }

    /// <summary>Returns the display name.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The display name as text.</returns>
    private static string DisplayName(IMethodSymbol method) =>
        method.MethodKind == MethodKind.Constructor ? method.ContainingType.Name : method.Name;

    /// <summary>Counts the nullable parameters.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The nullable parameters.</returns>
    private static int CountNullableParameters(IMethodSymbol method)
    {
        var count = 0;
        foreach (var parameter in method.Parameters)
        {
            if (IsNullable(parameter))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Returns true when the parameter is nullable; otherwise false.</summary>
    /// <param name="parameter">The parameter under inspection.</param>
    /// <returns>True when the parameter is nullable; otherwise false.</returns>
    private static bool IsNullable(IParameterSymbol parameter)
    {
        if (parameter.NullableAnnotation == NullableAnnotation.Annotated)
        {
            return true;
        }

        return parameter.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
    }
}
