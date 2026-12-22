using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2050: an inbound message parser stays structural, holding no repository, read session, mediator, rulebook, or port.</summary>
/// <follows>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PureMessageParserAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2050);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the pure message parser analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeSymbol(c, scope), SymbolKind.Parameter, SymbolKind.Field, SymbolKind.Property);
    }

    /// <summary>Analyzes a constructor parameter, field or property holding a parser dependency.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeSymbol(SymbolAnalysisContext context, FileScope scope)
    {
        var symbol = context.Symbol;
        if (symbol.IsImplicitlyDeclared || !scope.AppliesTo(symbol))
        {
            return;
        }

        ITypeSymbol held;
        INamedTypeSymbol? owner;
        switch (symbol)
        {
            case IParameterSymbol { ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Constructor, ContainingType: INamedTypeSymbol containing } } parameter:
                held = parameter.Type;
                owner = containing;
                break;
            case IFieldSymbol field:
                held = field.Type;
                owner = field.ContainingType;
                break;
            case IPropertySymbol property:
                held = property.Type;
                owner = property.ContainingType;
                break;
            default:
                return;
        }

        if (owner is null || !IsParser(owner))
        {
            return;
        }

        var dependency = Unwrap(held);
        if (!IsForbiddenDependency(dependency) || TypeLocation(symbol) is not Location location)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2050, location, owner.Name, dependency.Name));
    }

    /// <summary>Returns true when the type parses an inbound message; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type implements a message parser contract.</returns>
    private static bool IsParser(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "IMessageParser" or "ICommandParser" or "IQueryParser" or "IEventParser")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a dependency a parser must not hold; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository, document session, database context, read context, mediator, rulebook interface, session, or port.</returns>
    private static bool IsForbiddenDependency(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
        {
            return IsForbiddenDependency(array.ElementType);
        }

        var isServiceShape = !type.IsRecord && !type.IsValueType && type.TypeKind != TypeKind.Enum;

        if (type.Name.EndsWith("Repository", StringComparison.Ordinal)
            || type.Name.Equals("IDocumentSession", StringComparison.Ordinal)
            || (isServiceShape && type.Name.EndsWith("Session", StringComparison.Ordinal))
            || type.Name.Equals("IReadDbContext", StringComparison.Ordinal)
            || type.Name.EndsWith("DbContext", StringComparison.Ordinal)
            || type.Name.EndsWith("Mediator", StringComparison.Ordinal)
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

        return (isServiceShape && type.ContainingNamespace.ToDisplayString().Split('.').Contains("Ports"))
            || type.ContainingNamespace.ToDisplayString().Split('.').Contains("Rulebooks");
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

    /// <summary>Returns the location of the declared type of a parameter, field or property, or null when it has none.</summary>
    /// <param name="symbol">The symbol whose declared type the diagnostic sits on.</param>
    /// <returns>The location of the type syntax, or null.</returns>
    private static Location? TypeLocation(ISymbol symbol)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            TypeSyntax? type = reference.GetSyntax() switch
            {
                ParameterSyntax parameter => parameter.Type,
                VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } => declaration.Type,
                PropertyDeclarationSyntax property => property.Type,
                _ => null,
            };
            if (type is not null)
            {
                return type.GetLocation();
            }
        }

        return null;
    }
}
