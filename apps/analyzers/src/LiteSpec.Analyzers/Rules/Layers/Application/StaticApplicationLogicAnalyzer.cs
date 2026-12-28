using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2045: Application holds no procedural static class outside the allowed mapping, cursor, schedule, and extension roles.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StaticApplicationLogicAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2045);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the static application logic analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the named type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !(type.IsStatic || IsStaticOnly(type)))
        {
            return;
        }

        if (IsAllowedRole(type))
        {
            return;
        }

        if (IsExtensionOnly(type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2045, type.Locations[0], type.Name));
    }

    /// <summary>Returns true when the type holds an allowed Application role; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type name ends in Mappings, Cursor, Schedule, Permissions, or RefusalCodes; otherwise false.</returns>
    private static bool IsAllowedRole(INamedTypeSymbol type) =>
        type.Name.EndsWith("Mappings", StringComparison.Ordinal)
        || type.Name.EndsWith("Cursor", StringComparison.Ordinal)
        || type.Name.EndsWith("Schedule", StringComparison.Ordinal)
        || type.Name.EndsWith("Permissions", StringComparison.Ordinal)
        || type.Name.EndsWith("RefusalCodes", StringComparison.Ordinal);

    /// <summary>Returns true when a non-static class declares at least one static member and no instance member, constructors and nested types aside; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when every declared member other than a constructor or a nested type is static.</returns>
    private static bool IsStaticOnly(INamedTypeSymbol type)
    {
        // A class with a base type of its own, such as an exception or a record case, carries instance behavior from it.
        if (type.BaseType is not null && type.BaseType.SpecialType != SpecialType.System_Object)
        {
            return false;
        }

        var found = false;
        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared
                || member is INamedTypeSymbol
                || member is IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor or MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove })
            {
                continue;
            }

            if (!member.IsStatic)
            {
                return false;
            }

            found = true;
        }

        return found;
    }

    /// <summary>Returns true when every declared member is an extension method; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type declares at least one member and each declared member extends another type.</returns>
    private static bool IsExtensionOnly(INamedTypeSymbol type)
    {
        var found = false;
        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared)
            {
                continue;
            }

            if (member is not IMethodSymbol method || !method.IsExtensionMethod)
            {
                return false;
            }

            found = true;
        }

        return found;
    }
}
