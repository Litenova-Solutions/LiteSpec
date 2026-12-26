using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Review;

/// <summary>The handler size and complexity signal: a handler class keeps its folder small, one method keeps one step, branching stays flat enough to read, mappings and context loaders in Application keep the same method budgets, and any other production class past one hundred lines splits.</summary>
/// <follows>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</follows>
internal static class HandlerSizeChecks
{
    /// <summary>
    ///     The most lines one handler class spans: a handler past one hundred lines carries steps
    ///     that belong in named helpers, collaborators or the use case folder beside it.
    /// </summary>
    internal const int MaxHandlerLines = 100;

    /// <summary>
    ///     The most lines one handler method spans: a method past forty-five lines carries more than one
    ///     step, so a step moves to a named helper the handler calls.
    /// </summary>
    internal const int MaxMethodLines = 45;

    /// <summary>
    ///     The highest cognitive complexity one handler method reaches: a method past ten
    ///     branch points nests decisions a reader cannot hold at once, so a branch moves to a
    ///     named helper the handler calls. Direct self-recursion counts one.
    /// </summary>
    internal const int MaxComplexity = 10;

    /// <summary>The source count past which the tree walk runs in parallel; at or below it the walk stays sequential.</summary>
    private const int ParallelThreshold = 16;

    /// <summary>Reports each handler class and method past its budget, each mappings or context loader method in Application past the method budgets, and each other production class past the same line budget, in file order.</summary>
    /// <param name="model">The loaded project model that holds the consumer configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.Layers.Covers("handler-size-limit", model.Config.Extensions))
        {
            return;
        }

        var trees = ReviewSources.Trees(model);

        if (trees.Count <= ParallelThreshold)
        {
            foreach (var source in trees)
            {
                CheckSource(source, findings);
            }

            return;
        }

        // Each source is judged into its own list in parallel, and the lists join in
        // source order, so the findings match the sequential walk exactly.
        var slots = new List<Finding>[trees.Count];

        Parallel.ForEach(
            Enumerable.Range(0, trees.Count),
            index =>
            {
                var local = new List<Finding>();
                CheckSource(trees[index], local);
                slots[index] = local;
            });

