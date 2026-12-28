using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1025: a scalar (payload-free) abstract closed-set record in Domain exposes a string Code property and a static FromCode or TryFromCode factory returning the closed-set type. Aggregate lifecycle states (IDomainState / *State) and polymorphic discriminated unions with case-specific payload fields are exempt.</summary>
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
            || !closedBases.Contains(type)
            || IsLifecycleState(type))
        {
            return;
        }

        if (!HasStringCode(type) || !HasCodeFactory(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1025, type.Locations[0], type.Name));
        }
    }

    /// <summary>Returns true when the abstract record models an aggregate lifecycle state; otherwise false.</summary>
    /// <param name="type">The abstract record base under inspection.</param>
    /// <returns>True when the type implements IDomainState or ends in State; otherwise false.</returns>
    private static bool IsLifecycleState(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("State", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IDomainState", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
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

    /// <summary>Returns the abstract record bases that have sealed payload-free cases (excluding polymorphic discriminated unions where a derived case carries case-specific state).</summary>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>The scalar closed-set abstract record bases in the compilation.</returns>
    private static HashSet<INamedTypeSymbol> BuildClosedBases(Compilation compilation)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTypes(compilation.Assembly.GlobalNamespace, types);

        var bases = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var polymorphicBases = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var type in types)
        {
            if (type.TypeKind != TypeKind.Class || !type.IsRecord || type.IsAbstract || !type.IsSealed)
            {
                continue;
            }

            var carriesPayload = HasCasePayloadProperties(type);
            for (var ancestor = type.BaseType; ancestor is not null; ancestor = ancestor.BaseType)
            {
                if (ancestor is INamedTypeSymbol baseType
                    && baseType.TypeKind == TypeKind.Class
                    && baseType.IsRecord
                    && baseType.IsAbstract)
                {
                    bases.Add(baseType);
                    if (carriesPayload)
                    {
                        polymorphicBases.Add(baseType);
                    }
                }
            }
        }

        bases.ExceptWith(polymorphicBases);
        return bases;
    }

    /// <summary>Returns true when a sealed union case declares instance payload properties beyond overrides of base contract properties (such as Code, RatePercent, or RequiresStatutoryNote); otherwise false.</summary>
    /// <param name="caseType">The sealed derived record case.</param>
    /// <returns>True when the case introduces its own case-specific data property; otherwise false.</returns>
    private static bool HasCasePayloadProperties(INamedTypeSymbol caseType)
    {
        foreach (var member in caseType.GetMembers())
        {
            if (member is IPropertySymbol property
                && !property.IsStatic
                && !property.IsImplicitlyDeclared
                && !property.IsOverride
                && !property.Name.Equals("EqualityContract", StringComparison.Ordinal)
                && !property.Name.Equals("Code", StringComparison.Ordinal)
                && property.SetMethod is not null)
            {
                return true;
            }

            if (member is IPropertySymbol getOnly
                && !getOnly.IsStatic
                && !getOnly.IsImplicitlyDeclared
                && !getOnly.IsOverride
                && !getOnly.Name.Equals("EqualityContract", StringComparison.Ordinal)
                && !getOnly.Name.Equals("Code", StringComparison.Ordinal))
            {
                // Auto-properties (with compiler backing field) on a case record carry per-case state.
                foreach (var field in caseType.GetMembers())
                {
                    if (field is IFieldSymbol { IsImplicitlyDeclared: true } backing
                        && backing.AssociatedSymbol is IPropertySymbol associated
                        && SymbolEqualityComparer.Default.Equals(associated, getOnly))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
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
