using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Style;

/// <summary>LS3004: production C# seals every concrete class or record class that nothing derives from.</summary>
/// <follows>litespec/packs/dotnet/naming#keep-implementation-style-consistent</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SealedClassAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS3004);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>Registers the analysis actions for the sealed class analyzer rule with the compilation context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterCompilationEndAction(c => Analyze(c, scope));
    }

    /// <summary>Reports LS3004 on each sealable leaf type in scope that no type in the compilation derives from.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">The file scope that decides whether LS3004 applies to each type.</param>
    private static void Analyze(CompilationAnalysisContext context, FileScope scope)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTypes(context.Compilation.Assembly.GlobalNamespace, types);

        var derived = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var type in types)
        {
            if (type.TypeKind == TypeKind.Class && type.BaseType is not null)
            {
                derived.Add(type.BaseType.OriginalDefinition);
            }
        }

        foreach (var type in types)
        {
            if (scope.AppliesTo(type) && IsSealableLeaf(type) && !derived.Contains(type.OriginalDefinition))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS3004, type.Locations[0], type.Name));
            }
        }
    }

    /// <summary>Recursively collects every named type under one namespace, including nested types, into the shared list.</summary>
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

    /// <summary>Appends one type and, recursively, every nested type it declares to the shared list.</summary>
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

    /// <summary>Returns true when the type is a declared, unsealed, non-abstract, non-static class other than the Program composition marker and declares no virtual, unsealed override, or protected member; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True only when every sealability condition in the summary holds; otherwise false.</returns>
    private static bool IsSealableLeaf(INamedTypeSymbol type)
    {
        if (type.DeclaringSyntaxReferences.Length == 0
            || type.IsImplicitlyDeclared
            || type.TypeKind != TypeKind.Class
            || type.IsAbstract
            || type.IsStatic
            || type.IsSealed)
        {
            return false;
        }

        // The WebApi composition marker carries no behavior to extend.
        if (type.Name == "Program")
        {
            return false;
        }

        return !DesignedForExtension(type);
    }

    /// <summary>Returns true when the type declares any non-implicit virtual member, any override that is not sealed, or any protected member; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when such a member exists, which bars sealing the type; otherwise false.</returns>
    private static bool DesignedForExtension(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared)
            {
                continue;
            }

            if (member.IsVirtual || (member.IsOverride && !member.IsSealed) || IsProtected(member))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the member's declared accessibility is Protected, ProtectedOrInternal, or ProtectedAndInternal; otherwise false.</summary>
    /// <param name="member">The member declaration under inspection.</param>
    /// <returns>True for those three accessibility values; otherwise false.</returns>
    private static bool IsProtected(ISymbol member) =>
        member.DeclaredAccessibility == Accessibility.Protected
        || member.DeclaredAccessibility == Accessibility.ProtectedOrInternal
        || member.DeclaredAccessibility == Accessibility.ProtectedAndInternal;
}
