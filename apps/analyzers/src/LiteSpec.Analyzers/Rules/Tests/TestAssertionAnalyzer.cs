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

/// <summary>LS4001: a test method contains at least one assertion, directly or in a step it calls.</summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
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

    /// <summary>
    ///     Registers the analysis actions for the test assertion analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterOperationBlockAction(c => Analyze(c, scope));
    }

    /// <summary>Analyzes the void.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(OperationBlockAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.OwningSymbol))
        {
            return;
        }

        if (context.OwningSymbol is not IMethodSymbol method
            || !IsTestMethod(method)
            || ContainsAssertion(context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS4001, method.Locations[0], method.Name));
    }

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

    /// <summary>
    ///     Whether the test asserts in its own body, or in the body of a method it calls that is
    ///     declared in this compilation: a scenario asserts in the step methods it runs. An
    ///     invocation counts only when it is a real assertion: an empty Assert or Should helper
    ///     declared in source asserts nothing, and a literal tautology such as Assert.True(true)
    ///     proves nothing.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <returns>True when the test contains a real assertion; otherwise false.</returns>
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

    /// <summary>Returns true when the invocation is a real assertion; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="semanticModel">The semantic model of the test method tree, used to read helper bodies declared in that tree.</param>
    /// <param name="active">The helper methods currently being inspected, used to stop a helper that calls itself.</param>
    /// <param name="cancellationToken">The token that cancels the operation when the host aborts it.</param>
    /// <returns>True when the invocation is a real assertion; otherwise false.</returns>
    private static bool CountsAsAssertion(
        IInvocationOperation invocation,
        SemanticModel? semanticModel,
        HashSet<ISymbol> active,
        CancellationToken cancellationToken)
    {
        if (IsTautologicalAssertion(invocation))
        {
            return false;
        }

        var target = invocation.TargetMethod;
        if (target.Name == "Should")
        {
            return false;
        }

        if (IsScenarioRunWithThenStep(invocation))
        {
            return true;
        }

        var hasSourceBody = GetSourceBodies(target, cancellationToken, out var bodies);
        if (IsAssertionLibraryType(target.ContainingType) && (!hasSourceBody || !IsAssertionName(target.Name)))
        {
            return true;
        }

        if (hasSourceBody)
        {
            return BodyAsserts(target, bodies, semanticModel, active, cancellationToken);
        }

        return IsAssertionName(target.Name) || IsAssertionChain(invocation);
    }

    /// <summary>Returns true when a BDD scenario runner invocation carries at least one non-empty then phase lambda; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the invocation calls RunScenario or RunScenarioAsync with a then step lambda that invokes a step method; otherwise false.</returns>
    private static bool IsScenarioRunWithThenStep(IInvocationOperation invocation)
    {
        if (invocation.TargetMethod.Name is not ("RunScenario" or "RunScenarioAsync"))
        {
            return false;
        }

        foreach (var operation in invocation.Descendants())
        {
            if (operation is IAnonymousFunctionOperation lambda
                && lambda.Symbol.Parameters.Length == 1
                && lambda.Symbol.Parameters[0].Name.Equals("then", StringComparison.OrdinalIgnoreCase)
                && lambda.Body.Descendants().OfType<IInvocationOperation>().Any())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a called method declared in source calls a real assertion in its body.</summary>
    /// <param name="target">The method under inspection.</param>
    /// <param name="bodies">The declaration syntaxes of the target that carry a body.</param>
    /// <param name="semanticModel">The semantic model of the test method tree, used to read helper bodies declared in that tree.</param>
    /// <param name="active">The helper methods currently being inspected, used to stop a helper that calls itself.</param>
    /// <param name="cancellationToken">The token that cancels the operation when the host aborts it.</param>
    /// <returns>True when a body of the target calls a real assertion; otherwise false.</returns>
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
                    else if (IsAssertionCall(call.Expression) && !IsBareShouldCall(call) && !IsLiteralTautology(call))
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

    /// <summary>Collects the declarations of the target that carry a body in this compilation.</summary>
    /// <param name="target">The method under inspection.</param>
    /// <param name="cancellationToken">The token that cancels the operation when the host aborts it.</param>
    /// <param name="bodies">The declaration syntaxes of the target that carry a body.</param>
    /// <returns>True when at least one declaration carries a body; otherwise false.</returns>
    private static bool GetSourceBodies(IMethodSymbol target, CancellationToken cancellationToken, out List<SyntaxNode> bodies)
    {
        bodies = new List<SyntaxNode>();
        foreach (var reference in target.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax(cancellationToken);
            if (HasBody(syntax))
            {
                bodies.Add(syntax);
            }
        }

        return bodies.Count > 0;
    }

    /// <summary>Returns true when the declaration carries a body or an expression body; otherwise false.</summary>
    /// <param name="syntax">The declaration under inspection.</param>
    /// <returns>True when the declaration carries a body; otherwise false.</returns>
    private static bool HasBody(SyntaxNode syntax) => syntax switch
    {
        MethodDeclarationSyntax method => method.Body is not null || method.ExpressionBody is not null,
        ConstructorDeclarationSyntax constructor => constructor.Body is not null || constructor.ExpressionBody is not null,
        LocalFunctionStatementSyntax localFunction => localFunction.Body is not null || localFunction.ExpressionBody is not null,
        _ => false,
    };

    /// <summary>Returns true when the type name is an assertion library type; otherwise false.</summary>
    /// <param name="typeName">The name of the containing type, or null when the target has none.</param>
    /// <returns>True when the type name is an assertion library type; otherwise false.</returns>
    private static bool IsAssertionLibraryType(string? typeName) =>
        typeName is "Assert" or "Expect" or "SmtSolver" or "StateMachine" or "OutboxDriver"
        || (typeName?.EndsWith("Assertions", StringComparison.Ordinal) ?? false);

    /// <summary>Returns true when the type is an assertion library type by name or by AwesomeAssertions or FluentAssertions namespace; otherwise false.</summary>
    /// <param name="type">The containing type under inspection, or null when the target has none.</param>
    /// <returns>True when the type belongs to an assertion library; otherwise false.</returns>
    private static bool IsAssertionLibraryType(INamedTypeSymbol? type) =>
        type is not null
        && (IsAssertionLibraryType(type.Name) || IsAssertionLibraryNamespace(type.ContainingNamespace));

    /// <summary>Returns true when the namespace is or sits under AwesomeAssertions or FluentAssertions; otherwise false.</summary>
    /// <param name="namespaceSymbol">The namespace under inspection, or null.</param>
    /// <returns>True when the namespace belongs to an assertion library; otherwise false.</returns>
    private static bool IsAssertionLibraryNamespace(INamespaceSymbol? namespaceSymbol)
    {
        for (var current = namespaceSymbol; current is { IsGlobalNamespace: false }; current = current.ContainingNamespace)
        {
            if (current.Name is "LiteVerify" or "AwesomeAssertions" or "FluentAssertions")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the invocation asserts a compile-time constant against itself; otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the invocation is a literal tautology; otherwise false.</returns>
    private static bool IsTautologicalAssertion(IInvocationOperation invocation)
    {
        var target = invocation.TargetMethod;
        if (IsAssertionLibraryType(target.ContainingType))
        {
            if (target.Name == "True" && ConstantBool(ArgumentValue(invocation, "condition")) is true)
            {
                return true;
            }

            if (target.Name == "False" && ConstantBool(ArgumentValue(invocation, "condition")) is false)
            {
                return true;
            }

            if (target.Name == "Equal"
                && TryConstant(ArgumentValue(invocation, "expected"), out var expected)
                && TryConstant(ArgumentValue(invocation, "actual"), out var actual)
                && Equals(expected, actual))
            {
                return true;
            }
        }

        if (IsAssertionLibraryType(target.ContainingType) || FluentSubject(invocation) is not null)
        {
            var subject = FluentSubject(invocation);
            if (target.Name == "BeTrue" && ConstantBool(subject) is true)
            {
                return true;
            }

            if (target.Name == "BeFalse" && ConstantBool(subject) is false)
            {
                return true;
            }

            if (target.Name == "Be"
                && TryConstant(subject, out var fluentSubject)
                && TryConstant(FirstArgumentValue(invocation), out var fluentExpected)
                && Equals(fluentSubject, fluentExpected))
            {
                return true;
            }
        }

        if (target.Name == "ShouldBe"
            && TryConstant(invocation.Instance, out var receiver)
            && TryConstant(FirstArgumentValue(invocation), out var wanted)
            && Equals(receiver, wanted))
        {
            return true;
        }

        return invocation.Syntax is InvocationExpressionSyntax call && IsLiteralTautology(call);
    }

    /// <summary>Returns true when the call asserts a literal against itself; otherwise false.</summary>
    /// <param name="call">The invocation syntax under inspection.</param>
    /// <returns>True when the call is a literal tautology; otherwise false.</returns>
    private static bool IsLiteralTautology(InvocationExpressionSyntax call)
    {
        if (call.Expression is not MemberAccessExpressionSyntax member)
        {
            return false;
        }

        var name = member.Name.Identifier.ValueText;
        if (name == "BeTrue")
        {
            return TryLiteral(ChainRoot(member.Expression), out var trueSubject) && trueSubject is true;
        }

        if (name == "BeFalse")
        {
            return TryLiteral(ChainRoot(member.Expression), out var falseSubject) && falseSubject is false;
        }

        if (call.ArgumentList.Arguments.Count == 0)
        {
            return false;
        }

        var first = call.ArgumentList.Arguments[0].Expression;
        if (IsAssertReceiver(member.Expression))
        {
            if (name == "True" && LiteralBool(first) is true)
            {
                return true;
            }

            if (name == "False" && LiteralBool(first) is false)
            {
                return true;
            }

            return name == "Equal"
                && call.ArgumentList.Arguments.Count >= 2
                && TryLiteral(first, out var expected)
                && TryLiteral(call.ArgumentList.Arguments[1].Expression, out var actual)
                && Equals(expected, actual);
        }

        if (name == "ShouldBe"
            && TryLiteral(member.Expression, out var receiver)
            && TryLiteral(first, out var wanted)
            && Equals(receiver, wanted))
        {
            return true;
        }

        return name == "Be"
            && TryLiteral(ChainRoot(member.Expression), out var subject)
            && TryLiteral(first, out var expectedBe)
            && Equals(subject, expectedBe);
    }

    /// <summary>Returns true when the expression names Assert; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True when the expression names Assert; otherwise false.</returns>
    private static bool IsAssertReceiver(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText == "Assert",
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText == "Assert",
        _ => false,
    };

    /// <summary>Returns true when the expression names Assert or an Assertions type; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True when the expression names an assertion receiver; otherwise false.</returns>
    private static bool IsAssertionsReceiver(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText == "Assert"
            || identifier.Identifier.ValueText.EndsWith("Assertions", StringComparison.Ordinal),
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText == "Assert"
            || member.Name.Identifier.ValueText.EndsWith("Assertions", StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>Returns the leftmost expression of a member or invocation chain.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The leftmost expression of the chain.</returns>
    private static ExpressionSyntax ChainRoot(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax member => ChainRoot(member.Expression),
        InvocationExpressionSyntax invocation => ChainRoot(invocation.Expression),
        _ => expression,
    };

    /// <summary>Returns the boolean value of a literal branch, or null when the expression is not a boolean literal.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>The boolean value of the literal, or null when the expression holds no boolean literal.</returns>
    private static bool? LiteralBool(ExpressionSyntax expression) =>
        TryLiteral(expression, out var value) && value is bool boolean ? boolean : null;

    /// <summary>Reads the constant value of a literal expression, following parentheses and negation.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <param name="value">The constant value, or null when the expression is not a literal.</param>
    /// <returns>True when the expression is a literal with a constant value; otherwise false.</returns>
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

    /// <summary>Returns the value operation of the argument bound to the named parameter, or null when there is none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="parameterName">The name of the parameter to read.</param>
    /// <returns>The value operation of the argument, or null when the invocation binds no argument to the parameter.</returns>
    private static IOperation? ArgumentValue(IInvocationOperation invocation, string parameterName)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter?.Name == parameterName)
            {
                return argument.Value;
            }
        }

        return null;
    }

    /// <summary>Returns the value operation of the first explicit argument, or null when there is none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The value operation of the first explicit argument, or null when the invocation has none.</returns>
    private static IOperation? FirstArgumentValue(IInvocationOperation invocation)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (!argument.IsImplicit)
            {
                return argument.Value;
            }
        }

        return invocation.Arguments.Length > 0 ? invocation.Arguments[0].Value : null;
    }

    /// <summary>Returns the constant value of an operation, following conversions.</summary>
    /// <param name="operation">The operation under inspection, or null when the invocation binds no value.</param>
    /// <param name="value">The constant value, or null when the operation holds no constant.</param>
    /// <returns>True when the operation holds a compile-time constant; otherwise false.</returns>
    private static bool TryConstant(IOperation? operation, out object? value)
    {
        var current = operation;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        if (current?.ConstantValue is { HasValue: true } constant)
        {
            value = constant.Value;
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>Returns the constant boolean value of an operation, or null when it holds no boolean constant.</summary>
    /// <param name="operation">The operation under inspection, or null when the invocation binds no value.</param>
    /// <returns>The constant boolean value, or null when the operation holds no boolean constant.</returns>
    private static bool? ConstantBool(IOperation? operation) =>
        TryConstant(operation, out var value) && value is bool boolean ? boolean : null;

    /// <summary>Returns the subject operation of a fluent Should chain, or null when the invocation chains onto none.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The subject operation, or null.</returns>
    private static IOperation? FluentSubject(IInvocationOperation invocation)
    {
        if (UnwrapConversion(invocation.Instance) is not IInvocationOperation inner
            || !inner.TargetMethod.Name.StartsWith("Should", StringComparison.Ordinal))
        {
            return null;
        }

        return UnwrapConversion(inner.Instance);
    }

    /// <summary>Returns the operation inside any conversions, or the operation itself.</summary>
    /// <param name="operation">The operation under inspection, or null.</param>
    /// <returns>The unwrapped operation, or null.</returns>
    private static IOperation? UnwrapConversion(IOperation? operation)
    {
        var current = operation;
        while (current is IConversionOperation conversion)
        {
            current = conversion.Operand;
        }

        return current;
    }

    /// <summary>Returns true when the name is assertion name; otherwise false.</summary>
    /// <param name="name">The name to convert or match.</param>
    /// <returns>True when the name is assertion name; otherwise false.</returns>
    private static bool IsAssertionName(string name) =>
        name.StartsWith("Assert", StringComparison.Ordinal)
        || name.StartsWith("Should", StringComparison.Ordinal);

    /// <summary>Returns true when the invocation chains onto an assertion call such as Should().Be(...); otherwise false.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>True when the invocation chains onto an assertion call; otherwise false.</returns>
    private static bool IsAssertionChain(IInvocationOperation invocation) =>
        invocation.Syntax is InvocationExpressionSyntax call && IsAssertionCall(call.Expression);

    /// <summary>Returns true when the call is a bare Should call; otherwise false.</summary>
    /// <param name="call">The invocation syntax under inspection.</param>
    /// <returns>True when the called method name is exactly Should; otherwise false.</returns>
    private static bool IsBareShouldCall(InvocationExpressionSyntax call) => call.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText == "Should",
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText == "Should",
        GenericNameSyntax generic => generic.Identifier.ValueText == "Should",
        _ => false,
    };

    /// <summary>Returns true when the expression is assertion call; otherwise false.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True when the expression is assertion call; otherwise false.</returns>
    private static bool IsAssertionCall(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "Assert" } } => true,
        MemberAccessExpressionSyntax member => IsAssertionName(member.Name.Identifier.ValueText)
            || IsAssertionsReceiver(member.Expression)
            || IsAssertionCall(member.Expression),
        InvocationExpressionSyntax inner => IsAssertionCall(inner.Expression),
        IdentifierNameSyntax identifier => IsAssertionName(identifier.Identifier.ValueText),
        GenericNameSyntax generic => IsAssertionName(generic.Identifier.ValueText),
        _ => false,
    };
}
