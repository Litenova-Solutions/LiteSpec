using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1038: forbids external non-BCL enum types in Domain types and non-private signatures.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExternalEnumInDomainAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1038);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Domain;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Checks every property, field, and non-private method signature on a Domain type for external enums.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind == TypeKind.Enum || !scope.AppliesTo(type) || IsGeneratedFile(type))
        {
            return;
        }

        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared)
            {
                continue;
            }

            if (member is IPropertySymbol property)
            {
                InspectType(context, type.Name + "." + property.Name, property.Type, property.Locations);
            }
            else if (member is IFieldSymbol field)
            {
                InspectType(context, type.Name + "." + field.Name, field.Type, field.Locations);
            }
            else if (member is IMethodSymbol method
                && method.DeclaredAccessibility != Accessibility.Private
                && method.MethodKind is MethodKind.Ordinary or MethodKind.Constructor)
            {
                if (method.MethodKind == MethodKind.Ordinary)
                {
                    InspectType(context, type.Name + "." + method.Name, method.ReturnType, method.Locations);
                }

                foreach (var parameter in method.Parameters)
                {
                    InspectType(context, type.Name + "." + method.Name + "(" + parameter.Name + ")", parameter.Type, parameter.Locations);
                }
            }
        }
    }

    /// <summary>Unwraps nullable and generic type arguments and reports any non-BCL enum.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="ownerLabel">The declaring member label.</param>
    /// <param name="type">The type symbol to inspect.</param>
    /// <param name="locations">The candidate diagnostic locations.</param>
    private static void InspectType(
        SymbolAnalysisContext context,
        string ownerLabel,
        ITypeSymbol type,
        ImmutableArray<Location> locations)
    {
        var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        InspectRecursive(context, ownerLabel, type, locations, visited);
    }

    /// <summary>Recursively checks a type symbol and its generic arguments for external non-BCL enums.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="ownerLabel">The declaring member label.</param>
    /// <param name="type">The type symbol to inspect.</param>
    /// <param name="locations">The candidate diagnostic locations.</param>
    /// <param name="visited">Cycle guard for recursive generic types.</param>
    private static void InspectRecursive(
        SymbolAnalysisContext context,
        string ownerLabel,
        ITypeSymbol type,
        ImmutableArray<Location> locations,
        HashSet<ITypeSymbol> visited)
    {
        if (!visited.Add(type))
        {
            return;
        }

        if (type is IArrayTypeSymbol arrayType)
        {
            InspectRecursive(context, ownerLabel, arrayType.ElementType, locations, visited);
            return;
        }

        if (type is not INamedTypeSymbol named)
        {
            return;
        }

        if (named.TypeKind == TypeKind.Enum)
        {
            var ns = named.ContainingNamespace?.ToDisplayString() ?? string.Empty;
            if (!IsBclNamespace(ns))
            {
                var location = locations.FirstOrDefault(l => l.IsInSource);
                if (location is not null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS1038,
                        location,
                        ownerLabel,
                        named.Name,
                        ns));
                }
            }

            return;
        }

        foreach (var typeArg in named.TypeArguments)
        {
            InspectRecursive(context, ownerLabel, typeArg, locations, visited);
        }
    }

    /// <summary>Returns true when the namespace belongs to System or Microsoft BCL libraries.</summary>
    /// <param name="ns">The namespace display string.</param>
    /// <returns>True for System/Microsoft namespaces.</returns>
    private static bool IsBclNamespace(string ns) =>
        ns.Equals("System", StringComparison.Ordinal)
        || ns.StartsWith("System.", StringComparison.Ordinal)
        || ns.Equals("Microsoft", StringComparison.Ordinal)
        || ns.StartsWith("Microsoft.", StringComparison.Ordinal);

    /// <summary>Returns true when any declaring file path is generated.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True for generated files.</returns>
    private static bool IsGeneratedFile(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath ?? string.Empty;
            if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
