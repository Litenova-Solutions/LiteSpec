using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1025: an abstract closed-set record in Domain exposes a string Code property and a static FromCode or TryFromCode factory returning the closed-set type.</summary>
/// <follows>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ClosedSetContractAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1025);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the closed-set contract analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var closedBases = BuildClosedBases(context.Compilation);
        context.RegisterSymbolAction(symbol => Analyze(symbol, scope, closedBases), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one named type declared in Domain.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="closedBases">The abstract record bases a sealed case derives from.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, HashSet<INamedTypeSymbol> closedBases)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.DeclaringSyntaxReferences.Length == 0
            || type.TypeKind != TypeKind.Class
            || !type.IsRecord
            || !type.IsAbstract
            || !closedBases.Contains(type))
        {
            return;
        }

        if (!HasStringCode(type) || !HasCodeFactory(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1025, type.Locations[0], type.Name));
        }
    }

    /// <summary>Returns true when the type or an ancestor declares a string Code property; otherwise false.</summary>
    /// <param name="type">The abstract record base under inspection.</param>
    /// <returns>True when a Code property of type string is declared on the type or a base record; otherwise false.</returns>
    private static bool HasStringCode(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers("Code"))
            {
                if (member is IPropertySymbol property
                    && property.Type.SpecialType == SpecialType.System_String)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type or an ancestor declares a FromCode or TryFromCode factory; otherwise false.</summary>
    /// <param name="type">The abstract record base under inspection.</param>
    /// <returns>True when a static FromCode returning the declaring type, or a static TryFromCode returning bool with an out parameter of the declaring type, is declared on the type or a base record; otherwise false.</returns>
    private static bool HasCodeFactory(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is not IMethodSymbol factory || !factory.IsStatic || factory.IsImplicitlyDeclared)
                {
                    continue;
                }

                if (factory.Name.Equals("FromCode", StringComparison.Ordinal)
                    && SymbolEqualityComparer.Default.Equals(factory.ReturnType, current))
                {
                    return true;
                }

                if (factory.Name.Equals("TryFromCode", StringComparison.Ordinal)
                    && factory.ReturnType.SpecialType == SpecialType.System_Boolean)
                {
                    foreach (var parameter in factory.Parameters)
                    {
                        if (parameter.RefKind == RefKind.Out
                            && SymbolEqualityComparer.Default.Equals(parameter.Type, current))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns the abstract record bases that at least one sealed record case derives from.</summary>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>The abstract record bases with a sealed derived case in the compilation.</returns>
    private static HashSet<INamedTypeSymbol> BuildClosedBases(Compilation compilation)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTypes(compilation.Assembly.GlobalNamespace, types);

        var bases = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var type in types)
        {
            if (type.TypeKind != TypeKind.Class || !type.IsRecord || type.IsAbstract || !type.IsSealed)
            {
                continue;
            }

            for (var ancestor = type.BaseType; ancestor is not null; ancestor = ancestor.BaseType)
            {
                if (ancestor is INamedTypeSymbol baseType
                    && baseType.TypeKind == TypeKind.Class
                    && baseType.IsRecord
                    && baseType.IsAbstract)
                {
                    bases.Add(baseType);
                }
            }
        }

        return bases;
    }

    /// <summary>Collects the types of one namespace and its children.</summary>
    /// <param name="space">The namespace that contains the types under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectTypes(INamespaceSymbol space, List<INamedTypeSymbol> types)
    {
        foreach (var member in space.GetTypeMembers())
        {
            CollectType(member, types);
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectTypes(child, types);
        }
    }

    /// <summary>Collects one type and the types nested in it.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectType(INamedTypeSymbol type, List<INamedTypeSymbol> types)
    {
        types.Add(type);

        foreach (var nested in type.GetTypeMembers())
        {
            CollectType(nested, types);
        }
    }
}
