using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2057: an endpoint binds each route and query identifier as its typed identifier, never as a raw Guid.</summary>
/// <follows>litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EndpointGuidParameterAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2057);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.WebApi;

    /// <summary>
    ///     Registers the analysis actions for the endpoint Guid parameter analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
    }

    /// <summary>Analyzes the method.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not IMethodSymbol method
            || method.IsImplicitlyDeclared
            || method.MethodKind != MethodKind.Ordinary
            || !scope.AppliesTo(method)
            || !IsEndpoint(method.ContainingType))
        {
            return;
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.IsImplicitlyDeclared || !IsGuid(parameter.Type))
            {
                continue;
            }

            foreach (var declaration in parameter.DeclaringSyntaxReferences)
            {
                if (declaration.GetSyntax() is ParameterSyntax syntax && syntax.Type is not null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2057, syntax.Type.GetLocation(), method.ContainingType.Name, parameter.Name));
                    break;
                }
            }
        }
    }

    /// <summary>Returns true when the type is a Guid or a nullable Guid; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is System.Guid, directly or through Nullable.</returns>
    private static bool IsGuid(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && named.TypeArguments.Length == 1)
        {
            type = named.TypeArguments[0];
        }

        return type.Name.Equals("Guid", StringComparison.Ordinal)
            && type.ContainingNamespace?.ToDisplayString().Equals("System", StringComparison.Ordinal) == true;
    }

    /// <summary>Returns true when the type implements the endpoint contract; otherwise false.</summary>
    /// <param name="type">The type under inspection, or null when the method declares none.</param>
    /// <returns>True when an interface is named IEndpoint.</returns>
    private static bool ImplementsEndpoint(INamedTypeSymbol? type)
    {
        if (type is null || type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IEndpoint")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a stray static endpoint class; otherwise false.</summary>
    /// <param name="type">The type under inspection, or null when the method declares none.</param>
    /// <returns>True when the type is static and its name ends in Endpoint.</returns>
    private static bool IsStaticEndpoint(INamedTypeSymbol? type) =>
        type is { TypeKind: TypeKind.Class, IsStatic: true }
        && type.Name.EndsWith("Endpoint", StringComparison.Ordinal);

    /// <summary>Returns true when the type implements the endpoint contract or is a stray static endpoint; otherwise false.</summary>
    /// <param name="type">The type under inspection, or null when the method declares none.</param>
    /// <returns>True for an IEndpoint implementation or a static Endpoint class.</returns>
    private static bool IsEndpoint(INamedTypeSymbol? type) =>
        ImplementsEndpoint(type) || IsStaticEndpoint(type);
}
