using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Model.Roslyn;

/// <summary>
///     Whether the idempotency declaration in one definition file replays the first result.
///     The replay check reads this, so the declaration and the use case record agree on what a repeat brings.
/// </summary>
/// <follows>litespec/core/use-cases#state-what-a-replay-does</follows>
/// <follows>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</follows>
public static class IdempotencyReplays
{
    /// <summary>The declaration type holding the keyed and exempt factories.</summary>
    private const string DeclarationTypeName = "IdempotencyDeclaration";

    /// <summary>The keyed declaration type holding the supplied-key factory.</summary>
    private const string KeyedDeclarationTypeName = "KeyedIdempotencyDeclaration";

    /// <summary>The factory method declaring a message keyed by a selector.</summary>
    private const string KeyedByMethodName = "KeyedBy";

    /// <summary>The factory method declaring a message keyed by its context.</summary>
    private const string KeyedByContextMethodName = "KeyedByContext";

    /// <summary>The factory method declaring a message keyed by a supplied key.</summary>
    private const string ForSuppliedKeyMethodName = "ForSuppliedKey";

    /// <summary>The factory method exempting a message from keyed idempotency.</summary>
    private const string ExemptMethodName = "Exempt";

    /// <summary>The declaration property naming the replay position.</summary>
    private const string ReplayPropertyName = "ReplayResult";

    /// <summary>
    ///     Reads whether the definition file replays the first result. A keyed root
    ///     (<c>IdempotencyDeclaration.KeyedBy&lt;T&gt;(...)</c>,
    ///     <c>IdempotencyDeclaration.KeyedByContext()</c>,
    ///     <c>KeyedIdempotencyDeclaration.ForSuppliedKey(...)</c>, or
    ///     <c>new KeyedIdempotencyDeclaration(...)</c>) reads the <c>ReplayResult</c>
    ///     its own chain states, in a <c>with</c> expression or a creation initializer,
    ///     enclosing or inside fluent calls such as <c>WithFingerprint</c> and
    ///     <c>ReleaseClaimWhen</c>: true for <c>ReplayResult = true</c>, false for false
    ///     and for a keyed root that states none, the default. An exempt declaration
    ///     and a replay position that is no literal state none, as does a file with
    ///     no keyed root. The first declaration in source order decides.
    /// </summary>
    /// <param name="root">The parsed definition file root.</param>
    /// <returns>True when the declaration replays the first result, false when it replays nothing, and null when it states no decidable position.</returns>
    /// <exception cref="ArgumentNullException">The root is null.</exception>
    public static bool? Of(SyntaxNode root)
    {
        if (root is null)
        {
            throw new ArgumentNullException(nameof(root));
        }

        foreach (var node in root.DescendantNodes())
        {
            if (node is InvocationExpressionSyntax invocation && IsExemptCall(invocation))
            {
                return null;
            }

            if (IsKeyedRoot(node))
            {
                return ScopedReplayOf(node);
            }
        }

        return null;
    }

    /// <summary>Whether the node is a keyed idempotency root.</summary>
    /// <param name="node">The node to test.</param>
    /// <returns>True for a keyed factory call or a keyed declaration creation; otherwise false.</returns>
    private static bool IsKeyedRoot(SyntaxNode node)
    {
        return node switch
        {
            InvocationExpressionSyntax invocation => IsKeyedCall(invocation),
            ObjectCreationExpressionSyntax creation => TypeNameOf(creation.Type) == KeyedDeclarationTypeName,
            _ => false,
        };
    }

    /// <summary>Whether the invocation calls a keyed factory on its declaration type.</summary>
    /// <param name="invocation">The invocation to test.</param>
    /// <returns>True when the invocation is a keyed root; otherwise false.</returns>
    private static bool IsKeyedCall(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member)
        {
            return false;
        }

        var receiver = RightmostName(member.Expression);
        var method = member.Name.Identifier.ValueText;

