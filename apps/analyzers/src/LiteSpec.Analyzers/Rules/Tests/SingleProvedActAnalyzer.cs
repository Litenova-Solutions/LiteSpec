using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4003: a scenario When phase executes at most one proved act.</summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SingleProvedActAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4003);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the single proved act analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxTreeAction(tree => Analyze(tree, scope));
    }

    /// <summary>Analyzes the void.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SyntaxTreeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Tree) || IsProcessFile(context.Tree.FilePath))
        {
            return;
        }

        var root = context.Tree.GetRoot(context.CancellationToken);
        var helpers = HelperMethodsByName(root);
        foreach (var node in root.DescendantNodes())
        {
            if (node is not InvocationExpressionSyntax call)
            {
                continue;
            }

            var phase = WhenPhase(call);
            if (phase is null)
            {
                continue;
            }

            var (location, lambdas) = phase.Value;
            var count = 0;
            foreach (var lambda in lambdas)
            {
                count += CountProvedActs(lambda, helpers);
            }

            if (count > 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS4003, location, TestNameOf(call), count));
            }
        }
    }

    /// <summary>Returns the When phase location and lambdas of the call, or null when the call is no When phase.</summary>
    /// <param name="call">The invocation under inspection.</param>
    /// <returns>The phase location and its lambdas, or null when the call opens no When phase.</returns>
    private static (Location Location, List<LambdaExpressionSyntax> Lambdas)? WhenPhase(InvocationExpressionSyntax call)
    {
        var name = InvokedName(call.Expression);
        if (name is not null && name.Identifier.ValueText == "When")
        {
            return (name.GetLocation(), LambdaArguments(call));
        }

        foreach (var argument in call.ArgumentList.Arguments)
        {
            if (argument.NameColon is not null
                && argument.NameColon.Name.Identifier.ValueText.Equals("when", StringComparison.OrdinalIgnoreCase)
                && argument.Expression is LambdaExpressionSyntax lambda)
            {
                return (argument.NameColon.Name.GetLocation(), [lambda]);
            }
        }

        return null;
    }

    /// <summary>Returns true when the call opens a When phase; otherwise false.</summary>
    /// <param name="call">The invocation under inspection.</param>
    /// <returns>True when the call opens a When phase; otherwise false.</returns>
    private static bool IsWhenPhaseCall(InvocationExpressionSyntax call) => WhenPhase(call) is not null;

    /// <summary>Collects the lambda arguments the call passes.</summary>
    /// <param name="call">The invocation under inspection.</param>
    /// <returns>The lambda arguments of the call.</returns>
    private static List<LambdaExpressionSyntax> LambdaArguments(InvocationExpressionSyntax call)
    {
        var lambdas = new List<LambdaExpressionSyntax>();
        foreach (var argument in call.ArgumentList.Arguments)
        {
            if (argument.Expression is LambdaExpressionSyntax lambda)
            {
                lambdas.Add(lambda);
            }
        }

        return lambdas;
    }

    /// <summary>
    ///     Counts the proved acts one When lambda sends or queries, directly or through a helper
    ///     method or local function declared in the same file, so hiding two sends behind one
    ///     helper call still counts as two proved acts.
    /// </summary>
    /// <param name="lambda">The When lambda under inspection.</param>
    /// <param name="helpers">The helper methods and local functions declared in the file, by invoked name.</param>
    /// <returns>The number of proved acts in the lambda.</returns>
    private static int CountProvedActs(
        LambdaExpressionSyntax lambda,
        Dictionary<string, List<SyntaxNode>> helpers)
    {
        var count = 0;
        var active = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in lambda.DescendantNodes(DescendInto))
        {
            if (node is InvocationExpressionSyntax call)
            {
                count += ActsOf(call, helpers, active);
            }
        }

        return count;
    }

    /// <summary>Counts the proved acts one invocation performs, directly or through the helpers it calls.</summary>
    /// <param name="call">The invocation under inspection.</param>
    /// <param name="helpers">The helper methods and local functions declared in the file, by invoked name.</param>
    /// <param name="active">The helper names currently being traced, used to stop a helper that calls itself.</param>
    /// <returns>The number of proved acts the invocation performs.</returns>
    private static int ActsOf(
        InvocationExpressionSyntax call,
        Dictionary<string, List<SyntaxNode>> helpers,
        HashSet<string> active)
    {
        if (IsProvedAct(call))
        {
            return 1;
        }

        var name = InvokedName(call.Expression);
        if (name is null
            || !helpers.TryGetValue(name.Identifier.ValueText, out var bodies)
            || !active.Add(name.Identifier.ValueText))
        {
            return 0;
        }

        try
        {
            var count = 0;
            foreach (var body in bodies)
            {
                count += CountHelperActs(body, helpers, active);
            }

            return count;
        }
        finally
        {
            active.Remove(name.Identifier.ValueText);
        }
    }

    /// <summary>Counts the proved acts one helper body sends or queries, through helpers it calls.</summary>
    /// <param name="declaration">The helper method or local function declaration under inspection.</param>
    /// <param name="helpers">The helper methods and local functions declared in the file, by invoked name.</param>
    /// <param name="active">The helper names currently being traced, used to stop a helper that calls itself.</param>
    /// <returns>The number of proved acts in the helper body.</returns>
    private static int CountHelperActs(
        SyntaxNode declaration,
        Dictionary<string, List<SyntaxNode>> helpers,
        HashSet<string> active)
    {
        SyntaxNode? body = declaration switch
        {
            MethodDeclarationSyntax method => (SyntaxNode?)method.Body ?? method.ExpressionBody,
            LocalFunctionStatementSyntax localFunction => (SyntaxNode?)localFunction.Body ?? localFunction.ExpressionBody,
            _ => null,
        };
        if (body is null)
        {
            return 0;
        }

        var count = 0;
        foreach (var node in body.DescendantNodes(DescendInto))
        {
            if (node is InvocationExpressionSyntax call)
            {
                count += ActsOf(call, helpers, active);
            }
        }

        return count;
    }

    /// <summary>Collects the methods and local functions a file declares, by invoked name.</summary>
    /// <param name="root">The root node of the tree under inspection.</param>
    /// <returns>The declarations by invoked name, in source order.</returns>
    private static Dictionary<string, List<SyntaxNode>> HelperMethodsByName(SyntaxNode root)
    {
        var helpers = new Dictionary<string, List<SyntaxNode>>(StringComparer.Ordinal);
        foreach (var node in root.DescendantNodes())
        {
            string? name = node switch
            {
                MethodDeclarationSyntax method => method.Identifier.ValueText,
                LocalFunctionStatementSyntax localFunction => localFunction.Identifier.ValueText,
                _ => null,
            };
            if (name is null)
            {
                continue;
            }

            if (!helpers.TryGetValue(name, out var bodies))
            {
                bodies = [];
                helpers.Add(name, bodies);
            }

            bodies.Add(node);
        }

        return helpers;
    }

    /// <summary>Returns true when the walk may descend into the node: a nested When phase counts on its own, and a local function counts only through the calls that reach it; otherwise false.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <returns>True when the walk may descend into the node; otherwise false.</returns>
    private static bool DescendInto(SyntaxNode node) =>
        node is not LocalFunctionStatementSyntax
        && (node is not InvocationExpressionSyntax call || !IsWhenPhaseCall(call));

    /// <summary>Returns true when the invocation sends a command or query; otherwise false.</summary>
    /// <param name="call">The invocation under inspection.</param>
    /// <returns>True when the invocation sends a command or query; otherwise false.</returns>
    private static bool IsProvedAct(InvocationExpressionSyntax call)
    {
        var name = InvokedName(call.Expression);
        return name is not null && name.Identifier.ValueText is "SendAsync" or "TrySendAsync" or "QueryAsync" or "TryQueryAsync" or "Send" or "Query";
    }

    /// <summary>Returns the name the expression invokes, or null when it invokes no simple name; otherwise null.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The invoked simple name, or null when the expression has none.</returns>
    private static SimpleNameSyntax? InvokedName(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier,
        GenericNameSyntax generic => generic,
        MemberAccessExpressionSyntax member => member.Name,
        MemberBindingExpressionSyntax binding => binding.Name,
        _ => null,
    };

    /// <summary>Returns the name of the test or type holding the node.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <returns>The enclosing method, local function, or type name.</returns>
    private static string TestNameOf(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            switch (ancestor)
            {
                case MethodDeclarationSyntax method:
                    return method.Identifier.ValueText;
                case LocalFunctionStatementSyntax localFunction:
                    return localFunction.Identifier.ValueText;
                case ConstructorDeclarationSyntax constructor:
                    return constructor.Identifier.ValueText;
                case TypeDeclarationSyntax type:
                    return type.Identifier.ValueText;
            }
        }

        return "Scenario";
    }

    /// <summary>Returns true when the file stands in a process folder, where a saga When may send more than once; otherwise false.</summary>
    /// <param name="path">The file path supplied for the check.</param>
    /// <returns>True when a path segment names the process folder; otherwise false.</returns>
    private static bool IsProcessFile(string path)
    {
        foreach (var segment in path.Split('/', '\\'))
        {
            if (segment.Equals("process", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("processes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
