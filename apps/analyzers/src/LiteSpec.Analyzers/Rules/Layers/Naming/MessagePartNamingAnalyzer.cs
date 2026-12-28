using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2009: a message, event, read-model or transport part is named after its owner. LS1022 owns Domain aggregate prefixes, so LS2009 does not scan Domain.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MessagePartNamingAnalyzer : LayerAnalyzer
{
    /// <summary>Child namespaces that hold an owner part beside its owner namespace.</summary>
    private static readonly string[] PartNamespaces = ["Inputs", "Outputs", "Requests", "Responses", "Models"];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2009);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application
        || layer == ArchitectureLayer.Infrastructure
        || layer == ArchitectureLayer.Worker
        || layer == ArchitectureLayer.ReadModels
        || layer == ArchitectureLayer.WebApi
        || layer == ArchitectureLayer.ModuleApi
        || layer == ArchitectureLayer.Mcp;

    /// <summary>
    ///     Registers the analysis actions for the message part naming analyzer rule with the compilation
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

        var owner = (INamedTypeSymbol)context.Symbol;
        if (owner.ContainingType is not null)
        {
            return;
        }

        if (!IsOwner(owner.Name, scope.LayerOf(owner)))
        {
            return;
        }

        foreach (var part in PartsOf(owner))
        {
            if (IsTypedIdentifier(part))
            {
                continue;
            }

            if (!part.Name.StartsWith(owner.Name, StringComparison.Ordinal) && part.Locations.Length > 0 && part.Locations[0].IsInSource)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2009, part.Locations[0], part.Name, owner.Name));
            }
        }
    }

    /// <summary>Returns true when the type is a strongly typed aggregate identifier; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type implements ITypedId or IStronglyTypedId, or is a struct ending in Id; otherwise false.</returns>
    private static bool IsTypedIdentifier(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "ITypedId" or "IStronglyTypedId")
            {
                return true;
            }
        }

        return type.TypeKind == TypeKind.Struct && type.Name.EndsWith("Id", StringComparison.Ordinal);
    }

    // Every type declared in the owner namespace or its Inputs, Outputs, Requests, Responses and Models
    // child namespaces that the owner reaches through public properties, following collections,
    // nullables and arrays, and following each part own properties in turn.
    /// <summary>Returns the parts of the owner.</summary>
    /// <param name="owner">The owner value built so far.</param>
    /// <returns>The parts of the owner.</returns>
    private static IEnumerable<INamedTypeSymbol> PartsOf(INamedTypeSymbol owner)
    {
        var space = owner.ContainingNamespace;
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default) { owner };
        var pending = new Stack<INamedTypeSymbol>();
        pending.Push(owner);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (property.IsStatic || property.DeclaredAccessibility != Accessibility.Public)
                {
                    continue;
                }

                foreach (var reached in TypesIn(property.Type))
                {
                    if (reached.ContainingType is null
                        && IsInOwnerScope(space, reached.ContainingNamespace)
                        && seen.Add(reached))
                    {
                        pending.Push(reached);
                        yield return reached;
                    }
                }
            }
        }
    }

    /// <summary>Returns true when the part namespace is the owner namespace or its child part namespace; otherwise false.</summary>
    /// <param name="owner">The owner namespace.</param>
    /// <param name="part">The part namespace under inspection.</param>
    /// <returns>True when the part sits beside its owner; otherwise false.</returns>
    private static bool IsInOwnerScope(INamespaceSymbol owner, INamespaceSymbol part)
    {
        if (SymbolEqualityComparer.Default.Equals(owner, part))
        {
            return true;
        }

        var ownerText = owner.ToDisplayString();
        var partText = part.ToDisplayString();

        if (!partText.StartsWith(ownerText + ".", StringComparison.Ordinal))
        {
            return false;
        }

        var remainder = partText.Substring(ownerText.Length + 1);

        foreach (var child in PartNamespaces)
        {
            if (remainder.Equals(child, StringComparison.Ordinal) || remainder.StartsWith(child + ".", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the in.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The in, in the order this method builds them, or an empty collection when none apply.</returns>
    private static IEnumerable<INamedTypeSymbol> TypesIn(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                foreach (var element in TypesIn(array.ElementType))
                {
                    yield return element;
                }

                break;
            case INamedTypeSymbol named:
                yield return named.OriginalDefinition;
                foreach (var argument in named.TypeArguments)
                {
                    foreach (var inner in TypesIn(argument))
                    {
                        yield return inner;
                    }
                }

                break;
        }
    }

    /// <summary>Returns true when the name owns message parts; otherwise false.</summary>
    /// <param name="name">The name to convert or match.</param>
    /// <param name="layer">The architecture layer the owner file belongs to.</param>
    /// <returns>True when the name is a message, event, read-model or transport owner.</returns>
    private static bool IsOwner(string name, ArchitectureLayer layer)
    {
        if (name.EndsWith("CommandResult", StringComparison.Ordinal)
            || name.EndsWith("QueryResult", StringComparison.Ordinal)
            || name.EndsWith("OperationResult", StringComparison.Ordinal)
            || name.EndsWith("McpToolInput", StringComparison.Ordinal)
            || name.EndsWith("McpToolOutput", StringComparison.Ordinal)
            || name.EndsWith("DomainEvent", StringComparison.Ordinal)
            || name.EndsWith("ModuleEvent", StringComparison.Ordinal)
            || name.EndsWith("IntegrationEvent", StringComparison.Ordinal))
        {
            return true;
        }

        if (name.EndsWith("Command", StringComparison.Ordinal)
            || name.EndsWith("Query", StringComparison.Ordinal)
            || name.EndsWith("Operation", StringComparison.Ordinal)
            || name.EndsWith("Route", StringComparison.Ordinal)
            || name.EndsWith("QueryString", StringComparison.Ordinal)
            || name.EndsWith("ReadModel", StringComparison.Ordinal)
            || name.EndsWith("Request", StringComparison.Ordinal)
            || name.EndsWith("Response", StringComparison.Ordinal))
        {
            return true;
        }

        return layer == ArchitectureLayer.ReadModels;
    }
}