        foreach (var slot in slots)
        {
            findings.AddRange(slot);
        }
    }

    /// <summary>Reports each class in one source file past its budget.</summary>
    /// <param name="source">The file with its parsed tree.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSource(ReviewSources.ReviewSource source, List<Finding> findings)
    {
        foreach (var declared in source.Tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            var name = declared.Identifier.ValueText;

            if (GeneratedCode.HasGeneratedCodeAttribute(declared) || GeneratedCode.IsMigration(declared) || IsVariantSetTable(source.File))
            {
                continue;
            }

            if (!name.EndsWith("Handler", StringComparison.Ordinal))
            {
                ReportOversizeClass(source, declared, findings);

                if (IsMethodBudgetedClass(source.File, name))
                {
                    foreach (var method in declared.Members.OfType<MethodDeclarationSyntax>())
                    {
                        CheckMethod(source, name, method, findings);
                    }
                }

                continue;
            }

            var lines = LinesOf(source, declared);

            if (lines > MaxHandlerLines)
            {
                findings.Add(new Finding(
                    "handler-size-limit",
                    $"Handler '{name}' spans {lines} lines; split the use case folder so the handler keeps {MaxHandlerLines} or fewer.",
                    source.File,
                    LineOf(source, declared.Identifier),
                    null));
            }

            foreach (var method in declared.Members.OfType<MethodDeclarationSyntax>())
            {
                CheckMethod(source, name, method, findings);
            }
        }
    }

    /// <summary>Whether one class keeps the handler method budgets beside the handlers: a mappings or context loader class under an Application folder.</summary>
    /// <param name="file">The file path holding the class.</param>
    /// <param name="name">The class name as written.</param>
    /// <returns>True when the class is a mappings or context loader class in Application.</returns>
    private static bool IsMethodBudgetedClass(string file, string name)
    {
        if (!name.EndsWith("Mappings", StringComparison.Ordinal) && !name.EndsWith("ContextLoader", StringComparison.Ordinal))
        {
            return false;
        }

        var normalized = file.Replace('\\', '/');

        return normalized.Contains("/Application/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reports one production class outside the handlers past the line budget.</summary>
    /// <param name="source">The file with its parsed tree.</param>
    /// <param name="declared">The class declaration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void ReportOversizeClass(ReviewSources.ReviewSource source, ClassDeclarationSyntax declared, List<Finding> findings)
    {
        var name = declared.Identifier.ValueText;
        var lines = LinesOf(source, declared);

        if (lines <= MaxHandlerLines)
        {
            return;
        }

        findings.Add(new Finding(
            "class-size-limit",
            $"Class '{name}' spans {lines} lines; split the type so the class keeps {MaxHandlerLines} or fewer.",
            source.File,
            LineOf(source, declared.Identifier),
            null));
    }

    /// <summary>Whether the file holds a variant set data table: a file in a variant set project under a Rulebooks folder.</summary>
    /// <param name="file">The file path.</param>
    /// <returns>True when a Rulebooks folder holds the file in a three-segment product, area and variant project.</returns>
    private static bool IsVariantSetTable(string file)
    {
        var segments = file.Split('/', '\\');

        for (var index = 0; index + 2 < segments.Length; index++)
        {
            if (!segments[index].Equals("Rulebooks", StringComparison.Ordinal))
            {
                continue;
            }

            return IsSetProjectName(segments[index + 1]);
        }

        return false;
    }

    /// <summary>Whether the folder names a variant set project: three non-empty dot-separated segments, never a Contracts project.</summary>
    /// <param name="project">The project folder name.</param>
    /// <returns>True when the name holds a product, an area and a variant segment.</returns>
    private static bool IsSetProjectName(string project)
    {
        if (project.EndsWith(".Contracts", StringComparison.Ordinal))
        {
            return false;
        }

        var parts = project.Split('.');

        if (parts.Length != 3)
        {
            return false;
        }

        foreach (var part in parts)
        {
            if (part.Length == 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reports one budgeted method past the method line or complexity budget.</summary>
    /// <param name="source">The file with its parsed tree.</param>
    /// <param name="handler">The name of the class holding the method.</param>
    /// <param name="method">The method declaration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMethod(ReviewSources.ReviewSource source, string handler, MethodDeclarationSyntax method, List<Finding> findings)
    {
        var name = handler + "." + method.Identifier.ValueText;
        var line = LineOf(source, method.Identifier);
        var lines = LinesOf(source, method);

        if (lines > MaxMethodLines)
        {
            findings.Add(new Finding(
                "handler-size-limit",
                $"Method '{name}' spans {lines} lines; move a step of the method to a named helper.",
                source.File,
                line,
                null));
        }

        var complexity = ComplexityOf(method);

        if (complexity > MaxComplexity)
        {
            findings.Add(new Finding(
                "handler-size-limit",
                $"Method '{name}' reaches cognitive complexity {complexity}; flatten a branch of the method into a named helper.",
                source.File,
                line,
                null));
        }
    }

    /// <summary>The cognitive complexity of one method: one for each branch, loop, catch, ternary, switch, goto and logical run, plus the nesting each sits in, plus one for direct self-recursion. Lambdas and local functions nest their bodies one deeper without adding their own point.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>The complexity score of the method body, or zero when the method declares no body.</returns>
    private static int ComplexityOf(MethodDeclarationSyntax method)
    {
        var body = (SyntaxNode?)method.Body ?? method.ExpressionBody;

        if (body is null)
        {
            return 0;
        }

        var score = 0;
        Visit(body, 0, ref score);

        if (Recurses(method, body))
        {
            score++;
        }

        return score;
    }

    /// <summary>Adds the branch points of one node and its children at the nesting they sit in.</summary>
    /// <param name="node">The node under test.</param>
    /// <param name="nesting">How many branching ancestors the node sits in.</param>
    /// <param name="score">The running complexity score.</param>
    private static void Visit(SyntaxNode node, int nesting, ref int score)
    {
        switch (node)
        {
            case IfStatementSyntax ifNode:
                score += 1 + nesting;
                Visit(ifNode.Condition, nesting, ref score);
                Visit(ifNode.Statement, nesting + 1, ref score);

                if (ifNode.Else is not null)
                {
                    Visit(ifNode.Else, nesting, ref score);
                }

                return;

            case ElseClauseSyntax elseNode:
                if (elseNode.Statement is IfStatementSyntax elseIf)
                {
                    score += 1 + nesting;
                    Visit(elseIf.Condition, nesting, ref score);
                    Visit(elseIf.Statement, nesting + 1, ref score);

                    if (elseIf.Else is not null)
                    {
                        Visit(elseIf.Else, nesting, ref score);
                    }
                }
                else
                {
                    score += 1;
                    Visit(elseNode.Statement, nesting + 1, ref score);
                }

                return;

            case ConditionalExpressionSyntax conditional:
                score += 1 + nesting;
                Visit(conditional.Condition, nesting, ref score);
                Visit(conditional.WhenTrue, nesting + 1, ref score);
                Visit(conditional.WhenFalse, nesting + 1, ref score);
                return;

            case SwitchStatementSyntax switchNode:
                score += 1 + nesting;
                Visit(switchNode.Expression, nesting, ref score);

                foreach (var section in switchNode.Sections)
                {
                    Visit(section, nesting + 1, ref score);
                }

                return;

            case SwitchExpressionSyntax switchExpression:
                score += 1 + nesting;
                Visit(switchExpression.GoverningExpression, nesting, ref score);

                foreach (var arm in switchExpression.Arms)
                {
                    Visit(arm, nesting + 1, ref score);
                }

                return;

            case ForStatementSyntax forNode:
                score += 1 + nesting;
                VisitChildren(forNode, nesting + 1, ref score);
                return;

            case ForEachStatementSyntax forEach:
                score += 1 + nesting;
                VisitChildren(forEach, nesting + 1, ref score);
                return;

            case ForEachVariableStatementSyntax forEachVariable:
                score += 1 + nesting;
                VisitChildren(forEachVariable, nesting + 1, ref score);
                return;

            case WhileStatementSyntax whileNode:
                score += 1 + nesting;
                VisitChildren(whileNode, nesting + 1, ref score);
                return;

            case DoStatementSyntax doNode:
                score += 1 + nesting;
                VisitChildren(doNode, nesting + 1, ref score);
                return;

            case CatchClauseSyntax catchNode:
                score += 1 + nesting;
                VisitChildren(catchNode, nesting + 1, ref score);
                return;

            case AnonymousFunctionExpressionSyntax:
            case LocalFunctionStatementSyntax:
                VisitChildren(node, nesting + 1, ref score);
                return;

            case GotoStatementSyntax:
                score += 1;
                return;

            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression):
                if (binary.Parent is not BinaryExpressionSyntax parent
                    || (!parent.IsKind(SyntaxKind.LogicalAndExpression) && !parent.IsKind(SyntaxKind.LogicalOrExpression))
                    || parent.Kind() != binary.Kind())
                {
                    score += 1;
                }

                VisitChildren(node, nesting, ref score);
                return;

            default:
                VisitChildren(node, nesting, ref score);
                return;
        }
    }

    /// <summary>Adds the branch points of each child of one node at the nesting they sit in.</summary>
    /// <param name="node">The node whose children are visited.</param>
    /// <param name="nesting">How many branching ancestors the children sit in.</param>
    /// <param name="score">The running complexity score.</param>
    private static void VisitChildren(SyntaxNode node, int nesting, ref int score)
    {
        foreach (var child in node.ChildNodes())
        {
            Visit(child, nesting, ref score);
        }
    }

    /// <summary>Whether the method calls itself by its own name, qualified or not.</summary>
    /// <param name="method">The method declaration whose name is sought.</param>
    /// <param name="body">The method body.</param>
    /// <returns>True when the body invokes the method itself.</returns>
    private static bool Recurses(MethodDeclarationSyntax method, SyntaxNode body)
    {
        var name = method.Identifier.ValueText;

        if (name.Length == 0)
        {
            return false;
        }

        return body.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(call =>
            (call.Expression is IdentifierNameSyntax identifier && identifier.Identifier.ValueText.Equals(name, StringComparison.Ordinal))
            || (call.Expression is MemberAccessExpressionSyntax access && access.Name.Identifier.ValueText.Equals(name, StringComparison.Ordinal)));
    }

    /// <summary>The lines one declaration spans, from its first to its last line.</summary>
    /// <param name="source">The file with its parsed tree.</param>
    /// <param name="node">The declaration.</param>
    /// <returns>The 1-based line count the declaration spans.</returns>
    private static int LinesOf(ReviewSources.ReviewSource source, SyntaxNode node)
    {
        var span = source.Tree.GetLineSpan(node.Span);

        return span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
    }

    /// <summary>The 1-based line of one declaration name.</summary>
    /// <param name="source">The file with its parsed tree.</param>
    /// <param name="name">The declaration name token.</param>
    /// <returns>The 1-based line of the name.</returns>
    private static int LineOf(ReviewSources.ReviewSource source, SyntaxToken name) =>
        source.Tree.GetLineSpan(name.Span).StartLinePosition.Line + 1;
}
