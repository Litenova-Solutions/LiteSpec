using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Model.Roslyn;

/// <summary>
///     The outbox decision each domain event type carries in composition code. The CLI
///     reader collects these, so the outbox decision check can hold them to the records.
/// </summary>
/// <follows>litespec/core/outbox#decide-every-domain-event-outcome</follows>
public static class OutboxDecisions
{
    /// <summary>The method name that drops a domain event from the outbox.</summary>
    private const string IgnoreMethodName = "IgnoreDomainEvent";

    /// <summary>The method name that stages the events a domain event translates.</summary>
    private const string TranslateMethodName = "TranslateDomainEvent";

    /// <summary>The method name that stages one domain event type unchanged.</summary>
    private const string StageMethodName = "StageDomainEvent";

    /// <summary>The method name that stages every subscribed domain event.</summary>
    private const string StageSubscribedMethodName = "StageSubscribedDomainEvents";

    /// <summary>The translator interface whose implementations stage their event.</summary>
    private const string TranslatorInterfaceName = "IDomainEventTranslator";

    /// <summary>
    ///     Reads the outbox decision of each domain event type the file decides, in source order: each
    ///     <c>IgnoreDomainEvent&lt;T&gt;()</c>, <c>TranslateDomainEvent&lt;T&gt;(...)</c> and
    ///     <c>StageDomainEvent&lt;T&gt;()</c> call, on any receiver or none, with the decided type taken
    ///     from the first type argument, and each non-abstract class with no type parameters implementing
    ///     <c>IDomainEventTranslator&lt;T&gt;</c>. A call through any other name, or without a type
    ///     argument, decides nothing here.
    /// </summary>
    /// <param name="tree">The parsed file to read.</param>
    /// <returns>The stated decisions, in source order.</returns>
    /// <exception cref="ArgumentNullException">The tree is null.</exception>
    public static IReadOnlyList<OutboxDecision> Of(SyntaxTree tree)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }

        var found = new List<OutboxDecision>();

        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            switch (node)
            {
                case InvocationExpressionSyntax invocation:
                    if (DecisionOf(invocation) is (string name, bool ignored))
                    {
                        found.Add(new OutboxDecision(
                            name,
                            ignored,
                            tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1));
                    }

                    break;
                case ClassDeclarationSyntax declaration:
                    AddTranslatorDecisions(tree, found, declaration, declaration.Modifiers, declaration.TypeParameterList, declaration.BaseList);
                    break;
                case RecordDeclarationSyntax record
                    when record.ClassOrStructKeyword.IsKind(SyntaxKind.ClassKeyword):
                    AddTranslatorDecisions(tree, found, record, record.Modifiers, record.TypeParameterList, record.BaseList);
                    break;
            }
        }

        return found;
    }

    /// <summary>
    ///     Whether the file stages every subscribed domain event: any
    ///     <c>StageSubscribedDomainEvents()</c> call, on any receiver or none.
    /// </summary>
    /// <param name="tree">The parsed file to read.</param>
    /// <returns>True when the file holds the subscribed staging call.</returns>
    /// <exception cref="ArgumentNullException">The tree is null.</exception>
    public static bool StagesSubscribedEvents(SyntaxTree tree)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }

        return tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Any(IsStageSubscribedCall);
    }

    /// <summary>Whether the invocation is a subscribed staging call, on any receiver or none.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>True when the invocation calls the subscribed staging method.</returns>
    private static bool IsStageSubscribedCall(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText == StageSubscribedMethodName,
            MemberAccessExpressionSyntax member when member.Name is IdentifierNameSyntax called =>
                called.Identifier.ValueText == StageSubscribedMethodName,
            _ => false,
        };

    /// <summary>Adds the decision of each translator interface a type declaration implements.</summary>
    /// <param name="tree">The parsed file the declaration sits in.</param>
    /// <param name="found">The decisions the declaration adds to.</param>
    /// <param name="declaration">The type declaration to read.</param>
    /// <param name="modifiers">The modifiers of the declaration.</param>
    /// <param name="typeParameters">The type parameters of the declaration, or null when it declares none.</param>
    /// <param name="baseList">The base list of the declaration, or null when it holds none.</param>
    private static void AddTranslatorDecisions(
        SyntaxTree tree,
        List<OutboxDecision> found,
        BaseTypeDeclarationSyntax declaration,
        SyntaxTokenList modifiers,
        TypeParameterListSyntax? typeParameters,
        BaseListSyntax? baseList)
    {
        if (modifiers.Any(static modifier => modifier.IsKind(SyntaxKind.AbstractKeyword))
            || typeParameters is not null
            || baseList is null)
        {
            return;
        }

        foreach (var baseType in baseList.Types)
        {
            if (TranslatorEventName(baseType) is string name)
            {
                found.Add(new OutboxDecision(
                    name,
                    false,
                    tree.GetLineSpan(declaration.Identifier.Span).StartLinePosition.Line + 1));
            }
        }
    }

    /// <summary>Reads the event type a translator base type decides, or null when it decides none.</summary>
    /// <param name="baseType">The base type to read.</param>
    /// <returns>The simple event type name, or null when the base type is no translator.</returns>
    private static string? TranslatorEventName(BaseTypeSyntax baseType)
    {
        GenericNameSyntax? generic = baseType.Type switch
        {
            GenericNameSyntax plain => plain,
            QualifiedNameSyntax qualified => qualified.Right as GenericNameSyntax,
            AliasQualifiedNameSyntax alias => alias.Name as GenericNameSyntax,
            _ => null,
        };

        if (generic is null
            || !string.Equals(generic.Identifier.ValueText, TranslatorInterfaceName, StringComparison.Ordinal)
            || generic.TypeArgumentList.Arguments.Count != 1)
        {
            return null;
        }

        return SimpleName(generic.TypeArgumentList.Arguments[0]);
    }

    /// <summary>Reads the decision one invocation states, or null when it states none.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>The decided event type name with whether it is ignored, or null when the invocation is no outbox decision.</returns>
    private static (string EventType, bool Ignored)? DecisionOf(InvocationExpressionSyntax invocation)
    {
        GenericNameSyntax? called;
        bool ignored;

        switch (invocation.Expression)
        {
            case GenericNameSyntax generic when generic.Identifier.ValueText == IgnoreMethodName:
                called = generic;
                ignored = true;
                break;
            case GenericNameSyntax generic when generic.Identifier.ValueText == TranslateMethodName:
                called = generic;
                ignored = false;
                break;
            case GenericNameSyntax generic when generic.Identifier.ValueText == StageMethodName:
                called = generic;
                ignored = false;
                break;
            case MemberAccessExpressionSyntax member when member.Name is GenericNameSyntax generic
                && generic.Identifier.ValueText == IgnoreMethodName:
                called = generic;
                ignored = true;
                break;
            case MemberAccessExpressionSyntax member when member.Name is GenericNameSyntax generic
                && generic.Identifier.ValueText == TranslateMethodName:
                called = generic;
                ignored = false;
                break;
            case MemberAccessExpressionSyntax member when member.Name is GenericNameSyntax generic
                && generic.Identifier.ValueText == StageMethodName:
                called = generic;
                ignored = false;
                break;
            default:
                return null;
        }

        var arguments = called.TypeArgumentList.Arguments;

        if (arguments.Count == 0)
        {
            return null;
        }

        return SimpleName(arguments[0]) is string name ? (name, ignored) : null;
    }

    /// <summary>Reads the simple name of a type as written.</summary>
    /// <param name="type">The type as written.</param>
    /// <returns>The simple name, or null when the type has none.</returns>
    private static string? SimpleName(TypeSyntax type)
    {
        switch (type)
        {
            case IdentifierNameSyntax plain:
                return plain.Identifier.ValueText;
            case GenericNameSyntax generic:
                return generic.Identifier.ValueText;
            case QualifiedNameSyntax qualified:
                return qualified.Right.Identifier.ValueText;
            case AliasQualifiedNameSyntax alias:
                return alias.Name.Identifier.ValueText;
            default:
                return null;
        }
    }
}
