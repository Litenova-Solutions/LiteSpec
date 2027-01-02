using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1030: Domain aggregates, entities, value objects, and states declare no nullable properties.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainNullablePropertyAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1030);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to Domain; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>Registers the property analysis action for nullable Domain properties.</summary>
    /// <param name="context">The compilation start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeProperty(c, scope), SymbolKind.Property);
    }

    /// <summary>Checks whether a property on a Domain model type is nullable.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    private static void AnalyzeProperty(SymbolAnalysisContext context, FileScope scope)
    {
        var property = (IPropertySymbol)context.Symbol;
        if (property.IsImplicitlyDeclared
            || property.IsOverride
            || property.IsStatic
            || property.IsIndexer
            || property.ExplicitInterfaceImplementations.Length > 0
            || !scope.AppliesTo(property))
        {
            return;
        }

        if (IsGeneratedFile(property))
        {
            return;
        }

        var owner = property.ContainingType;
        if (owner is null || !IsDomainModelType(owner))
        {
            return;
        }

        if (!IsNullableProperty(property))
        {
            return;
        }

        foreach (var location in property.Locations)
        {
            if (location.IsInSource)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1030,
                    location,
                    property.Name,
                    owner.Name));
                return;
            }
        }
    }

    /// <summary>Returns true when the property's type is <c>Nullable&lt;T&gt;</c> or annotated as nullable.</summary>
    /// <param name="property">The property symbol under inspection.</param>
    /// <returns>True when the property is nullable; otherwise false.</returns>
    private static bool IsNullableProperty(IPropertySymbol property)
    {
        if (property.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return true;
        }

        if (property.NullableAnnotation == NullableAnnotation.Annotated
            || property.Type.NullableAnnotation == NullableAnnotation.Annotated)
        {
            return true;
        }

        foreach (var reference in property.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is PropertyDeclarationSyntax syntax
                && syntax.Type is NullableTypeSyntax)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is an aggregate root, entity, value object, or domain state.</summary>
    /// <param name="type">The containing type symbol.</param>
    /// <returns>True when LS1030 inspects properties on this type; otherwise false.</returns>
    private static bool IsDomainModelType(INamedTypeSymbol type)
    {
        if (Aggregates.IsRoot(type) || Aggregates.IsEntity(type))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "IEntity" or "IValueObject" or "IDomainState")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the property is declared in a generated source file.</summary>
    /// <param name="property">The property symbol under inspection.</param>
    /// <returns>True when its declaring path contains <c>.generated.</c>; otherwise false.</returns>
    private static bool IsGeneratedFile(IPropertySymbol property)
    {
        foreach (var reference in property.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath;
            if (!string.IsNullOrEmpty(path) && path.Contains(".generated.", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
