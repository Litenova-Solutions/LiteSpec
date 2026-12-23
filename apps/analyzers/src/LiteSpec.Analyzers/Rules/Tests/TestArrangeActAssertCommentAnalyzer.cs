using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4010: a test method marks its Arrange, Act, and Assert phases with single-line comments in ascending source order.</summary>
/// <follows>litespec/packs/dotnet/testing#mark-arrange-act-assert-in-every-test</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestArrangeActAssertCommentAnalyzer : LayerAnalyzer
{
    /// <summary>Matches one phase comment, such as // Arrange, // Act, or // Assert, alone or followed by a colon or a dash.</summary>
    private static readonly Regex PhaseComment = new(
        @"^//\s*(Arrange|Act|Assert)(?:\s*$|\s*[:\-])",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4010);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the test Arrange Act Assert comment analyzer rule
    ///     with the compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(c => Analyze(c, scope), SyntaxKind.MethodDeclaration);
    }

    /// <summary>Reports a Fact or Theory method that misses a phase comment or places the phase comments out of order.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Node.SyntaxTree))
        {
            return;
        }

        var method = (MethodDeclarationSyntax)context.Node;
        SyntaxNode? body = method.Body is not null ? method.Body : method.ExpressionBody;
        if (body is null)
        {
            return;
        }

        if (IsGeneratedFile(context.Node.SyntaxTree))
        {
            return;
        }

        var symbol = context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken) as IMethodSymbol;
        if (symbol is null
            || IsGeneratedMethod(symbol)
            || HasAttribute(symbol, "Scenario")
            || !HasFactOrTheoryAttribute(symbol)
            || IsDeclarativeScenarioRun(body))
        {
            return;
        }

        var localFunctionSpans = new List<(int Start, int End)>();
        foreach (var node in body.DescendantNodes())
        {
            if (node is LocalFunctionStatementSyntax localFunction)
            {
                localFunctionSpans.Add((localFunction.SpanStart, localFunction.Span.End));
            }
        }

        var hasArrange = false;
        var hasAct = false;
        var hasAssert = false;
        var highestPhase = -1;
        var outOfOrder = false;
        int? actCommentEnd = null;
        int? assertCommentStart = null;
        int? assertCommentEnd = null;
        foreach (var trivia in body.DescendantTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                continue;
            }

            var insideLocalFunction = false;
            foreach (var (start, end) in localFunctionSpans)
            {
                if (trivia.SpanStart >= start && trivia.Span.End <= end)
                {
                    insideLocalFunction = true;
                    break;
                }
            }

            if (insideLocalFunction)
            {
                continue;
            }

            var match = PhaseComment.Match(trivia.ToString().Trim());
            if (!match.Success)
            {
                continue;
            }

            int phase;
            if (match.Groups[1].Value == "Arrange")
            {
                hasArrange = true;
                phase = 0;
            }
            else if (match.Groups[1].Value == "Act")
            {
                hasAct = true;
                phase = 1;
                actCommentEnd ??= trivia.Span.End;
            }
            else
            {
                hasAssert = true;
                phase = 2;
                assertCommentStart ??= trivia.SpanStart;
                assertCommentEnd ??= trivia.Span.End;
            }

            if (phase < highestPhase)
            {
                outOfOrder = true;
            }

            if (phase > highestPhase)
            {
                highestPhase = phase;
            }
        }

        var missing = new List<string>();
        if (!hasArrange)
        {
            missing.Add("// Arrange");
        }

        if (!hasAct)
        {
            missing.Add("// Act");
        }

        if (!hasAssert)
        {
            missing.Add("// Assert");
        }

        if (missing.Count > 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4010,
                method.Identifier.GetLocation(),
                method.Identifier.ValueText,
                "is missing required phase comment(s): " + string.Join(", ", missing)));
            return;
        }

        if (outOfOrder)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4010,
                method.Identifier.GetLocation(),
                method.Identifier.ValueText,
                "places // Arrange, // Act, and // Assert comments out of order"));
            return;
        }

        if (actCommentEnd is { } actEnd
            && assertCommentStart is { } assertStart
            && !HasActBetween(body, localFunctionSpans, actEnd, assertStart))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4010,
                method.Identifier.GetLocation(),
                method.Identifier.ValueText,
                "places no act between the // Act and // Assert comments"));
        }

        if (assertCommentEnd is { } assertEnd
            && !HasAssertionAfter(body, localFunctionSpans, assertEnd))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4010,
                method.Identifier.GetLocation(),
                method.Identifier.ValueText,
                "places no assertion after the // Assert comment"));
        }
    }

    /// <summary>Returns true when a statement opens the local function span; otherwise false.</summary>
    /// <param name="spans">The local function spans of the method body.</param>
    /// <param name="start">The start offset under test.</param>
    /// <param name="end">The end offset under test.</param>
    /// <returns>True when the offsets sit inside a local function; otherwise false.</returns>
    private static bool InsideLocalFunction(List<(int Start, int End)> spans, int start, int end)
    {
        foreach (var (spanStart, spanEnd) in spans)
        {
            if (start >= spanStart && end <= spanEnd)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when an expression statement acts between the Act and Assert comments; otherwise false.</summary>
    /// <param name="body">The method body under inspection.</param>
    /// <param name="localFunctionSpans">The local function spans of the method body.</param>
    /// <param name="actEnd">The offset where the Act comment ends.</param>
    /// <param name="assertStart">The offset where the Assert comment starts.</param>
    /// <returns>True when at least one act statement sits between the comments; otherwise false.</returns>
    private static bool HasActBetween(
        SyntaxNode body,
        List<(int Start, int End)> localFunctionSpans,
        int actEnd,
        int assertStart)
    {
        foreach (var statement in body.DescendantNodes().OfType<StatementSyntax>())
        {
            if (statement is BlockSyntax or EmptyStatementSyntax or LocalFunctionStatementSyntax)
            {
                continue;
            }

            if (statement.SpanStart >= actEnd
                && statement.Span.End <= assertStart
                && !InsideLocalFunction(localFunctionSpans, statement.SpanStart, statement.Span.End))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns true when an assertion stands after the Assert comment: an expression
    ///     statement calling an assertion, a throw, or a guard whose body throws; otherwise false.
    /// </summary>
    /// <param name="body">The method body under inspection.</param>
    /// <param name="localFunctionSpans">The local function spans of the method body.</param>
    /// <param name="assertEnd">The offset where the Assert comment ends.</param>
    /// <returns>True when at least one assertion stands after the comment; otherwise false.</returns>
    private static bool HasAssertionAfter(
        SyntaxNode body,
        List<(int Start, int End)> localFunctionSpans,
        int assertEnd)
    {
        foreach (var statement in body.DescendantNodes().OfType<StatementSyntax>())
        {
            if (statement.SpanStart < assertEnd
                || InsideLocalFunction(localFunctionSpans, statement.SpanStart, statement.Span.End))
            {
                continue;
            }

            if (statement is ThrowStatementSyntax)
            {
                return true;
            }

            if (statement is ExpressionStatementSyntax expression
                && expression.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().Any())
            {
                return true;
            }

            if (statement is IfStatementSyntax guard
                && guard.DescendantNodes().OfType<ThrowStatementSyntax>().Any())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the test body delegates directly to a declarative Given/When/Then scenario runner; otherwise false.</summary>
    /// <param name="body">The method body or expression body under inspection.</param>
    /// <returns>True when the body invokes RunScenario or RunScenarioAsync with at least one when and one then phase lambda; otherwise false.</returns>
    private static bool IsDeclarativeScenarioRun(SyntaxNode body)
    {
        foreach (var invocation in body.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
        {
            var invokedName = invocation.Expression switch
            {
                MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                _ => string.Empty,
            };

            if (invokedName is not ("RunScenario" or "RunScenarioAsync"))
            {
                continue;
            }

            var hasWhen = false;
            var hasThen = false;
            foreach (var argument in invocation.ArgumentList.Arguments)
            {
                if (argument.Expression is SimpleLambdaExpressionSyntax lambda)
                {
                    var parameter = lambda.Parameter.Identifier.ValueText;
                    if (parameter.Equals("when", StringComparison.OrdinalIgnoreCase))
                    {
                        hasWhen = true;
                    }
                    else if (parameter.Equals("then", StringComparison.OrdinalIgnoreCase))
                    {
                        hasThen = true;
                    }
                }
            }

            if (hasWhen && hasThen)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the method carries a Fact or Theory attribute; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method carries a Fact or Theory attribute; otherwise false.</returns>
    private static bool HasFactOrTheoryAttribute(IMethodSymbol method) =>
        HasAttribute(method, "Fact") || HasAttribute(method, "Theory");

    /// <summary>Returns true when the symbol carries the named attribute, with or without the Attribute suffix; otherwise false.</summary>
    /// <param name="symbol">The symbol under inspection.</param>
    /// <param name="shortName">The attribute name without the Attribute suffix.</param>
    /// <returns>True when the symbol carries the named attribute; otherwise false.</returns>
    private static bool HasAttribute(ISymbol symbol, string shortName)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (ShortAttributeName(attribute.AttributeClass) == shortName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the attribute class name without the Attribute suffix, or null when the compilation resolves no attribute class.</summary>
    /// <param name="attributeClass">The attribute class under inspection, or null when the compilation resolves none.</param>
    /// <returns>The attribute name without the Attribute suffix, or null when there is none.</returns>
    private static string? ShortAttributeName(INamedTypeSymbol? attributeClass)
    {
        if (attributeClass is null)
        {
            return null;
        }

        var name = attributeClass.Name;
        const string suffix = "Attribute";
        return name.EndsWith(suffix, StringComparison.Ordinal)
            ? name.Substring(0, name.Length - suffix.Length)
            : name;
    }

    /// <summary>Returns true when the method or a declaring type carries a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method or a declaring type carries a GeneratedCode attribute; otherwise false.</returns>
    private static bool IsGeneratedMethod(IMethodSymbol method)
    {
        if (HasAttribute(method, "GeneratedCode"))
        {
            return true;
        }

        for (var type = method.ContainingType; type is not null; type = type.ContainingType)
        {
            if (HasAttribute(type, "GeneratedCode"))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the file is a generated file; otherwise false.</summary>
    /// <param name="tree">The syntax tree under inspection.</param>
    /// <returns>True when the file is a generated file; otherwise false.</returns>
    private static bool IsGeneratedFile(SyntaxTree tree)
    {
        var path = tree.FilePath;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".designer.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var trivia in tree.GetRoot().GetLeadingTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                continue;
            }

            var text = trivia.ToString().TrimStart();
            if (text.StartsWith("// <auto-generated", StringComparison.Ordinal)
                || text.StartsWith("//<auto-generated", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
