using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1034: warns on value objects with 2+ stored boolean auto-properties and aggregates/entities with 3+ stored boolean auto-properties.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainBooleanPropertyTrapAnalyzer : LayerAnalyzer
{
    /// <summary>The maximum allowed stored boolean auto-properties on a value object is 1 (2 or more warns).</summary>
    private const int ValueObjectThreshold = 2;

    /// <summary>The maximum allowed stored boolean auto-properties on an aggregate root or entity is 2 (3 or more warns).</summary>
    private const int EntityThreshold = 3;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1034);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to Domain; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>Registers the named-type analysis action for boolean property trap warnings.</summary>
    /// <param name="context">The compilation start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Counts stored instance boolean auto-properties on value objects, entities, and aggregate roots.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || !scope.AppliesTo(type)
            || IsGeneratedFile(type))
        {
            return;
        }

        var isEntityOrRoot = Aggregates.IsRoot(type) || Aggregates.IsEntity(type) || ImplementsInterface(type, "IEntity");
        var isValueObject = ImplementsInterface(type, "IValueObject");
        if (!isEntityOrRoot && !isValueObject)
        {
            return;
        }

        var count = CountStoredBoolAutoProperties(type);
        var threshold = isEntityOrRoot ? EntityThreshold : ValueObjectThreshold;
        if (count < threshold)
        {
            return;
        }

        var role = isEntityOrRoot ? "entity/aggregate" : "value object";
        foreach (var location in type.Locations)
        {
            if (location.IsInSource)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1034,
                    location,
                    type.Name,
                    count,
                    role));
                return;
            }
        }
    }

    /// <summary>Counts non-static boolean auto-properties backed by a compiler-synthesized field.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>The count of stored instance boolean auto-properties.</returns>
    private static int CountStoredBoolAutoProperties(INamedTypeSymbol type)
    {
        var count = 0;
        foreach (var member in type.GetMembers())
        {
            if (member is not IFieldSymbol field
                || field.IsStatic
                || !field.IsImplicitlyDeclared
                || field.AssociatedSymbol is not IPropertySymbol property
                || property.Type.SpecialType != SpecialType.System_Boolean)
            {
                continue;
            }

            count++;
        }

        return count;
    }

    /// <summary>Returns true when the type implements the named interface; otherwise false.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="interfaceName">The simple interface name.</param>
    /// <returns>True when implemented; otherwise false.</returns>
    private static bool ImplementsInterface(INamedTypeSymbol type, string interfaceName)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals(interfaceName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is declared in a generated source file.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when any declaring path contains <c>.generated.</c>; otherwise false.</returns>
    private static bool IsGeneratedFile(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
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
