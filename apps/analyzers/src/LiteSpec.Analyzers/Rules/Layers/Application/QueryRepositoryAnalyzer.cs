using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2011: a query handler projects through the read session, not a repository. A type implementing IEventHandler is a reaction handler, not a query handler, so this rule never reports it.</summary>
/// <follows>litespec/core/backend-application#project-queries-directly</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QueryRepositoryAnalyzer : LayerAnalyzer
{
    /// <summary>The folder segments that hold data carriers rather than services.</summary>
    private static readonly string[] DataCarrierFolders =
    [
        "Inputs", "Outputs", "Requests", "Responses", "Events", "Models", "Values",
    ];

    /// <summary>The code kinds that carry data rather than service behavior.</summary>
    private static readonly CodeKind[] DataCarrierKinds =
    [
        CodeKind.DomainEvent, CodeKind.ContractEvent, CodeKind.InputPart, CodeKind.OutputPart,
        CodeKind.TransportPart, CodeKind.PortPart, CodeKind.ReadModelDocument,
        CodeKind.TypedIdentifier, CodeKind.AggregateState, CodeKind.RuleTableRow, CodeKind.ProcessPart,
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2011);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the query repository analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeSymbol(c, scope), SymbolKind.Parameter, SymbolKind.Field, SymbolKind.Property);
        context.RegisterSyntaxNodeAction(c => AnalyzeLocal(c, scope), SyntaxKind.VariableDeclarator);
    }

    /// <summary>Analyzes a parameter, field or property holding a repository or write session.</summary>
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
            case IParameterSymbol { ContainingSymbol: IMethodSymbol { ContainingType: INamedTypeSymbol containing } } parameter:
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

        if (owner is null || !IsRestrictedHandler(owner))
        {
            return;
        }

        var dependency = Unwrap(held);
        if (!IsForbiddenStoreOrWrapper(dependency) || TypeLocation(symbol) is not Location location)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2011, location, owner.Name, dependency.Name));
    }

    /// <summary>Analyzes a local variable declared in a handler method body.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeLocal(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        if (context.ContainingSymbol is null)
        {
            return;
        }

        var handler = InnermostType(context.ContainingSymbol);
        if (handler is null || !IsRestrictedHandler(handler)
            || context.SemanticModel.GetDeclaredSymbol(context.Node) is not ILocalSymbol local)
        {
            return;
        }

        var dependency = Unwrap(local.Type);
        if (!IsForbiddenStoreOrWrapper(dependency))
        {
            return;
        }

        Location location;
        if (context.Node is VariableDeclaratorSyntax declarator
            && declarator.Parent is VariableDeclarationSyntax declaration
            && declaration.Type is { IsVar: false } declaredType)
        {
            location = declaredType.GetLocation();
        }
        else if (context.Node is VariableDeclaratorSyntax named)
        {
            location = named.Identifier.GetLocation();
        }
        else
        {
            location = context.Node.GetLocation();
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2011, location, handler.Name, dependency.Name));
    }

    /// <summary>Returns true when the type is restricted by LS2011: a query handler, or a reaction that does not implement IEventHandler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a query handler, so it projects through the read session, or a reaction that dispatches commands. A type implementing IEventHandler is checked first and is never restricted, so a reaction handler is never reported as a query handler.</returns>
    private static bool IsRestrictedHandler(INamedTypeSymbol type) =>
        !ImplementsEventHandler(type) && (IsQueryHandler(type) || IsReaction(type));

    /// <summary>Returns true when the type implements IEventHandler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type implements IEventHandler, so it is a reaction handler and never a query handler for LS2011.</returns>
    private static bool ImplementsEventHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IEventHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a query handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type name ends in QueryHandler or the type implements IQueryHandler.</returns>
    private static bool IsQueryHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("QueryHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IQueryHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a reaction handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type implements an event handler contract or is named for the fact it answers.</returns>
    private static bool IsReaction(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IEnrichedProjection")
            {
                return false;
            }
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "IEventHandler" or "IDomainEventReaction")
            {
                return true;
            }
        }

        return type.Name.EndsWith("EventHandler", StringComparison.Ordinal)
            && type.Name.Contains("On", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the type is a repository interface or a write session; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a repository interface, the document session, or a write database context.</returns>
    private static bool IsForbiddenStore(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
        {
            return IsForbiddenStore(array.ElementType);
        }

        if (type.Name.Equals("IDocumentSession", StringComparison.Ordinal))
        {
            return true;
        }

        if (type.Name.EndsWith("DbContext", StringComparison.Ordinal)
            && !type.Name.Equals("IReadDbContext", StringComparison.Ordinal))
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

        return type.TypeKind == TypeKind.Interface
            && type.Name.StartsWith("I", StringComparison.Ordinal)
            && type.Name.EndsWith("Repository", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the type is a forbidden store or a wrapper that holds one; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type, an interface it extends, or a member within three steps is a forbidden store.</returns>
    private static bool IsForbiddenStoreOrWrapper(ITypeSymbol type) =>
        IsForbiddenStore(type)
        || (type is INamedTypeSymbol named
            && HoldsForbiddenStore(named, depth: 0, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default)));

    /// <summary>Returns true when the type is a data carrier by its folder or its code kind; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a declaring file sits in a data carrier folder or the kind reader reads a data kind; otherwise false.</returns>
    private static bool IsDataCarrier(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var reference in named.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath ?? string.Empty).Split('/', '\\');
            foreach (var segment in segments)
            {
                if (DataCarrierFolders.Contains(segment, StringComparer.Ordinal))
                {
                    return true;
                }
            }
        }

        var kind = KindReader.KindOf(named, KindContext.Empty);
        return kind is { } found && DataCarrierKinds.Contains(found);
    }

    /// <summary>Returns true when the type declares no ordinary method, so it is a plain holder shape; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a class or struct whose declared methods are all implicit.</returns>
    private static bool IsPlainHolder(ITypeSymbol type) =>
        type is INamedTypeSymbol named
        && (named.TypeKind == TypeKind.Class || named.TypeKind == TypeKind.Struct)
        && named.GetMembers().OfType<IMethodSymbol>().All(method =>
            method.MethodKind != MethodKind.Ordinary || method.IsImplicitlyDeclared);

    /// <summary>Returns true when the type holds a forbidden store through its interfaces or members; otherwise false.</summary>
    /// <param name="type">The wrapper type under inspection.</param>
    /// <param name="depth">The current unwrapping depth.</param>
    /// <param name="visited">The types already visited on this walk.</param>
    /// <returns>True when an extended interface or a member within three steps is a forbidden store.</returns>
    private static bool HoldsForbiddenStore(INamedTypeSymbol type, int depth, HashSet<INamedTypeSymbol> visited)
    {
        if (depth > 3 || !visited.Add(type.OriginalDefinition))
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (IsForbiddenStore(contract))
            {
                return true;
            }
        }

        var isWrapperShape = type.TypeKind == TypeKind.Interface || IsDataCarrier(type) || IsPlainHolder(type);
        if (!isWrapperShape)
        {
            return false;
        }

        foreach (var member in type.GetMembers())
        {
            ITypeSymbol? held = member switch
            {
                IPropertySymbol { IsStatic: false } property => property.Type,
                IFieldSymbol { IsStatic: false } field => field.Type,
                _ => null,
            };
            if (held is null)
            {
                continue;
            }

            var memberType = Unwrap(held);
            if (IsForbiddenStore(memberType))
            {
                return true;
            }

            if (memberType is INamedTypeSymbol nested && HoldsForbiddenStore(nested, depth + 1, visited))
            {
                return true;
            }
        }

        foreach (var constructor in type.InstanceConstructors)
        {
            foreach (var parameter in constructor.Parameters)
            {
                var memberType = Unwrap(parameter.Type);
                if (IsForbiddenStore(memberType))
                {
                    return true;
                }

                if (memberType is INamedTypeSymbol nested && HoldsForbiddenStore(nested, depth + 1, visited))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the unwrapped type: the element type behind a nullable wrapper.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The type behind the nullable wrapper, or the type itself.</returns>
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

    /// <summary>Returns the innermost named type containing a symbol.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The nearest containing named type, or null when the symbol sits outside any named type.</returns>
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
