using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1020: a Domain or Application file never creates a stateless class only to call a procedure on it.</summary>
/// <follows>litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StatelessHelperInstantiationAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1020);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Domain || layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the stateless helper instantiation analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => Analyze(c, scope), OperationKind.ObjectCreation);
    }

    /// <summary>Analyzes the object creation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Type is not INamedTypeSymbol created)
        {
            return;
        }

        if (!IsStatelessHelper(created))
        {
            return;
        }

        var holder = InnermostType(context.ContainingSymbol);
        var holderName = holder is not null ? holder.Name : context.ContainingSymbol.Name;
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS1020, CreationLocation(creation), holderName, created.Name));
    }

    /// <summary>Returns true when the type is a stateless helper class: a concrete non-record class declared in source with no instance state, a System.Object base, and a parameterless constructor; otherwise false.</summary>
    /// <remarks>A type from a referenced assembly is never judged: reference assemblies drop private fields, so a collection or any other referenced class would look stateless.</remarks>
    /// <param name="created">The constructed type under inspection.</param>
    /// <returns>True when the type is a stateless helper class.</returns>
    private static bool IsStatelessHelper(INamedTypeSymbol created)
    {
        if (created.DeclaringSyntaxReferences.IsEmpty
            || created.TypeKind != TypeKind.Class
            || created.IsAbstract
            || created.IsStatic
            || created.IsRecord)
        {
            return false;
        }

        if (created.BaseType is null || created.BaseType.SpecialType != SpecialType.System_Object)
        {
            return false;
        }

        if (IsExcludedKind(created))
        {
            return false;
        }

        if (!HasParameterlessConstructor(created))
        {
            return false;
        }

        return !HasInstanceState(created);
    }

    /// <summary>Returns true when the type is a kind the rule never reports: an exception, an attribute, an aggregate root, a child entity, a read-model projection, or a generated data/message/result carrier; otherwise false.</summary>
    /// <param name="created">The constructed type under inspection.</param>
    /// <returns>True when the type is an excluded kind.</returns>
    private static bool IsExcludedKind(INamedTypeSymbol created)
    {
        if (Aggregates.IsException(created) || IsAttribute(created) || Aggregates.IsRoot(created) || Aggregates.IsEntity(created))
        {
            return true;
        }

        if (created.Name.EndsWith("CommandResult", StringComparison.Ordinal)
            || created.Name.EndsWith("QueryResult", StringComparison.Ordinal)
            || created.Name.EndsWith("Command", StringComparison.Ordinal)
            || created.Name.EndsWith("Query", StringComparison.Ordinal)
            || created.Name.EndsWith("DomainEvent", StringComparison.Ordinal)
            || created.Name.EndsWith("ModuleEvent", StringComparison.Ordinal)
            || created.Name.EndsWith("IntegrationEvent", StringComparison.Ordinal)
            || created.Name.EndsWith("Notification", StringComparison.Ordinal)
            || created.Name.EndsWith("Request", StringComparison.Ordinal)
            || created.Name.EndsWith("Response", StringComparison.Ordinal)
            || created.Name.EndsWith("Parsed", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var reference in created.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath;
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var contract in created.AllInterfaces)
        {
            if (contract.Name is "IProjection" or "IStatefulProjection" or "ICommand" or "IQuery" or "IEvent" or "IDomainEvent" or "IIntegrationEvent")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type derives from System.Attribute; otherwise false.</summary>
    /// <param name="created">The constructed type under inspection.</param>
    /// <returns>True when the type is an attribute.</returns>
    private static bool IsAttribute(INamedTypeSymbol created)
    {
        for (var current = created.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name == "Attribute"
                && current.ContainingNamespace is not null
                && current.ContainingNamespace.ToDisplayString() == "System")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declares an instance constructor with no parameters, including the implicit default; otherwise false.</summary>
    /// <param name="created">The constructed type under inspection.</param>
    /// <returns>True when the type has a parameterless constructor.</returns>
    private static bool HasParameterlessConstructor(INamedTypeSymbol created)
    {
        foreach (var constructor in created.InstanceConstructors)
        {
            if (constructor.Parameters.Length == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type carries instance state: an explicit instance field, or an instance auto-property with a backing field; otherwise false.</summary>
    /// <param name="created">The constructed type under inspection.</param>
    /// <returns>True when the type carries instance state.</returns>
    private static bool HasInstanceState(INamedTypeSymbol created)
    {
        var backed = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var member in created.GetMembers())
        {
            if (member is IFieldSymbol field && field.AssociatedSymbol is not null)
            {
                backed.Add(field.AssociatedSymbol);
            }
        }

        foreach (var member in created.GetMembers())
        {
            if (member.IsImplicitlyDeclared || member.IsStatic)
            {
                continue;
            }

            if (member is IFieldSymbol)
            {
                return true;
            }

            if (member is IPropertySymbol property && backed.Contains(property))
            {
                return true;
            }
        }

        return false;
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
    /// <param name="creation">The object creation operation under inspection.</param>
    /// <returns>The location.</returns>
    private static Location CreationLocation(IObjectCreationOperation creation) =>
        creation.Syntax is ObjectCreationExpressionSyntax syntax && syntax.Type != null
            ? syntax.Type.GetLocation()
            : creation.Syntax.GetLocation();
}
