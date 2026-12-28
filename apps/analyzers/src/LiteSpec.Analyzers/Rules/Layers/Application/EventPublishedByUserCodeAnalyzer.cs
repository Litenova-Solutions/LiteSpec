using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>
///     LS2022: user code names no event mediator and no event publisher. The pipeline publishes each outbound
///     integration event a use case raises, so an event goes out only through the declared translation. The
///     platform holds that pipeline and is exempt, with the Kernel;
///     every other type is checked, entry points included.
/// </summary>
/// <follows>litespec/core/backend-application#stage-declared-module-and-integration-events-in-the-commit</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EventPublishedByUserCodeAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2022);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the event published by user code analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        if (IsPipelineAssembly(context.Compilation.AssemblyName))
        {
            return;
        }

        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var hasUsingAliases = HasUsingAliases(context.Compilation);
        context.RegisterSyntaxNodeAction(c => AnalyzeName(c, scope, hasUsingAliases), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
        context.RegisterSyntaxNodeAction(c => AnalyzeFromMethod(c, scope), SyntaxKind.MethodDeclaration);
    }

    /// <summary>Analyzes a written name that resolves to an event mediator or event publisher type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="hasUsingAliases">Whether any syntax tree in the compilation declares a using alias.</param>
    private static void AnalyzeName(SyntaxNodeAnalysisContext context, FileScope scope, bool hasUsingAliases)
    {
        var node = (SimpleNameSyntax)context.Node;
        var text = node.Identifier.ValueText;
        if (!hasUsingAliases
            && !text.Equals("IEventMediator", StringComparison.Ordinal)
            && !text.EndsWith("EventPublisher", StringComparison.Ordinal))
        {
            return;
        }

        if (!scope.AppliesTo(node.SyntaxTree))
        {
            return;
        }

        if (!References.TryResolve(context, node, IsPublisher, out var name, out _)
            || References.GetSymbol(context, node) is not INamedTypeSymbol)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2022, node.Identifier.GetLocation(), name));
    }

    /// <summary>Analyzes a translator From method for copies from outside its domain event and for unpublished fields.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeFromMethod(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var declared = (MethodDeclarationSyntax)context.Node;
        if (!scope.AppliesTo(declared.SyntaxTree)
            || declared.Body is null && declared.ExpressionBody is null
            || context.SemanticModel.GetDeclaredSymbol(declared) is not IMethodSymbol method
            || method.MethodKind != MethodKind.Ordinary || !method.IsStatic
            || !method.Name.Equals("From", StringComparison.Ordinal)
            || method.ContainingType is not { } translated
            || !(translated.Name.EndsWith("ModuleEvent", StringComparison.Ordinal)
                || translated.Name.EndsWith("IntegrationEvent", StringComparison.Ordinal))
            || method.Parameters.Length == 0
            || !method.Parameters[0].Type.Name.EndsWith("DomainEvent", StringComparison.Ordinal))
        {
            return;
        }

        ReportForeignSources(context, declared, method.Parameters[0]);
        ReportUnpublishedFields(context, declared, translated);
    }

    /// <summary>Reports each outermost member access on a parameter other than the domain event.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="declared">The translator declaration under inspection.</param>
    /// <param name="domainEvent">The domain event parameter the translator may copy from.</param>
    private static void ReportForeignSources(
        SyntaxNodeAnalysisContext context, MethodDeclarationSyntax declared, IParameterSymbol domainEvent)
    {
        foreach (var access in declared.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
        {
            if (access.Parent is MemberAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax } parent
                && parent.Expression == access)
            {
                continue;
            }

            ExpressionSyntax current = access.Expression;
            while (current is MemberAccessExpressionSyntax inner)
            {
                current = inner.Expression;
            }

            if (current is IdentifierNameSyntax identifier
                && context.SemanticModel.GetSymbolInfo(identifier).Symbol is IParameterSymbol source
                && !SymbolEqualityComparer.Default.Equals(source, domainEvent))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2022, access.Name.GetLocation(), source.ContainingSymbol.ContainingType?.Name ?? string.Empty));
            }
        }
    }

    /// <summary>Reports each published field the translator creation leaves unassigned.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="declared">The translator declaration under inspection.</param>
    /// <param name="translated">The module or integration event type the translator builds.</param>
    private static void ReportUnpublishedFields(
        SyntaxNodeAnalysisContext context, MethodDeclarationSyntax declared, INamedTypeSymbol translated)
    {
        var creation = declared.DescendantNodes().OfType<ObjectCreationExpressionSyntax>()
            .FirstOrDefault(candidate => context.SemanticModel.GetSymbolInfo(candidate.Type).Symbol is INamedTypeSymbol built
                && SymbolEqualityComparer.Default.Equals(built, translated));
        if (creation is null)
        {
            return;
        }

        var published = translated.GetMembers().OfType<IPropertySymbol>()
            .Where(property => !property.IsStatic && !property.IsIndexer)
            .Select(property => property.Name)
            .ToList();

        if (creation.Initializer is { } initializer)
        {
            var assigned = new HashSet<string>(
                initializer.Expressions.OfType<AssignmentExpressionSyntax>()
                    .Select(assignment => assignment.Left is IdentifierNameSyntax name ? name.Identifier.ValueText : string.Empty),
                StringComparer.Ordinal);
            foreach (var field in published)
            {
                if (!assigned.Contains(field))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2022, creation.Type.GetLocation(), translated.Name));
                }
            }

            return;
        }

        if ((creation.ArgumentList?.Arguments.Count ?? 0) < published.Count)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2022, creation.Type.GetLocation(), translated.Name));
        }
    }

    /// <summary>Returns true when any syntax tree in the compilation declares a using alias directive.</summary>
    /// <param name="compilation">The compilation under inspection.</param>
    /// <returns>True when any tree contains a using alias; otherwise false.</returns>
    private static bool HasUsingAliases(Compilation compilation)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            if (tree.GetRoot() is CompilationUnitSyntax unit)
            {
                foreach (var directive in unit.Usings)
                {
                    if (directive.Alias is not null)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is the event mediator or an event publisher, by its simple name; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is the event mediator or an event publisher; otherwise false.</returns>
    private static bool IsPublisher(INamedTypeSymbol type) =>
        type.Name == "IEventMediator" || type.Name.EndsWith("EventPublisher", StringComparison.Ordinal);

    /// <summary>Returns true when the assembly holds the pipeline: the platform, or the Kernel; otherwise false.</summary>
    /// <param name="assemblyName">The compilation assembly name, or null when it has none.</param>
    /// <returns>True when the assembly name ends with the Platform or Kernel segment; otherwise false.</returns>
    private static bool IsPipelineAssembly(string? assemblyName) =>
        assemblyName is not null
        && (assemblyName.Equals("Platform", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Platform", StringComparison.Ordinal)
            || assemblyName.Equals("Kernel", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal));
}
