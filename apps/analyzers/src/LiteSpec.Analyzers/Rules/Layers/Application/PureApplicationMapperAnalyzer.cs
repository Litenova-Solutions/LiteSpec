using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2049: an Application mappings class translates loaded data to results with no tasks, no services, and no refusals.</summary>
/// <follows>litespec/core/backend-application#project-queries-directly</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PureApplicationMapperAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2049);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the pure application mapper analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeMethod(c, scope), SymbolKind.Method);
        context.RegisterOperationAction(c => AnalyzeThrow(c, scope), OperationKind.Throw);
    }

    /// <summary>Analyzes the method.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeMethod(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var method = (IMethodSymbol)context.Symbol;
        if (method.IsImplicitlyDeclared
            || (method.MethodKind != MethodKind.Ordinary && method.MethodKind != MethodKind.Constructor))
        {
            return;
        }

        var mapper = method.ContainingType;
        if (mapper is null || !IsMapper(mapper))
        {
            return;
        }

        if (method.MethodKind == MethodKind.Ordinary && (method.IsAsync || ReturnsTaskLike(method.ReturnType)))
        {
            if (MethodLocation(method) is Location name)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2049, name, mapper.Name, $"declares asynchronous member '{method.Name}'"));
            }
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.IsImplicitlyDeclared)
            {
                continue;
            }

            var type = Unwrap(parameter.Type);
            if (!IsServiceDependency(type))
            {
                continue;
            }

            foreach (var declaration in parameter.DeclaringSyntaxReferences)
            {
                if (declaration.GetSyntax() is ParameterSyntax syntax && syntax.Type != null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2049, syntax.Type.GetLocation(), mapper.Name, $"takes '{type.Name}' as a parameter"));
                    break;
                }
            }
        }
    }

    /// <summary>Analyzes the throw.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeThrow(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var mapper = InnermostType(context.ContainingSymbol);
        if (mapper == null || !IsMapper(mapper))
        {
            return;
        }

        var thrown = ((IThrowOperation)context.Operation).Exception;
        while (thrown is IConversionOperation { IsImplicit: true } conversion)
        {
            thrown = conversion.Operand;
        }

        if (thrown is not IObjectCreationOperation creation
            || creation.Type is not INamedTypeSymbol thrownType
            || !thrownType.Name.EndsWith("DomainException", StringComparison.Ordinal))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2049, CreationLocation(thrown.Syntax), mapper.Name, $"throws '{thrownType.Name}'"));
    }

    /// <summary>Returns true when the type is an Application mappings class; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type name ends in Mappings.</returns>
    private static bool IsMapper(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class && type.Name.EndsWith("Mappings", StringComparison.Ordinal);

    /// <summary>Returns true when the return type is task-like; otherwise false.</summary>
    /// <param name="returns">The return type under inspection.</param>
    /// <returns>True for Task, ValueTask, or an asynchronous stream.</returns>
    private static bool ReturnsTaskLike(ITypeSymbol returns) =>
        returns.Name is "Task" or "ValueTask" or "IAsyncEnumerable";

    /// <summary>Returns true when the type is a service a mapper must not take; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository, session, mediator, read context, rulebook, or port.</returns>
    private static bool IsServiceDependency(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
        {
            return IsServiceDependency(array.ElementType);
        }

        if (type is IPointerTypeSymbol pointer)
        {
            return IsServiceDependency(pointer.PointedAtType);
        }

        if (type.Name.EndsWith("Repository", StringComparison.Ordinal)
            || type.Name.EndsWith("Session", StringComparison.Ordinal)
            || type.Name.EndsWith("Mediator", StringComparison.Ordinal)
            || type.Name.Equals("IReadDbContext", StringComparison.Ordinal)
            || type.Name.Contains("Rulebook", StringComparison.Ordinal))
        {
            return true;
        }

        if (type is INamedTypeSymbol named)
        {
            for (var current = named; current != null; current = current.BaseType)
            {
                if (current.Name.Equals("DbContext", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return type.ContainingNamespace is { } containingNamespace
            && containingNamespace.ToDisplayString().Split('.').Contains("Ports");
    }

    /// <summary>Returns the i type symbol.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The i type symbol.</returns>
    private static ITypeSymbol Unwrap(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && named.TypeArguments.Length == 1)
        {
            return named.TypeArguments[0];
        }

        return type;
    }

    /// <summary>Returns the type.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The type, or null when none applies.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol symbol)
    {
        for (var current = symbol; current != null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the location.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>The location of the method name, or null when it has none.</returns>
    private static Location? MethodLocation(IMethodSymbol method)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is MethodDeclarationSyntax syntax)
            {
                return syntax.Identifier.GetLocation();
            }
        }

        return null;
    }

    /// <summary>Returns the location.</summary>
    /// <param name="syntax">The syntax node under inspection.</param>
    /// <returns>The location.</returns>
    private static Location CreationLocation(SyntaxNode syntax) =>
        syntax is ObjectCreationExpressionSyntax creation && !creation.Type.IsMissing
            ? creation.Type.GetLocation()
            : syntax.GetLocation();
}
