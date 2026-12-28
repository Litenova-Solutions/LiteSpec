using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Infrastructure;

/// <summary>LS2104: every module options class under Options/ is public sealed and declares a non-empty public const string SectionName.</summary>
/// <follows>litespec/packs/dotnet/config#bind-every-keyed-setting-in-one-options-class</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ModuleOptionsContractAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2104);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True for Infrastructure; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Infrastructure;

    /// <summary>Registers the analysis actions for the module options contract rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one top-level *Options type inside an Options/ folder.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null
            || type.IsImplicitlyDeclared
            || type.TypeKind != TypeKind.Class
            || !type.Name.EndsWith("Options", StringComparison.Ordinal)
            || !IsInModuleOptionsFolder(type)
            || type.Locations.Length == 0)
        {
            return;
        }

        if (type.DeclaredAccessibility != Accessibility.Public || !type.IsSealed)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2104,
                type.Locations[0],
                type.Name,
                "must be declared public sealed so the host can bind and validate it on startup"));
            return;
        }

        if (!HasValidSectionNameConstant(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2104,
                type.Locations[0],
                type.Name,
                "must declare a non-empty public const string SectionName field"));
        }
    }

    /// <summary>Returns true when any declaring file sits in a top-level Options/ folder (outside Infrastructure/Application); otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type sits in an Options/ folder; otherwise false.</returns>
    private static bool IsInModuleOptionsFolder(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath?.Replace('\\', '/') ?? string.Empty).Split('/');
            for (var index = 0; index + 1 < segments.Length; index++)
            {
                if (segments[index].Equals("Options", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declares a public const string SectionName with a non-whitespace value; otherwise false.</summary>
    /// <param name="type">The options class under inspection.</param>
    /// <returns>True when a valid SectionName constant is declared; otherwise false.</returns>
    private static bool HasValidSectionNameConstant(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers("SectionName"))
        {
            if (member is IFieldSymbol field
                && field.DeclaredAccessibility == Accessibility.Public
                && field.IsConst
                && field.Type.SpecialType == SpecialType.System_String
                && field.ConstantValue is string value
                && !string.IsNullOrWhiteSpace(value))
            {
                return true;
            }
        }

        return false;
    }
}
