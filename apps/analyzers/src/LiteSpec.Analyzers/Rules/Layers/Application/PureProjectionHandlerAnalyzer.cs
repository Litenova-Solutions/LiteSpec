using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2051: every read-model type computes its writes from the event alone, holding no database session, repository, mediator, or port.</summary>
/// <follows>litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PureProjectionHandlerAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2051);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.ReadModels;

    /// <summary>
    ///     Registers the analysis actions for the pure projection handler analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeClass(c, scope), SymbolKind.NamedType);
        context.RegisterSymbolAction(c => AnalyzeSymbol(c, scope), SymbolKind.Parameter, SymbolKind.Field, SymbolKind.Property);
    }

    /// <summary>Analyzes every class under ReadModels for an event-handler contract or a static writer shape.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeClass(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared || type.TypeKind != TypeKind.Class)
        {
            return;
        }

        if (type.IsStatic && type.Locations.Length > 0 && type.Locations[0].IsInSource)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2051, type.Locations[0], type.Name, "static"));

            return;
        }

        if (ImplementsEventHandler(type) && type.Locations.Length > 0 && type.Locations[0].IsInSource)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2051, type.Locations[0], type.Name, "IEventHandler"));
        }
    }

    /// <summary>Analyzes a constructor parameter, field or property holding a read-model dependency.</summary>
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

        if (owner is null || owner.TypeKind != TypeKind.Class || owner.IsStatic)
        {
            return;
        }

        if (!scope.AppliesTo((ISymbol)owner))
        {
            return;
        }

        var dependency = Unwrap(held);
        if (!IsForbiddenDependency(dependency) || TypeLocation(symbol) is not Location location)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2051, location, owner.Name, dependency.Name));
    }

    /// <summary>Returns true when the type implements the event-handler contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type implements the event-handler contract.</returns>
    private static bool ImplementsEventHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("IEventHandler", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a dependency a read-model type must not hold; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a database context, session, repository, mediator, or port.</returns>
    private static bool IsForbiddenDependency(ITypeSymbol type)
    {
        if (type.Name.EndsWith("Session", StringComparison.Ordinal)
            || type.Name.EndsWith("Repository", StringComparison.Ordinal)
            || type.Name.EndsWith("Mediator", StringComparison.Ordinal)
            || type.Name.Equals("IReadDbContext", StringComparison.Ordinal))
        {
            return true;
        }

        if (type.ContainingNamespace.ToDisplayString().Contains("EntityFrameworkCore", StringComparison.Ordinal))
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

        return type.ContainingNamespace.ToDisplayString().Split('.').Contains("Ports");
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
