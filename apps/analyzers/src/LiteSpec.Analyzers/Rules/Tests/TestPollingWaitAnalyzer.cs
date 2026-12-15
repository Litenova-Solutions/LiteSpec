using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4006: a test file waits by sleeping or polling instead of draining deterministically.</summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestPollingWaitAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4006);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the test polling wait analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationAction(c => Analyze(c, scope), OperationKind.Invocation);
    }

    /// <summary>Analyzes the invocation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(OperationAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Operation.Syntax?.SyntaxTree))
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        if (IsPollingWhenAny(invocation))
        {
            var whenAnyTest = context.ContainingSymbol?.Name ?? string.Empty;
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4006, InvocationLocation(invocation), whenAnyTest, "Task.WhenAny"));
            return;
        }

        var call = PollingWaitCall(invocation.TargetMethod);
        if (call is null)
        {
            return;
        }

        var test = context.ContainingSymbol?.Name ?? string.Empty;
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS4006, InvocationLocation(invocation), test, call));
    }

    /// <summary>Returns the name of the polling or sleep wait the method performs, or null when it performs none.</summary>
    /// <param name="target">The method the invocation calls.</param>
    /// <returns>The call name to report, or null when the method is no polling or sleep wait.</returns>
    private static string? PollingWaitCall(IMethodSymbol target)
    {
        var containing = target.ContainingType?.Name ?? string.Empty;
        var name = target.Name;
        if (containing == "Task" && name == "Delay")
        {
            return "Task.Delay";
        }

        if (containing == "Thread" && (name == "Sleep" || name == "SpinWait"))
        {
            return "Thread." + name;
        }

        if (containing == "SpinWait")
        {
            return "SpinWait." + name;
        }

        if (name == "EventuallyAsync" || IsPollAsyncName(name))
        {
            return containing.Length == 0 ? name : containing + "." + name;
        }

        return null;
    }

    /// <summary>
    ///     Returns true when the invocation is a Task.WhenAny timeout or polling wait: it
    ///     races a Task.Delay, or it races inside a loop that retries until a condition holds.
    ///     A WhenAny outside a loop with no delay races two tasks to first completion.
    /// </summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the invocation polls by racing tasks; otherwise false.</returns>
    private static bool IsPollingWhenAny(IInvocationOperation invocation)
    {
        var target = invocation.TargetMethod;
        if (target.ContainingType?.Name != "Task" || target.Name != "WhenAny")
        {
            return false;
        }

        if (invocation.Syntax is InvocationExpressionSyntax call)
        {
            foreach (var inner in call.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (inner.Expression is MemberAccessExpressionSyntax access
                    && access.Name.Identifier.ValueText == "Delay")
                {
                    return true;
                }
            }
        }

        for (var node = invocation.Syntax.Parent; node is not null; node = node.Parent)
        {
            if (node is ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax or ForEachStatementSyntax)
            {
                return true;
            }

            if (node is MethodDeclarationSyntax or LocalFunctionStatementSyntax or ConstructorDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Returns true when the name opens with Poll and closes with Async; otherwise false.</summary>
    /// <param name="name">The name to convert or match.</param>
    /// <returns>True when the name is a Poll Async name; otherwise false.</returns>
    private static bool IsPollAsyncName(string name) =>
        name.StartsWith("Poll", StringComparison.Ordinal)
        && name.EndsWith("Async", StringComparison.Ordinal);

    /// <summary>Returns the location.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The location.</returns>
    private static Location InvocationLocation(IInvocationOperation invocation) =>
        invocation.Syntax switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } => access.Name.GetLocation(),
            InvocationExpressionSyntax { Expression: IdentifierNameSyntax identifier } => identifier.GetLocation(),
            _ => invocation.Syntax.GetLocation(),
        };
}