        return (receiver == DeclarationTypeName
                && (method == KeyedByMethodName || method == KeyedByContextMethodName))
            || (receiver == KeyedDeclarationTypeName && method == ForSuppliedKeyMethodName);
    }

    /// <summary>Whether the invocation calls the exempt factory on the idempotency declaration.</summary>
    /// <param name="invocation">The invocation to test.</param>
    /// <returns>True when the invocation exempts the message; otherwise false.</returns>
    private static bool IsExemptCall(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member)
        {
            return false;
        }

        return member.Name.Identifier.ValueText == ExemptMethodName
            && RightmostName(member.Expression) == DeclarationTypeName;
    }

    /// <summary>
    ///     Reads the replay position scoped to one keyed root: the assignments on
    ///     its own chain, from a creation initializer out through enclosing
    ///     <c>with</c> expressions and fluent calls. The outermost stated position
    ///     wins, as the declaration builds. A keyed root stating none replays
    ///     nothing, the pipeline default; a stated position that is no literal
    ///     decides nothing.
    /// </summary>
    /// <param name="candidate">The keyed root node.</param>
    /// <returns>The scoped replay position, or null when it is no literal.</returns>
    private static bool? ScopedReplayOf(SyntaxNode candidate)
    {
        var assignments = new List<AssignmentExpressionSyntax>();

        if (candidate is ObjectCreationExpressionSyntax creation)
        {
            CollectReplayAssignments(creation.Initializer, assignments);
        }

        var current = candidate;
        var walking = true;

        while (walking && current.Parent is { } parent)
        {
            switch (parent)
            {
                case ParenthesizedExpressionSyntax:
                    current = parent;
                    break;
                case WithExpressionSyntax withExpression when withExpression.Expression == current:
                    CollectReplayAssignments(withExpression.Initializer, assignments);
                    current = parent;
                    break;
                case MemberAccessExpressionSyntax memberAccess when memberAccess.Expression == current:
                    current = parent;
                    break;
                case InvocationExpressionSyntax invocation when IsFluentReceiver(invocation, current):
                    current = parent;
                    break;
                default:
                    walking = false;
                    break;
            }
        }

        if (assignments.Count == 0)
        {
            return false;
        }

        return LiteralOf(assignments[assignments.Count - 1].Right);
    }

    /// <summary>Whether the invocation calls a fluent method on the chain node.</summary>
    /// <param name="invocation">The invocation to test.</param>
    /// <param name="current">The chain node so far: the member access naming the fluent method.</param>
    /// <returns>True when the invocation's receiver is the chain node; otherwise false.</returns>
    private static bool IsFluentReceiver(InvocationExpressionSyntax invocation, SyntaxNode current) =>
        invocation.Expression == current;

    /// <summary>Collects the ReplayResult assignments of one initializer, in source order.</summary>
    /// <param name="initializer">The initializer to read, or null for none.</param>
    /// <param name="assignments">The assignments to append to.</param>
    private static void CollectReplayAssignments(
        InitializerExpressionSyntax? initializer, List<AssignmentExpressionSyntax> assignments)
    {
        if (initializer is null)
        {
            return;
        }

        foreach (var expression in initializer.Expressions)
        {
            if (expression is AssignmentExpressionSyntax assignment && IsReplayAssignment(assignment))
            {
                assignments.Add(assignment);
            }
        }
    }

    /// <summary>Whether the assignment writes the replay position: ReplayResult = ... in an initializer or a with-expression.</summary>
    /// <param name="assignment">The assignment to test.</param>
    /// <returns>True when the assignment writes ReplayResult; otherwise false.</returns>
    private static bool IsReplayAssignment(AssignmentExpressionSyntax assignment)
    {
        if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
        {
            return false;
        }

        return assignment.Left switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText == ReplayPropertyName,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText == ReplayPropertyName,
            _ => false,
        };
    }

    /// <summary>Reads a boolean literal, through any parentheses.</summary>
    /// <param name="expression">The expression to read.</param>
    /// <returns>The literal value, or null when the expression is no boolean literal.</returns>
    private static bool? LiteralOf(ExpressionSyntax expression)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        if (current is LiteralExpressionSyntax literal)
        {
            if (literal.IsKind(SyntaxKind.TrueLiteralExpression))
            {
                return true;
            }

            if (literal.IsKind(SyntaxKind.FalseLiteralExpression))
            {
                return false;
            }
        }

        return null;
    }

    /// <summary>Reads the rightmost name of an expression as written.</summary>
    /// <param name="expression">The expression to read.</param>
    /// <returns>The rightmost name, or null when the expression has none.</returns>
    private static string? RightmostName(ExpressionSyntax expression)
    {
        return expression switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            QualifiedNameSyntax qualified => SimpleNameText(qualified.Right),
            AliasQualifiedNameSyntax alias => SimpleNameText(alias.Name),
            MemberAccessExpressionSyntax member => SimpleNameText(member.Name),
            _ => null,
        };
    }

    /// <summary>Reads the rightmost written name of a type.</summary>
    /// <param name="type">The type to read.</param>
    /// <returns>The rightmost name, or null when the type has none.</returns>
    private static string? TypeNameOf(TypeSyntax type)
    {
        return type switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            QualifiedNameSyntax qualified => SimpleNameText(qualified.Right),
            AliasQualifiedNameSyntax alias => SimpleNameText(alias.Name),
            _ => null,
        };
    }

    /// <summary>Reads the written name of a simple name.</summary>
    /// <param name="name">The simple name to read.</param>
    /// <returns>The name as written.</returns>
    private static string SimpleNameText(SimpleNameSyntax name) => name.Identifier.ValueText;
}
