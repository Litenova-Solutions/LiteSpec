using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1031: IValueObject records override equality for collection properties and avoid non-record reference class properties without Equals overrides.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ValueObjectEqualityAnalyzer : LayerAnalyzer
{
    /// <summary>The collection interfaces and immutable structs that break default record value equality.</summary>
    private static readonly HashSet<string> CollectionMetadataNames = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.IReadOnlyList`1",
        "System.Collections.Generic.IReadOnlyCollection`1",
        "System.Collections.Generic.IReadOnlySet`1",
        "System.Collections.Generic.IReadOnlyDictionary`2",
        "System.Collections.Immutable.ImmutableArray`1",
        "System.Collections.Generic.IEnumerable`1",
        "System.Collections.IEnumerable",
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1031);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to Domain; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>Registers the named-type analysis action for value object equality checks.</summary>
    /// <param name="context">The compilation start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Inspects record types implementing <c>IValueObject</c> for broken structural equality.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!type.IsRecord
            || type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || !ImplementsInterface(type, "IValueObject")
            || !scope.AppliesTo(type)
            || IsGeneratedFile(type))
        {
            return;
        }

        if (type.IsAbstract && !HasInstanceData(type))
        {
            return;
        }

        var hasCustomEquality = HasExplicitEqualsAndGetHashCode(type);

        foreach (var member in type.GetMembers())
        {
            if (member is not IPropertySymbol property
                || property.IsStatic
                || property.IsImplicitlyDeclared
                || property.IsIndexer
                || !HasBackingField(property, type))
            {
                continue;
            }

            if (IsCollectionType(property.Type) && !hasCustomEquality)
            {
                Report(context, property, type, "holds collection '" + property.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + "' without explicit Equals and GetHashCode overrides");
                continue;
            }

            if (IsNonRecordClassWithoutEquals(property.Type))
            {
                Report(context, property, type, "holds non-record class '" + property.Type.Name + "' that does not override Equals(object?)");
            }
        }
    }

    /// <summary>Reports LS1031 at the property's source location.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="property">The offending property.</param>
    /// <param name="owner">The enclosing value object record.</param>
    /// <param name="reason">The concrete equality issue.</param>
    private static void Report(SymbolAnalysisContext context, IPropertySymbol property, INamedTypeSymbol owner, string reason)
    {
        foreach (var location in property.Locations)
        {
            if (location.IsInSource)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1031,
                    location,
                    owner.Name,
                    property.Name,
                    reason));
                return;
            }
        }
    }

    /// <summary>Returns true when the record declares both explicit <c>Equals</c> and <c>GetHashCode</c>.</summary>
    /// <param name="type">The record type symbol.</param>
    /// <returns>True when both methods are explicitly declared on the record; otherwise false.</returns>
    private static bool HasExplicitEqualsAndGetHashCode(INamedTypeSymbol type)
    {
        var hasEquals = false;
        var hasHashCode = false;

        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol method || method.IsStatic || method.IsImplicitlyDeclared)
            {
                continue;
            }

            if (method.Name == "Equals" && method.Parameters.Length == 1)
            {
                var paramType = method.Parameters[0].Type;
                if (SymbolEqualityComparer.Default.Equals(paramType.OriginalDefinition, type.OriginalDefinition)
                    || paramType.SpecialType == SpecialType.System_Object)
                {
                    hasEquals = true;
                }
            }
            else if (method.Name == "GetHashCode" && method.Parameters.Length == 0 && method.IsOverride)
            {
                hasHashCode = true;
            }
        }

        return hasEquals && hasHashCode;
    }

    /// <summary>Returns true when the type is an array or a listed collection interface/struct (excluding <c>string</c>).</summary>
    /// <param name="type">The property type symbol.</param>
    /// <returns>True when the type uses reference or element-blind equality on records; otherwise false.</returns>
    private static bool IsCollectionType(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return false;
        }

        if (type is IArrayTypeSymbol)
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        var metadataName = BuildMetadataName(named.OriginalDefinition);
        return CollectionMetadataNames.Contains(metadataName);
    }

    /// <summary>Returns true when the type is a concrete non-record class (not <c>string</c>) that does not override <c>Equals(object?)</c>.</summary>
    /// <param name="type">The property type symbol.</param>
    /// <returns>True when the class falls back to reference equality; otherwise false.</returns>
    private static bool IsNonRecordClassWithoutEquals(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        if (named.TypeKind != TypeKind.Class
            || named.IsRecord
            || named.IsAbstract
            || named.SpecialType == SpecialType.System_String)
        {
            return false;
        }

        return !OverridesObjectEquals(named);
    }

    /// <summary>Returns true when the type or a non-object base overrides <c>Equals(object?)</c>.</summary>
    /// <param name="type">The class type symbol.</param>
    /// <returns>True when an <c>Equals(object)</c> override exists below <c>System.Object</c>; otherwise false.</returns>
    private static bool OverridesObjectEquals(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var member in current.GetMembers("Equals"))
            {
                if (member is IMethodSymbol method
                    && !method.IsStatic
                    && method.IsOverride
                    && method.Parameters.Length == 1
                    && method.Parameters[0].Type.SpecialType == SpecialType.System_Object)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the property has a compiler-synthesized backing field on the declaring type.</summary>
    /// <param name="property">The property symbol.</param>
    /// <param name="owner">The declaring type symbol.</param>
    /// <returns>True when the property stores state in a backing field; otherwise false.</returns>
    private static bool HasBackingField(IPropertySymbol property, INamedTypeSymbol owner)
    {
        foreach (var member in owner.GetMembers())
        {
            if (member is IFieldSymbol field
                && !field.IsStatic
                && field.IsImplicitlyDeclared
                && SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declares any non-static field or backed property.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when instance state exists; otherwise false.</returns>
    private static bool HasInstanceData(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol field && !field.IsStatic)
            {
                return true;
            }

            if (member is IPropertySymbol property && !property.IsStatic && !property.IsAbstract && HasBackingField(property, type))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the full namespace + metadata name for a named type definition.</summary>
    /// <param name="type">The type definition symbol.</param>
    /// <returns>The dot-separated metadata name including generic arity.</returns>
    private static string BuildMetadataName(INamedTypeSymbol type)
    {
        var ns = type.ContainingNamespace?.ToDisplayString();
        return string.IsNullOrEmpty(ns) ? type.MetadataName : ns + "." + type.MetadataName;
    }

    /// <summary>Returns true when the type implements the named interface; otherwise false.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <param name="interfaceName">The simple interface name.</param>
    /// <returns>True when the type implements the interface; otherwise false.</returns>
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
    /// <param name="type">The type symbol under inspection.</param>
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
