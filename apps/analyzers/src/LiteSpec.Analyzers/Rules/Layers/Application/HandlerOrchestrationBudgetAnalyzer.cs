using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2100: enforces upper-bound statement, complexity, and loop budgets on command and query handlers.</summary>
/// <follows>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerOrchestrationBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>Maximum executable statements allowed in a command or query handler entry method.</summary>
    private const int MaxStatements = 20;

    /// <summary>Maximum cyclomatic complexity allowed in a command or query handler entry method.</summary>
    private const int MaxCyclomaticComplexity = 4;

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2100);

    /// <inheritdoc />
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application;

    /// <inheritdoc />
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one command or query handler against thin orchestration budgets.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !scope.AppliesTo(type) || !IsCommandOrQueryHandler(type))
        {
            return;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath ?? string.Empty;
            if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (reference.GetSyntax(context.CancellationToken) is not ClassDeclarationSyntax declaration)
            {
                continue;
            }

            foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
            {
                if (method.Identifier.ValueText is not ("HandleAsync" or "ExecuteAsync" or "StreamAsync"))
                {
                    continue;
                }

                var loop = method.DescendantNodes().FirstOrDefault(IsLoopSyntax);
                if (loop is not null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2100,
                        loop.GetLocation(),
                        type.Name,
                        "contains an imperative loop inside " + method.Identifier.ValueText));
                    continue;
                }

                var statements = CountStatements(method);
                if (statements > MaxStatements)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2100,
                        method.Identifier.GetLocation(),
                        type.Name,
                        "declares " + statements + " statements in " + method.Identifier.ValueText + " (maximum " + MaxStatements + ")"));
                    continue;
                }

                var complexity = ComputeCyclomaticComplexity(method);
                if (complexity > MaxCyclomaticComplexity)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2100,
                        method.Identifier.GetLocation(),
                        type.Name,
                        "has cyclomatic complexity " + complexity + " in " + method.Identifier.ValueText + " (maximum " + MaxCyclomaticComplexity + ")"));
                }
            }
        }
    }

    /// <summary>Returns true when <paramref name="type"/> implements LiteBus command, query, or stream-query handler interfaces.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True when the type is a command or query handler.</returns>
    private static bool IsCommandOrQueryHandler(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(iface =>
            iface.Name is "ICommandHandler" or "IQueryHandler" or "IStreamQueryHandler");

    /// <summary>Returns true when <paramref name="node"/> is a loop statement.</summary>
    /// <param name="node">The syntax node.</param>
    /// <returns>True for for, foreach, while, or do loops.</returns>
    private static bool IsLoopSyntax(SyntaxNode node) =>
        node is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax;

    /// <summary>Counts executable statements inside a method body or expression body.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>The statement count.</returns>
    private static int CountStatements(MethodDeclarationSyntax method)
    {
        if (method.Body is not null)
        {
            return method.Body.Statements
                .SelectMany(statement => statement.DescendantNodesAndSelf())
                .OfType<StatementSyntax>()
                .Count(statement => statement is not BlockSyntax);
        }

        return method.ExpressionBody is null ? 0 : 1;
    }

    /// <summary>Computes cyclomatic complexity for one handler method.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>The cyclomatic complexity score.</returns>
    private static int ComputeCyclomaticComplexity(MethodDeclarationSyntax method)
    {
        var decisions = method.DescendantNodes().Count(node =>
            node is IfStatementSyntax
                or ConditionalExpressionSyntax
                or SwitchExpressionArmSyntax
                or CaseSwitchLabelSyntax
                or CasePatternSwitchLabelSyntax
                or CatchClauseSyntax
            || (node is BinaryExpressionSyntax binary
                && (binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression))));

        return 1 + decisions;
    }
}
