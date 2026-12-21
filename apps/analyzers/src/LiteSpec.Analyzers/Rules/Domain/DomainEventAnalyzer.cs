using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1007: Domain raises each fact as a sealed immutable class implementing IDomainEvent. LS2031 owns the event suffix.</summary>
/// <follows>litespec/packs/dotnet/domain#raise-immutable-domain-facts</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainEventAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1007);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>Registers the analysis actions for the domain event analyzer rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one named type and reports it when it implements IDomainEvent but is not a sealed immutable class with an explicit constructor.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind == TypeKind.Interface || !ImplementsDomainEvent(type))
        {
            return;
        }

        if (IsImmutableSealedClass(type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1007, type.Locations[0], type.Name));
    }

    /// <summary>Returns true when the implements-domain-event condition holds; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the implements-domain-event condition holds; otherwise false.</returns>
    private static bool ImplementsDomainEvent(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IDomainEvent")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a sealed immutable class with an explicit constructor; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a sealed immutable class with an explicit constructor; otherwise false.</returns>
    private static bool IsImmutableSealedClass(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.IsRecord || !type.IsSealed)
        {
            return false;
        }

        if (HasPrimaryConstructor(type) || !HasExplicitConstructor(type))
        {
            return false;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol property
                    && property.SetMethod is not null
                    && !property.SetMethod.IsInitOnly)
                {
                    return false;
                }

                if (member is IFieldSymbol field
                    && !field.IsImplicitlyDeclared
                    && !field.IsReadOnly
                    && !field.IsConst)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Returns true when any declaration of the type carries a primary constructor parameter list; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type declares a primary constructor; otherwise false.</returns>
    private static bool HasPrimaryConstructor(INamedTypeSymbol type)
    {
        foreach (var syntaxReference in type.DeclaringSyntaxReferences)
        {
            if (syntaxReference.GetSyntax() is TypeDeclarationSyntax declaration
                && declaration.ParameterList is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declares at least one explicit instance constructor; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type declares an explicit instance constructor; otherwise false.</returns>
    private static bool HasExplicitConstructor(INamedTypeSymbol type)
    {
        foreach (var constructor in type.InstanceConstructors)
        {
            if (!constructor.IsImplicitlyDeclared)
            {
                return true;
            }
        }

        return false;
    }
}
