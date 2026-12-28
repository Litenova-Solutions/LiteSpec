using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2006: an endpoint implementation ends in Endpoint and names each operation in PascalCase.</summary>
/// <follows>litespec/workspace/naming#use-architectural-suffixes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EndpointNamingAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2006);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.WebApi || layer == ArchitectureLayer.Mcp;

    /// <summary>
    ///     Registers the analysis actions for the endpoint naming analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the void.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !IsEndpoint(type))
        {
            return;
        }

        if (!type.Name.EndsWith("Endpoint", StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2006, type.Locations[0], type.Name));
            return;
        }

        CheckWithName(context, type);
    }

    /// <summary>Reports each WithName literal that differs from the PascalCase use-case stem.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The endpoint type under inspection.</param>
    private static void CheckWithName(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        var stem = type.Name.Substring(0, type.Name.Length - "Endpoint".Length);
        var expected = LiteSpec.Model.Naming.Pascal(stem);
        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol method || method.MethodKind != MethodKind.Ordinary)
            {
                continue;
            }

            foreach (var declaration in method.DeclaringSyntaxReferences)
            {
                if (declaration.GetSyntax() is not MethodDeclarationSyntax methodSyntax)
                {
                    continue;
                }

                foreach (var invocation in methodSyntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (TryGetWithNameLiteral(invocation, out var literal) && literal.ValueText != expected)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2006, literal.GetLocation(), type.Name));
                    }
                }
            }
        }
    }

    /// <summary>Returns true when the invocation is a WithName call with one string literal; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="literal">The string literal token, or the default token when the call is no such call.</param>
    /// <returns>True when the invocation names an operation with a string literal.</returns>
    private static bool TryGetWithNameLiteral(InvocationExpressionSyntax invocation, out SyntaxToken literal)
    {
        literal = default;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || access.Name.Identifier.Text != "WithName"
            || invocation.ArgumentList.Arguments.Count != 1
            || invocation.ArgumentList.Arguments[0].Expression is not LiteralExpressionSyntax text
            || !text.IsKind(SyntaxKind.StringLiteralExpression)
            || text.Token.Value is not string)
        {
            return false;
        }

        literal = text.Token;
        return true;
    }

    /// <summary>Returns true when the implements-endpoint condition holds; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the implements-endpoint condition holds; otherwise false.</returns>
    private static bool ImplementsEndpoint(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IEndpoint"
                || (contract.Name.Length > "IEndpoint".Length
                    && contract.Name[0] == 'I'
                    && char.IsUpper(contract.Name[1])
                    && contract.Name.EndsWith("Endpoint", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a stray static endpoint class; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is static and its name ends in Endpoint.</returns>
    private static bool IsStaticEndpoint(INamedTypeSymbol type) =>
        type.IsStatic && type.Name.EndsWith("Endpoint", StringComparison.Ordinal);

    /// <summary>Returns true when the type implements the endpoint contract or is a stray static endpoint; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for an IEndpoint implementation or a static Endpoint class.</returns>
    private static bool IsEndpoint(INamedTypeSymbol type) =>
        ImplementsEndpoint(type) || IsStaticEndpoint(type);
}
