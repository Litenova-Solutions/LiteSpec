using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Tests;

/// <summary>LS4001: a LiteVerify verification method contains at least one assertion, directly or in a helper it calls.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestAssertionAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS4001);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Test;

    /// <summary>Registers the operation-block analysis action for LS4001.</summary>
    /// <param name="context">The compilation start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationBlockAction(c => Analyze(c, scope));
    }

    /// <summary>Inspects one verification method body for at least one non-tautological assertion.</summary>
    /// <param name="context">The operation block analysis context.</param>
    /// <param name="scope">The resolved test layer scope.</param>
    private static void Analyze(OperationBlockAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.OwningSymbol))
        {
            return;
        }

        if (context.OwningSymbol is not IMethodSymbol method
            || !IsLiteVerifyMethod(method)
            || ContainsAssertion(context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS4001, method.Locations[0], method.Name));
    }

    /// <summary>Returns true when the method carries a LiteVerify verification attribute.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <returns>True when the method is a LiteVerify entry point; otherwise false.</returns>
    private static bool IsLiteVerifyMethod(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass is null)
            {
                continue;
            }

            var name = attributeClass.Name;
            const string suffix = "Attribute";
            if (name.EndsWith(suffix, StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - suffix.Length);
            }

            if (name is "Test" or "Case" or "Property" or "Simulation" or "Theorem")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the operation blocks contain at least one non-tautological LiteVerify assertion or helper delegation.</summary>
    /// <param name="context">The operation block analysis context.</param>
    /// <returns>True when a real assertion is reached; otherwise false.</returns>
    private static bool ContainsAssertion(OperationBlockAnalysisContext context)
    {
        var active = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var block in context.OperationBlocks)
        {
            foreach (var operation in block.Descendants())
            {
                if (operation is IInvocationOperation invocation
                    && CountsAsAssertion(invocation, invocation.SemanticModel, active, context.CancellationToken))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the invocation is a non-tautological LiteVerify proof or delegates to a helper that asserts.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="semanticModel">The semantic model of the test syntax tree.</param>
    /// <param name="active">The helper methods currently being walked, preventing recursion loops.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when the invocation proves an assertion; otherwise false.</returns>
    private static bool CountsAsAssertion(
        IInvocationOperation invocation,
        SemanticModel? semanticModel,
        HashSet<ISymbol> active,
        CancellationToken cancellationToken)
    {
        var target = invocation.TargetMethod;
        if (target.Name == "That")
        {
            return false;
        }

        if (IsTautologicalExpectation(invocation))
        {
            return false;
        }

        var hasSourceBody = GetSourceBodies(target, cancellationToken, out var bodies);
        if (IsLiteVerifyProofCall(target) && !hasSourceBody)
        {
            return true;
        }

        if (IsLiteVerifyProofCall(target) && hasSourceBody && !IsCustomAssertionHelperName(target.Name))
        {
            return true;
        }

        if (hasSourceBody)
        {
            return BodyAsserts(target, bodies, semanticModel, active, cancellationToken);
        }

        return IsLiteVerifyProofCall(target);
    }

    /// <summary>Returns true when a helper declared in source invokes at least one non-tautological assertion.</summary>
    /// <param name="target">The helper method symbol.</param>
    /// <param name="bodies">The declaration syntax nodes carrying bodies.</param>
    /// <param name="semanticModel">The semantic model of the caller tree.</param>
    /// <param name="active">The visited helper set.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when any helper body asserts; otherwise false.</returns>
    private static bool BodyAsserts(
        IMethodSymbol target,
        List<SyntaxNode> bodies,
        SemanticModel? semanticModel,
        HashSet<ISymbol> active,
        CancellationToken cancellationToken)
    {
        if (!active.Add(target))
        {
            return false;
        }

        try
        {
            foreach (var body in bodies)
            {
                foreach (var call in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    var invocation = Equals(body.SyntaxTree, semanticModel?.SyntaxTree)
                        ? semanticModel!.GetOperation(call, cancellationToken) as IInvocationOperation
                        : null;
                    if (invocation is not null)
                    {
                        if (CountsAsAssertion(invocation, semanticModel, active, cancellationToken))
                        {
                            return true;
                        }
                    }
                    else if (IsLiteVerifySyntaxProofCall(call) && !IsLiteralExpectTautology(call))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
        finally
        {
            active.Remove(target);
        }
    }

    /// <summary>Collects declaring syntax nodes that carry a body in this compilation.</summary>
    /// <param name="target">The method symbol.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="bodies">The collected syntax nodes.</param>
    /// <returns>True when at least one declaring syntax node has a body.</returns>
    private static bool GetSourceBodies(IMethodSymbol target, CancellationToken cancellationToken, out List<SyntaxNode> bodies)
    {
        bodies = new List<SyntaxNode>();
        foreach (var reference in target.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax(cancellationToken);
            if (syntax is MethodDeclarationSyntax { Body: not null } or MethodDeclarationSyntax { ExpressionBody: not null }
                or ConstructorDeclarationSyntax { Body: not null } or ConstructorDeclarationSyntax { ExpressionBody: not null }
                or LocalFunctionStatementSyntax { Body: not null } or LocalFunctionStatementSyntax { ExpressionBody: not null })
            {
                bodies.Add(syntax);
            }
        }

        return bodies.Count > 0;
    }

    /// <summary>Returns true when the method belongs to a LiteVerify expectation, solver, state machine, or driver assertion API.</summary>
    /// <param name="target">The invoked method symbol.</param>
    /// <returns>True when the call executes a LiteVerify proof check.</returns>
    private static bool IsLiteVerifyProofCall(IMethodSymbol target)
    {
        var containingType = target.ContainingType;
        if (containingType is null)
        {
            return false;
        }

        if (IsLiteVerifyNamespace(containingType.ContainingNamespace))
        {
            return target.Name is not ("That" or "For" or "When" or "Transition" or "Invariant" or "WithSeed" or "WithFaults");
        }

        return containingType.Name is "Expect" or "Expectation" or "AssertionGroup" or "SmtSolver" or "StateMachine" or "OutboxDriver"
            && target.Name != "That";
    }

    /// <summary>Returns true when the namespace is or sits under <c>LiteVerify</c>.</summary>
    /// <param name="namespaceSymbol">The namespace symbol.</param>
    /// <returns>True when the namespace belongs to LiteVerify.</returns>
    private static bool IsLiteVerifyNamespace(INamespaceSymbol? namespaceSymbol)
    {
        for (var current = namespaceSymbol; current is { IsGlobalNamespace: false }; current = current.ContainingNamespace)
        {
            if (current.Name == "LiteVerify")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a method name reads like a user-defined assertion helper whose body must still be checked.</summary>
    /// <param name="name">The method name.</param>
    /// <returns>True when the method is a custom assertion helper name.</returns>
    private static bool IsCustomAssertionHelperName(string name) =>
        name.StartsWith("Assert", StringComparison.Ordinal) || name.StartsWith("Expect", StringComparison.Ordinal);

    /// <summary>Returns true when the invocation is a literal tautology on <c>Expect.That(...)</c>.</summary>
    /// <param name="invocation">The invocation operation.</param>
    /// <returns>True when the expectation is tautological.</returns>
    private static bool IsTautologicalExpectation(IInvocationOperation invocation) =>
        invocation.Syntax is InvocationExpressionSyntax call && IsLiteralExpectTautology(call);

    /// <summary>Returns true when an invocation syntax represents a LiteVerify proof call across another syntax tree.</summary>
    /// <param name="call">The invocation expression syntax.</param>
    /// <returns>True when the call targets Expect, SmtSolver, StateMachine, or OutboxDriver proof APIs.</returns>
    private static bool IsLiteVerifySyntaxProofCall(InvocationExpressionSyntax call)
    {
        if (call.Expression is not MemberAccessExpressionSyntax member)
        {
            return false;
        }

        var methodName = member.Name.Identifier.ValueText;
        if (methodName == "That")
        {
            return false;
        }

        if (member.Expression is InvocationExpressionSyntax inner
            && inner.Expression is MemberAccessExpressionSyntax innerMember
            && innerMember.Name.Identifier.ValueText == "That")
        {
            return true;
        }

        return methodName is "Prove" or "RunAsync" or "AssertNoDeadLettersAsync"
            or "RequeueDeadLetterAsync" or "DeliverOneHopAsync" or "DrainToSettledAsync"
            || methodName.StartsWith("Assert", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the syntax call is a literal tautology on <c>Expect.That(...)</c>.</summary>
    /// <param name="call">The invocation expression syntax.</param>
    /// <returns>True when the call checks a literal constant against itself.</returns>
    private static bool IsLiteralExpectTautology(InvocationExpressionSyntax call)
    {
        if (call.Expression is not MemberAccessExpressionSyntax member
            || member.Expression is not InvocationExpressionSyntax inner
            || inner.Expression is not MemberAccessExpressionSyntax innerMember
            || innerMember.Name.Identifier.ValueText != "That"
            || inner.ArgumentList.Arguments.Count == 0)
        {
            return false;
        }

        var subject = inner.ArgumentList.Arguments[0].Expression;
        var name = member.Name.Identifier.ValueText;
        if (name == "IsTrue")
        {
            return TryLiteral(subject, out var value) && value is true;
        }

        if (name == "IsFalse")
        {
            return TryLiteral(subject, out var value) && value is false;
        }

        return name is "IsEqualTo" or "IsAtLeast" or "IsAtMost"
            && call.ArgumentList.Arguments.Count > 0
            && TryLiteral(subject, out var left)
            && TryLiteral(call.ArgumentList.Arguments[0].Expression, out var right)
            && Equals(left, right);
    }

    /// <summary>Attempts to extract a literal value from syntax, unwrapping parentheses and negation.</summary>
    /// <param name="expression">The expression syntax.</param>
    /// <param name="value">The literal value when present.</param>
    /// <returns>True when the expression is a literal.</returns>
    private static bool TryLiteral(ExpressionSyntax expression, out object? value)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return TryLiteral(parenthesized.Expression, out value);
            case PrefixUnaryExpressionSyntax { OperatorToken.ValueText: "!", Operand: var operand }:
                if (TryLiteral(operand, out var operandValue) && operandValue is bool boolean)
                {
                    value = !boolean;
                    return true;
                }

                value = null;
                return false;
            case LiteralExpressionSyntax literal:
                value = literal.Token.Value;
                return true;
            default:
                value = null;
                return false;
        }
    }
}
