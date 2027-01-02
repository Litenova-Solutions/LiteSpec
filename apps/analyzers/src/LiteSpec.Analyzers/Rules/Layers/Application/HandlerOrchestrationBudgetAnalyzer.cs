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

/// <summary>LS2100: enforces upper-bound statement, complexity, loop, and private-helper budgets on command and query handlers.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerOrchestrationBudgetAnalyzer : LayerAnalyzer
{
    /// <summary>Maximum executable statements allowed in a command or query handler orchestration budget.</summary>
    private const int MaxStatements = 20;

    /// <summary>Maximum cyclomatic complexity allowed in a command or query handler orchestration budget.</summary>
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
        context.RegisterSyntaxNodeAction(c => AnalyzeClass(c, scope), SyntaxKind.ClassDeclaration);
    }

    /// <summary>Analyzes one command or query handler class against thin orchestration budgets.</summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="scope">The layer file scope.</param>
    private static void AnalyzeClass(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        var tree = context.Node.SyntaxTree;
        var path = tree.FilePath ?? string.Empty;
        if (!scope.AppliesTo(tree)
            || path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var declaration = (ClassDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not INamedTypeSymbol type
            || type.TypeKind != TypeKind.Class)
        {
            return;
        }

        var isCommandHandler = IsCommandHandler(type);
        var isQueryHandler = !isCommandHandler && IsQueryHandler(type);
        if (!isCommandHandler && !isQueryHandler)
        {
            return;
        }

        var methods = declaration.Members.OfType<MethodDeclarationSyntax>().ToArray();
        var combinedCommandStatements = 0;
        var combinedCommandDecisions = 0;
        MethodDeclarationSyntax? primaryEntry = null;
        var reportedEntryViolation = false;

        foreach (var method in methods)
        {
            var isEntry = IsEntryMethod(method.Identifier.ValueText);
            if (isEntry && primaryEntry is null)
            {
                primaryEntry = method;
            }

            var loop = method.DescendantNodes().FirstOrDefault(IsLoopSyntax);
            if (loop is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2100,
                    loop.GetLocation(),
                    type.Name,
                    "contains an imperative loop inside " + method.Identifier.ValueText));
                if (isEntry)
                {
                    reportedEntryViolation = true;
                }

                continue;
            }

            var statements = CountStatements(method);
            var decisions = CountDecisions(method);

            if (isEntry)
            {
                if (statements > MaxStatements)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2100,
                        method.Identifier.GetLocation(),
                        type.Name,
                        "declares " + statements + " statements in " + method.Identifier.ValueText + " (maximum " + MaxStatements + ")"));
                    reportedEntryViolation = true;
                    continue;
                }

                var complexity = 1 + decisions;
                if (complexity > MaxCyclomaticComplexity)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2100,
                        method.Identifier.GetLocation(),
                        type.Name,
                        "has cyclomatic complexity " + complexity + " in " + method.Identifier.ValueText + " (maximum " + MaxCyclomaticComplexity + ")"));
                    reportedEntryViolation = true;
                    continue;
                }

                if (isCommandHandler)
                {
                    combinedCommandStatements += statements;
                    combinedCommandDecisions += decisions;
                }

                continue;
            }

            var methodSymbol = context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken);
            var unwrappedReturn = methodSymbol is not null ? UnwrapReturnType(methodSymbol.ReturnType) : null;

            if (isCommandHandler)
            {
                if (unwrappedReturn is not null && IsModuleDomainType(unwrappedReturn))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2100,
                        method.Identifier.GetLocation(),
                        type.Name,
                        "declares Domain-assembly helper '" + method.Identifier.ValueText + "' returning '" + unwrappedReturn.Name + "'"));
                    continue;
                }

                if (IsPureOutwardProjectionHelper(method, methodSymbol, unwrappedReturn))
                {
                    continue;
                }

                combinedCommandStatements += statements;
                combinedCommandDecisions += decisions;
            }
            else if (isQueryHandler && !IsPureOutwardProjectionHelper(method, methodSymbol, unwrappedReturn))
            {
                if (statements > MaxStatements)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2100,
                        method.Identifier.GetLocation(),
                        type.Name,
                        "declares " + statements + " statements in helper " + method.Identifier.ValueText + " (maximum " + MaxStatements + ")"));
                    continue;
                }

                var helperComplexity = 1 + decisions;
                if (helperComplexity > MaxCyclomaticComplexity)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2100,
                        method.Identifier.GetLocation(),
                        type.Name,
                        "has cyclomatic complexity " + helperComplexity + " in helper " + method.Identifier.ValueText + " (maximum " + MaxCyclomaticComplexity + ")"));
                }
            }
        }

        if (!isCommandHandler || reportedEntryViolation || primaryEntry is null)
        {
            return;
        }

        if (combinedCommandStatements > MaxStatements)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2100,
                primaryEntry.Identifier.GetLocation(),
                type.Name,
                "declares " + combinedCommandStatements + " combined statements across " + primaryEntry.Identifier.ValueText + " and private helpers (maximum " + MaxStatements + ")"));
            return;
        }

        var combinedComplexity = 1 + combinedCommandDecisions;
        if (combinedComplexity > MaxCyclomaticComplexity)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2100,
                primaryEntry.Identifier.GetLocation(),
                type.Name,
                "has combined cyclomatic complexity " + combinedComplexity + " across " + primaryEntry.Identifier.ValueText + " and private helpers (maximum " + MaxCyclomaticComplexity + ")"));
        }
    }

    /// <summary>Returns true when <paramref name="type"/> implements LiteBus command handler interfaces.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True when the type is a command handler.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(static iface => iface.Name == "ICommandHandler");

    /// <summary>Returns true when <paramref name="type"/> implements LiteBus query or stream-query handler interfaces.</summary>
    /// <param name="type">The named type symbol.</param>
    /// <returns>True when the type is a query handler.</returns>
    private static bool IsQueryHandler(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(static iface => iface.Name is "IQueryHandler" or "IStreamQueryHandler");

    /// <summary>Returns true when <paramref name="methodName"/> is a handler entry point.</summary>
    /// <param name="methodName">The declared method identifier.</param>
    /// <returns>True for HandleAsync, ExecuteAsync, or StreamAsync.</returns>
    private static bool IsEntryMethod(string methodName) =>
        methodName is "HandleAsync" or "ExecuteAsync" or "StreamAsync";

    /// <summary>Returns true when <paramref name="node"/> is an imperative loop statement.</summary>
    /// <param name="node">The syntax node.</param>
    /// <returns>True for for, foreach, while, or do loops.</returns>
    private static bool IsLoopSyntax(SyntaxNode node) =>
        node is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax;

    /// <summary>Returns true when a private helper only performs pure outward DTO projection without if-branching or throws.</summary>
    /// <param name="method">The helper syntax declaration.</param>
    /// <param name="symbol">The resolved method symbol, if any.</param>
    /// <param name="unwrappedReturn">The unwrapped return type symbol, if any.</param>
    /// <returns>True when the helper is a pure outward projection mapper.</returns>
    private static bool IsPureOutwardProjectionHelper(
        MethodDeclarationSyntax method,
        IMethodSymbol? symbol,
        ITypeSymbol? unwrappedReturn)
    {
        if (symbol is null || symbol.IsAsync || unwrappedReturn is null)
        {
            return false;
        }

        if (IsModuleDomainType(unwrappedReturn))
        {
            return false;
        }

        if (method.DescendantNodes().Any(static n => n is IfStatementSyntax))
        {
            return false;
        }

        foreach (var throwNode in method.DescendantNodes())
        {
            if (throwNode is ThrowStatementSyntax or ThrowExpressionSyntax)
            {
                if (!throwNode.ToString().Contains("UnreachableException", StringComparison.Ordinal))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Unwraps async, collection, and nullable wrappers to reach the core returned element type.</summary>
    /// <param name="type">The declared return type.</param>
    /// <returns>The unwrapped element type.</returns>
    private static ITypeSymbol UnwrapReturnType(ITypeSymbol type)
    {
        var current = type;
        while (true)
        {
            if (current is IArrayTypeSymbol array)
            {
                current = array.ElementType;
                continue;
            }

            if (current is INamedTypeSymbol named && named.TypeArguments.Length == 1)
            {
                var name = named.Name;
                if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
                    || name is "Task" or "ValueTask" or "IReadOnlyList" or "IReadOnlyCollection" or "IList" or "List" or "IEnumerable" or "IAsyncEnumerable" or "ImmutableArray")
                {
                    current = named.TypeArguments[0];
                    continue;
                }
            }

            return current;
        }
    }

    /// <summary>Returns true when <paramref name="type"/> sits inside a module's Domain namespace (excluding shared Kernel primitives).</summary>
    /// <param name="type">The unwrapped type symbol.</param>
    /// <returns>True when the type belongs to a module Domain namespace.</returns>
    private static bool IsModuleDomainType(ITypeSymbol type)
    {
        if (type.ContainingNamespace is null || type.ContainingNamespace.IsGlobalNamespace)
        {
            return false;
        }

        var hasDomain = false;
        for (var ns = type.ContainingNamespace; ns is not null && !ns.IsGlobalNamespace; ns = ns.ContainingNamespace)
        {
            if (ns.Name.Equals("Kernel", StringComparison.Ordinal))
            {
                return false;
            }

            if (ns.Name.Equals("Domain", StringComparison.Ordinal))
            {
                hasDomain = true;
            }
        }

        return hasDomain;
    }

    /// <summary>Counts executable statements inside a method body or expression body.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>The statement count.</returns>
    private static int CountStatements(MethodDeclarationSyntax method)
    {
        if (method.Body is not null)
        {
            return method.Body.Statements
                .SelectMany(static statement => statement.DescendantNodesAndSelf())
                .OfType<StatementSyntax>()
                .Count(static statement => statement is not BlockSyntax);
        }

        return method.ExpressionBody is null ? 0 : 1;
    }

    /// <summary>Counts cyclomatic decision points inside one method.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>The decision point count.</returns>
    private static int CountDecisions(MethodDeclarationSyntax method) =>
        method.DescendantNodes().Count(static node =>
            node is IfStatementSyntax
                or ConditionalExpressionSyntax
                or SwitchExpressionArmSyntax
                or CaseSwitchLabelSyntax
                or CasePatternSwitchLabelSyntax
                or CatchClauseSyntax
            || (node is BinaryExpressionSyntax binary
                && (binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression))));
}
