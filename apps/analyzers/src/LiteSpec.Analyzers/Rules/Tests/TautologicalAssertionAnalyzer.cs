using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4007: a test contains no tautological assertion and no negated refusal-code assertion.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TautologicalAssertionAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4007);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the tautological assertion analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationBlockAction(c => Analyze(c, scope));
    }

    /// <summary>Analyzes the test method and the step methods it calls in this compilation for a banned assertion.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(OperationBlockAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.OwningSymbol))
        {
            return;
        }

        if (context.OwningSymbol is not IMethodSymbol method || !IsTestMethod(method))
        {
            return;
        }

        var reported = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<SyntaxNode>();
        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.Descendants())
            {
                if (operation.Syntax is InvocationExpressionSyntax invocation)
                {
                    ReportIfBanned(context, method.Name, invocation, reported);
                }

                if (operation is IInvocationOperation call)
                {
                    foreach (var reference in call.TargetMethod.DeclaringSyntaxReferences)
                    {
                        pending.Enqueue(reference.GetSyntax(context.CancellationToken));
                    }
                }
            }
        }

        while (pending.Count > 0)
        {
            var declaration = pending.Dequeue();
            if (!visited.Add(LocationKey(declaration)))
            {
                continue;
            }

            foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                ReportIfBanned(context, method.Name, invocation, reported);
            }
        }
    }

    /// <summary>Reports the invocation when it is a banned assertion not already reported.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="testName">The name of the test method that reached the invocation.</param>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="reported">The locations already reported for this test method.</param>
    private static void ReportIfBanned(
        OperationBlockAnalysisContext context,
        string testName,
        InvocationExpressionSyntax invocation,
        HashSet<string> reported)
    {
        if (IsBannedAssertion(invocation) && reported.Add(LocationKey(invocation)))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS4007, invocation.GetLocation(), testName, invocation.ToString().Trim()));
        }
    }

    /// <summary>Returns a stable key for a syntax node location.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <returns>The file path and span of the node.</returns>
    private static string LocationKey(SyntaxNode node) =>
        $"{node.SyntaxTree.FilePath}:{node.SpanStart}:{node.Span.Length}";

    /// <summary>Returns true when the method is test method; otherwise false.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method is test method; otherwise false.</returns>
    private static bool IsTestMethod(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (IsTestAttribute(attribute.AttributeClass))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the attribute is test attribute; otherwise false.</summary>
    /// <param name="attribute">The attribute supplied for the check, or null when the compilation does not provide it.</param>
    /// <returns>True when the attribute is test attribute; otherwise false.</returns>
    private static bool IsTestAttribute(INamedTypeSymbol? attribute)
    {
        if (attribute is null)
        {
            return false;
        }

        var name = attribute.Name;
        const string suffix = "Attribute";
        if (name.EndsWith(suffix, StringComparison.Ordinal))
        {
            name = name.Substring(0, name.Length - suffix.Length);
        }

        return name is "Fact" or "Theory" or "Scenario" or "Test" or "Case" or "Property" or "Simulation" or "Theorem" or "TestCase" or "TestCaseSource" or "TestMethod" or "DataTestMethod";
    }

    /// <summary>Returns true when the invocation is a tautological or negated refusal assertion; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the invocation is a banned assertion; otherwise false.</returns>
    private static bool IsBannedAssertion(InvocationExpressionSyntax invocation)
    {
        var name = InvocationName(invocation);
        if (name is null)
        {
            return false;
        }

        var arguments = invocation.ArgumentList.Arguments;
        if (ExpectThatSubject(invocation) is { } expectSubject)
        {
            if (name == "IsTrue")
            {
                return IsLiteralBool(expectSubject, "true");
            }

            if (name == "IsFalse")
            {
                return IsLiteralBool(expectSubject, "false");
            }

            if (name is "IsEqualTo" or "IsAtLeast" or "IsAtMost")
            {
                return arguments.Count > 0
                    && IsSelfComparableOperand(expectSubject)
                    && IsSelfComparableOperand(arguments[0].Expression)
                    && Normalized(expectSubject) == Normalized(arguments[0].Expression);
            }

            if (name is "IsNotEqualTo" or "DoesNotContain")
            {
                return arguments.Any(argument => IsNegatedRefusalArgument(invocation, argument.Expression));
            }
        }

        if (name is "True" or "IsTrue")
        {
            return IsAssertCall(invocation) && arguments.Count > 0 && IsLiteralBool(arguments[0].Expression, "true");
        }

        if (name is "False" or "IsFalse")
        {
            return IsAssertCall(invocation) && arguments.Count > 0 && IsLiteralBool(arguments[0].Expression, "false");
        }

        if (name == "Equal")
        {
            return IsAssertCall(invocation)
                && arguments.Count >= 2
                && IsSelfComparableOperand(arguments[0].Expression)
                && IsSelfComparableOperand(arguments[1].Expression)
                && Normalized(arguments[0].Expression) == Normalized(arguments[1].Expression);
        }

        if (name == "ShouldBe")
        {
            return invocation.Expression is MemberAccessExpressionSyntax receiver
                && arguments.Count > 0
                && IsSelfComparableOperand(receiver.Expression)
                && IsSelfComparableOperand(arguments[0].Expression)
                && Normalized(receiver.Expression) == Normalized(arguments[0].Expression);
        }

        if (name is "NotEqual" or "DoesNotContain" or "NotBe" or "ShouldNotBe" or "NotContain" or "ShouldNotContain" or "NotBeEquivalentTo")
        {
            return arguments.Any(argument => IsNegatedRefusalArgument(invocation, argument.Expression));
        }

        if (name == "BeTrue")
        {
            return ChainedSubject(invocation) is { } trueSubject && IsLiteralBool(trueSubject, "true");
        }

        if (name == "BeFalse")
        {
            return ChainedSubject(invocation) is { } falseSubject && IsLiteralBool(falseSubject, "false");
        }

        if (name is "Be" or "BeEquivalentTo")
        {
            return ChainedSubject(invocation) is { } subject
                && arguments.Count > 0
                && IsSelfComparableOperand(subject)
                && IsSelfComparableOperand(arguments[0].Expression)
                && Normalized(subject) == Normalized(arguments[0].Expression);
        }

        return false;
    }

    /// <summary>Returns the subject expression of a LiteVerify <c>Expect.That(...)</c> or <c>all.That(...)</c> chain, or null.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The subject expression inside <c>That(...)</c>, or null.</returns>
    private static ExpressionSyntax? ExpectThatSubject(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member
            || member.Expression is not InvocationExpressionSyntax inner
            || InvocationName(inner) != "That"
            || inner.ArgumentList.Arguments.Count == 0)
        {
            return null;
        }

        return inner.ArgumentList.Arguments[0].Expression;
    }

    /// <summary>Returns the subject expression of a fluent Should chain, or null when the invocation chains onto none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The subject expression, or null.</returns>
    private static ExpressionSyntax? ChainedSubject(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member
            || member.Expression is not InvocationExpressionSyntax inner
            || InvocationName(inner) is not { } innerName
            || !innerName.StartsWith("Should", StringComparison.Ordinal))
        {
            return null;
        }

        return inner.Expression is MemberAccessExpressionSyntax access ? access.Expression : null;
    }

    /// <summary>Returns the name the invocation calls, or null when the invocation names no method.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The called method name, or null.</returns>
    private static string? InvocationName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Returns true when the invocation is called on an Assert type; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the receiver names an Assert type; otherwise false.</returns>
    private static bool IsAssertCall(InvocationExpressionSyntax invocation) =>
        invocation.Expression is MemberAccessExpressionSyntax member && IsAssertReceiver(member.Expression);

    /// <summary>Returns true when the receiver names an Assert type; otherwise false.</summary>
    /// <param name="receiver">The receiver expression under inspection.</param>
    /// <returns>True when the receiver names an Assert type; otherwise false.</returns>
    private static bool IsAssertReceiver(ExpressionSyntax receiver)
    {
        var unwrapped = Unwrap(receiver);
        var name = unwrapped switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            _ => null,
        };

        return name == "Assert" || (name?.EndsWith("Assertions", StringComparison.Ordinal) ?? false);
    }

    /// <summary>Returns true when the expression is the named boolean literal; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <param name="literal">The expected literal text, "true" or "false".</param>
    /// <returns>True when the expression is that literal; otherwise false.</returns>
    private static bool IsLiteralBool(ExpressionSyntax expression, string literal) =>
        Unwrap(expression) is LiteralExpressionSyntax literalExpression
        && literalExpression.Token.ValueText == literal;

    /// <summary>Returns true when the operand is a literal, a name, or a member chain over those; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True when the operand holds no call; otherwise false.</returns>
    private static bool IsConstantOperand(ExpressionSyntax expression) => Unwrap(expression) switch
    {
        LiteralExpressionSyntax => true,
        IdentifierNameSyntax => true,
        MemberAccessExpressionSyntax member => IsConstantOperand(member.Expression),
        ElementAccessExpressionSyntax element => IsConstantOperand(element.Expression),
        _ => false,
    };

    /// <summary>Returns true when the operand can prove a self-comparison: a literal, a name, a member chain, or an invocation; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True when the operand holds a comparable value; otherwise false.</returns>
    private static bool IsSelfComparableOperand(ExpressionSyntax expression) =>
        IsConstantOperand(expression) || Unwrap(expression) is InvocationExpressionSyntax;

    /// <summary>Returns true when the expression names a refusal code constant; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True when any name in the expression contains RefusalCodes; otherwise false.</returns>
    private static bool ContainsRefusalCode(ExpressionSyntax expression) =>
        expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .Any(identifier => identifier.Identifier.ValueText.IndexOf("RefusalCodes", StringComparison.Ordinal) >= 0);

    /// <summary>Returns true when a negated assertion argument names a refusal code; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="argument">The argument under inspection.</param>
    /// <returns>True when the argument names a refusal code through a refusal-code constant or a code-member literal; otherwise false.</returns>
    private static bool IsNegatedRefusalArgument(InvocationExpressionSyntax invocation, ExpressionSyntax argument)
    {
        if (ChainedSubject(invocation) is { } literalSubject && IsRefusalLikeStringLiteral(literalSubject))
        {
            return true;
        }

        var unwrapped = Unwrap(argument);
        if (ContainsRefusalCode(unwrapped))
        {
            return true;
        }

        if (unwrapped is MemberAccessExpressionSyntax member)
        {
            if (member.Name.Identifier.ValueText == "RefusalCode")
            {
                return true;
            }

            if (RightmostIdentifier(member.Expression) is { } receiverName
                && receiverName.EndsWith("Codes", StringComparison.Ordinal))
            {
                return true;
            }
        }

        // A negated refusal-shaped string literal proves nothing about the refusal
        // actually raised, with or without a .Code member on the other operand.
        return IsRefusalLikeStringLiteral(unwrapped);
    }

    /// <summary>Returns the rightmost identifier of an expression, or null when it carries none.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The rightmost identifier text, or null.</returns>
    private static string? RightmostIdentifier(ExpressionSyntax expression) => Unwrap(expression) switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Returns true when the expression is a string literal shaped like a refusal code; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True when the literal text holds a hyphen or a dot; otherwise false.</returns>
    private static bool IsRefusalLikeStringLiteral(ExpressionSyntax expression) =>
        Unwrap(expression) is LiteralExpressionSyntax literal
        && literal.Token.Value is string text
        && (text.Contains('-') || text.Contains('.'));

    /// <summary>Returns the expression inside any parentheses; otherwise the expression itself.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The unwrapped expression.</returns>
    private static ExpressionSyntax Unwrap(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? Unwrap(parenthesized.Expression) : expression;

    /// <summary>Returns the unwrapped operand text with whitespace removed, for identical-operand comparison.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The operand text without whitespace.</returns>
    private static string Normalized(ExpressionSyntax expression) =>
        string.Concat(Unwrap(expression).ToString().Where(character => !char.IsWhiteSpace(character)));
}
