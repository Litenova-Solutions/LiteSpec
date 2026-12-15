using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2059: an endpoint returns a compile-time TypedResults union, never an untyped IResult.</summary>
/// <follows>litespec/packs/dotnet/api#return-typed-results-from-each-endpoint</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EndpointUntypedResultAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2059);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.WebApi;

    /// <summary>
    ///     Registers the analysis actions for the endpoint untyped result analyzer rule with the compilation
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

        if (Unwrap(method.ReturnType) is not INamedTypeSymbol result
            || !result.Name.Equals("IResult", StringComparison.Ordinal))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2059, ReturnLocation(method), method.ContainingType.Name, DisplayName(method.ReturnType)));
    }

    /// <summary>Returns the result type with one task wrapper removed, or the type itself when it wraps none.</summary>
    /// <param name="type">The declared return type under inspection.</param>
    /// <returns>The awaited type for Task and ValueTask, otherwise the declared type.</returns>
    private static ITypeSymbol Unwrap(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named
            && named.TypeArguments.Length == 1
            && named.Name is "Task" or "ValueTask")
        {
            return named.TypeArguments[0];
        }

        return type;
    }

    /// <summary>Returns the short display name of the declared return type.</summary>
    /// <param name="type">The declared return type under inspection.</param>
    /// <returns>IResult, Task&lt;IResult&gt; or ValueTask&lt;IResult&gt;.</returns>
    private static string DisplayName(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named
            && named.TypeArguments.Length == 1
            && named.Name is "Task" or "ValueTask"
            && named.TypeArguments[0].Name.Equals("IResult", StringComparison.Ordinal))
        {
            return named.Name + "<IResult>";
        }

        return "IResult";
    }

    /// <summary>Returns the location of the declared return type, or the method location when it has none.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The location.</returns>
    private static Location ReturnLocation(IMethodSymbol method)
    {
        foreach (var declaration in method.DeclaringSyntaxReferences)
        {
            if (declaration.GetSyntax() is MethodDeclarationSyntax syntax && syntax.ReturnType is not null)
            {
                return syntax.ReturnType.GetLocation();
            }
        }

        return method.Locations.Length > 0 ? method.Locations[0] : Location.None;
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
