using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2048: an Application handler resolves Domain policies and services through the container instead of constructing them.</summary>
/// <follows>litespec/core/backend-application#build-collaborators-through-the-container</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainServiceInstantiationAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2048);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Application;

    /// <summary>
    ///     Registers the analysis actions for the domain service instantiation analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var compilation = context.Compilation;
        var scope = FileScope.For(compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => Analyze(c, scope, compilation), OperationKind.ObjectCreation);
    }

    /// <summary>Analyzes the object creation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope, Compilation compilation)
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

        var handler = InnermostType(context.ContainingSymbol);
        if (handler == null || !IsCommandOrQueryHandler(handler))
        {
            return;
        }

        if (!IsDomainServiceOrPolicy(created, compilation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2048, CreationLocation(creation), handler.Name, created.Name));
    }

    /// <summary>Returns true when the type is declared under Domain Services or a Domain aggregate Policies folder; otherwise false.</summary>
    /// <param name="created">The constructed type under inspection.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>True when the declaring file sits in Domain/Services/ or Domain/*/Policies/; otherwise false.</returns>
    private static bool IsDomainServiceOrPolicy(INamedTypeSymbol created, Compilation compilation)
    {
        if (CodeMap.SourceFileOf(created, compilation) is not string file)
        {
            return false;
        }

        var path = file.Replace('\\', '/');
        if (path.IndexOf("/Domain/Services/", StringComparison.Ordinal) >= 0)
        {
            return true;
        }

        var segments = path.Split('/');
        for (var index = 0; index + 2 < segments.Length; index++)
        {
            if (segments[index].Equals("Domain", StringComparison.Ordinal)
                && segments[index + 2].Equals("Policies", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is command or query handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is command or query handler; otherwise false.</returns>
    private static bool IsCommandOrQueryHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("QueryHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "ICommandHandler" or "IQueryHandler")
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
