using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Style;

/// <summary>LS3008: a method or constructor takes fewer than 2 boolean parameters.</summary>
/// <follows>litespec/packs/dotnet/naming#keep-implementation-style-consistent</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BooleanTrapParameterAnalyzer : LayerAnalyzer
{
    /// <summary>The maximum boolean parameters a method or constructor takes before the flags trap.</summary>
    private const int MaxBooleanParameters = 1;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS3008);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test && layer != ArchitectureLayer.Unknown;

    /// <summary>
    ///     Registers the analysis actions for the boolean trap parameter analyzer rule with the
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

        var count = CountBooleanParameters(method);
        if (count <= MaxBooleanParameters)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS3008, method.Locations[0], DisplayName(method), count));
    }

    /// <summary>Returns the display name.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The display name as text.</returns>
    private static string DisplayName(IMethodSymbol method) =>
        method.MethodKind == MethodKind.Constructor ? method.ContainingType.Name : method.Name;

    /// <summary>Counts the boolean parameters.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The boolean parameters.</returns>
    private static int CountBooleanParameters(IMethodSymbol method)
    {
        var count = 0;
        foreach (var parameter in method.Parameters)
        {
            if (IsBoolean(parameter.Type))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Returns true when the type is boolean; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is boolean; otherwise false.</returns>
    private static bool IsBoolean(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_Boolean)
        {
            return true;
        }

        return type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && type is INamedTypeSymbol named
            && named.TypeArguments.Length == 1
            && named.TypeArguments[0].SpecialType == SpecialType.System_Boolean;
    }
}
