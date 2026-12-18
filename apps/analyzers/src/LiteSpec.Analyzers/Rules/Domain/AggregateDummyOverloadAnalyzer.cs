using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1027: an aggregate root declares no public dummy overload that only forwards to another overload by casting or wrapping an argument, and no public method that takes an Application type.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateDummyOverloadAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1027);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the aggregate dummy overload analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.Method);
    }

    /// <summary>Analyzes one public method of an aggregate root.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (context.Symbol is not IMethodSymbol method
            || method.MethodKind != MethodKind.Ordinary
            || method.IsImplicitlyDeclared
            || method.DeclaredAccessibility != Accessibility.Public
            || method.ContainingType is not INamedTypeSymbol root
            || !Aggregates.IsRoot(root)
            || !scope.AppliesTo(method)
            || NameLocationOf(method) is not Location location)
        {
            return;
        }

        foreach (var parameter in method.Parameters)
        {
            if (ApplicationTypeOf(parameter.Type) is INamedTypeSymbol applicationType)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1027, location, root.Name, method.Name,
                    "it takes '" + applicationType.Name + "', a type from an Application namespace"));
                return;
            }
        }

        if (HasOverload(method) && ForwardsByCastOrWrap(method))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1027, location, root.Name, method.Name,
                "its body only forwards to another overload of '" + method.Name + "' by casting or wrapping an argument"));
        }
    }

    /// <summary>Returns true when the type declares another overload of the method; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when a second ordinary method of the containing type shares the name.</returns>
    private static bool HasOverload(IMethodSymbol method) =>
        method.ContainingType.GetMembers(method.Name).OfType<IMethodSymbol>().Count(candidate => candidate.MethodKind == MethodKind.Ordinary) > 1;

    /// <summary>Returns true when the method body solely forwards to a same-name overload with a cast or wrapped argument; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the sole body expression calls the same method name and casts or wraps an argument.</returns>
    private static bool ForwardsByCastOrWrap(IMethodSymbol method)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not MethodDeclarationSyntax declaration)
            {
                continue;
            }

            ExpressionSyntax? forwarded = declaration.ExpressionBody?.Expression;
            if (forwarded is null && declaration.Body is { Statements.Count: 1 } body)
            {
                forwarded = body.Statements[0] switch
                {
                    ReturnStatementSyntax { Expression: { } returned } => returned,
                    ExpressionStatementSyntax expression => expression.Expression,
                    _ => null,
                };
            }

            if (forwarded is AwaitExpressionSyntax awaited)
            {
                forwarded = awaited.Expression;
            }

            if (forwarded is not InvocationExpressionSyntax invocation || InvocationName(invocation) != method.Name)
            {
                continue;
            }

            foreach (var argument in invocation.ArgumentList.Arguments)
            {
                if (argument.Expression.DescendantNodesAndSelf().Any(node => node is CastExpressionSyntax or ObjectCreationExpressionSyntax))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the simple name an invocation calls, or null when it calls no simple name.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The called method name, or null.</returns>
    private static string? InvocationName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.Text,
        MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
        _ => null,
    };

    /// <summary>Returns the Application-namespaced type the parameter takes, or null when it takes none.</summary>
    /// <param name="type">The parameter type under inspection.</param>
    /// <returns>The Application-namespaced parameter type, or null.</returns>
    private static INamedTypeSymbol? ApplicationTypeOf(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named && IsApplicationNamespace(named))
        {
            return named;
        }

        if (type is INamedTypeSymbol generic)
        {
            foreach (var argument in generic.TypeArguments)
            {
                if (ApplicationTypeOf(argument) is INamedTypeSymbol found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>Returns true when the type's namespace carries an Application segment; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when one namespace segment equals Application.</returns>
    private static bool IsApplicationNamespace(INamedTypeSymbol type) =>
        (type.ContainingNamespace?.ToDisplayString() ?? string.Empty)
            .Split('.')
            .Any(segment => segment.Equals("Application", StringComparison.Ordinal));

    /// <summary>Returns the name location of a method declaration, or null when it has none.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The name location, or null when the declaration names none.</returns>
    private static Location? NameLocationOf(IMethodSymbol method)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is MethodDeclarationSyntax declaration)
            {
                return declaration.Identifier.GetLocation();
            }
        }

        return null;
    }
}
