using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1032: Domain and Application do not inspect closed-code <c>.Code</c> properties with raw string checks or string literals.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ClosedCodeStringCheckAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1032);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True for Domain and Application; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer is ArchitectureLayer.Domain or ArchitectureLayer.Application;

    /// <summary>Registers syntax actions for string checks on closed-code <c>.Code</c> properties.</summary>
    /// <param name="context">The compilation start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSyntaxNodeAction(
            c => AnalyzeInvocation(c, scope),
            SyntaxKind.InvocationExpression);
        context.RegisterSyntaxNodeAction(
            c => AnalyzeEquality(c, scope),
            SyntaxKind.EqualsExpression,
            SyntaxKind.NotEqualsExpression);
    }

    /// <summary>Flags <c>Contains</c>, <c>StartsWith</c>, and <c>EndsWith</c> calls on a closed-code <c>.Code</c> property.</summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!AppliesToTree(context.Node.SyntaxTree, scope))
        {
            return;
        }

        if (context.Node is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return;
        }

        var methodName = memberAccess.Name.Identifier.ValueText;
        if (methodName is not ("Contains" or "StartsWith" or "EndsWith"))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || method.ContainingType.SpecialType != SpecialType.System_String)
        {
            return;
        }

        if (!IsClosedCodeProperty(memberAccess.Expression, context.SemanticModel, context.CancellationToken, out var ownerType)
            || ownerType is null
            || IsInsideType(context.Node, ownerType, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS1032,
            invocation.GetLocation(),
            ownerType.Name,
            methodName + "(...)"));
    }

    /// <summary>Flags <c>==</c> and <c>!=</c> comparisons between a closed-code <c>.Code</c> property and a string literal.</summary>
    /// <param name="context">The syntax node analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    private static void AnalyzeEquality(SyntaxNodeAnalysisContext context, FileScope scope)
    {
        if (!AppliesToTree(context.Node.SyntaxTree, scope))
        {
            return;
        }

        if (context.Node is not BinaryExpressionSyntax binary)
        {
            return;
        }

        INamedTypeSymbol? ownerType = null;
        if (IsClosedCodeProperty(binary.Left, context.SemanticModel, context.CancellationToken, out var leftOwner)
            && IsStringLiteral(binary.Right))
        {
            ownerType = leftOwner;
        }
        else if (IsClosedCodeProperty(binary.Right, context.SemanticModel, context.CancellationToken, out var rightOwner)
            && IsStringLiteral(binary.Left))
        {
            ownerType = rightOwner;
        }

        if (ownerType is null
            || IsInsideType(context.Node, ownerType, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS1032,
            binary.GetLocation(),
            ownerType.Name,
            binary.OperatorToken.Text + " literal"));
    }

    /// <summary>Returns true when the expression accesses the <c>Code</c> property of an <c>IClosedCode</c>, <c>IValueObject</c>, or <c>IDomainState</c> type.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <param name="model">The semantic model.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="ownerType">The closed-code type declaring or inheriting the property.</param>
    /// <returns>True when the expression references a closed-code <c>Code</c> property; otherwise false.</returns>
    private static bool IsClosedCodeProperty(
        ExpressionSyntax expression,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken,
        out INamedTypeSymbol? ownerType)
    {
        ownerType = null;
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        if (model.GetSymbolInfo(expression, cancellationToken).Symbol is not IPropertySymbol property
            || !property.Name.Equals("Code", StringComparison.Ordinal)
            || property.Type.SpecialType != SpecialType.System_String)
        {
            return false;
        }

        var candidateOwner = property.ContainingType;
        if (candidateOwner is null)
        {
            return false;
        }

        if (expression is MemberAccessExpressionSyntax memberAccess
            && model.GetTypeInfo(memberAccess.Expression, cancellationToken).Type is INamedTypeSymbol receiverType
            && IsClosedCodeType(receiverType))
        {
            ownerType = receiverType;
            return true;
        }

        if (IsClosedCodeType(candidateOwner))
        {
            ownerType = candidateOwner;
            return true;
        }

        return false;
    }

    /// <summary>Returns true when the type implements <c>IClosedCode</c>, <c>IValueObject</c>, or <c>IDomainState</c>.</summary>
    /// <param name="type">The type symbol under inspection.</param>
    /// <returns>True when the type is a closed code, value object, or domain state; otherwise false.</returns>
    private static bool IsClosedCodeType(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "IClosedCode" or "IValueObject" or "IDomainState")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the expression is a string literal.</summary>
    /// <param name="expression">The expression under inspection.</param>
    /// <returns>True when the expression is a string literal; otherwise false.</returns>
    private static bool IsStringLiteral(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        return expression is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.StringLiteralExpression);
    }

    /// <summary>Returns true when the syntax node sits inside the closed-code type itself or a derived type.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <param name="ownerType">The closed-code type owning the <c>Code</c> property.</param>
    /// <param name="model">The semantic model.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when the node is declared inside <paramref name="ownerType"/>; otherwise false.</returns>
    private static bool IsInsideType(
        SyntaxNode node,
        INamedTypeSymbol ownerType,
        SemanticModel model,
        System.Threading.CancellationToken cancellationToken)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is not TypeDeclarationSyntax typeDeclaration)
            {
                continue;
            }

            if (model.GetDeclaredSymbol(typeDeclaration, cancellationToken) is not INamedTypeSymbol enclosing)
            {
                continue;
            }

            if (DerivesFromOrEquals(enclosing, ownerType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type derives from or equals the target type.</summary>
    /// <param name="type">The candidate type.</param>
    /// <param name="target">The base or target type.</param>
    /// <returns>True when equal or derived; otherwise false.</returns>
    private static bool DerivesFromOrEquals(INamedTypeSymbol type, INamedTypeSymbol target)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, target.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the tree is in scope and not generated.</summary>
    /// <param name="tree">The syntax tree under inspection.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    /// <returns>True when the tree should be analyzed; otherwise false.</returns>
    private static bool AppliesToTree(SyntaxTree? tree, FileScope scope)
    {
        if (tree is null)
        {
            return false;
        }

        var path = tree.FilePath;
        if (!string.IsNullOrEmpty(path) && path.Contains(".generated.", StringComparison.Ordinal))
        {
            return false;
        }

        return scope.AppliesTo(tree);
    }
}
