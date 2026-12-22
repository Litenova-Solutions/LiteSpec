using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Model.Roslyn;

/// <summary>
///     Every event type one file produces in code: each <c>RaiseDomainEvent(new X(...))</c> and each static
///     factory construction a producing call carries (<c>X.From(...)</c> or <c>X.For(...)</c> inside a
///     collect, publish or stage call; an uncalled factory definition produces nothing), each event a
///     <c>IDomainEventTranslator&lt;T&gt;</c> returns or yields and
///     each <c>To&lt;T&gt;()</c> a <c>TranslateDomainEvent&lt;T&gt;(...)</c> stages, each <c>StageDomainEvent&lt;T&gt;()</c>,
///     <c>HarvestDomainEvents(...)</c> and <c>StageCollectedEvents(...)</c> event, each event an
///     <c>IDomainEventCollector.Collect(...)</c> takes, each event an outbox call (<c>PublishAsync</c>,
///     <c>EnqueueAsync</c>, <c>StageAsync</c>, <c>AddAsync</c> and kin) carries, and each event a host
///     <c>Bridge*Handler</c> constructs. With a semantic model a produced type resolves to the symbol
///     it binds, or stays a simple name when the model binds no non-error symbol; without one it
///     resolves through the file's using directives and <c>using Alias = ...</c> aliases, takes the
///     enclosing namespace only when the file imports nothing, and otherwise stays a simple name. An
///     <c>IgnoreDomainEvent&lt;T&gt;()</c> call produces nothing.
/// </summary>
/// <follows>litespec/core/outbox#decide-every-domain-event-outcome</follows>
public static class EventProducers
{
    /// <summary>The method name that raises an event on an aggregate.</summary>
    private const string RaiseMethodName = "RaiseDomainEvent";

    /// <summary>The method name that stages the events a domain event translates.</summary>
    private const string TranslateMethodName = "TranslateDomainEvent";

    /// <summary>The method name that stages one event type unchanged.</summary>
    private const string StageMethodName = "StageDomainEvent";

    /// <summary>The method name that harvests raised domain events into the outbox.</summary>
    private const string HarvestMethodName = "HarvestDomainEvents";

    /// <summary>The method name that stages collected events.</summary>
    private const string StageCollectedMethodName = "StageCollectedEvents";

    /// <summary>The collector method that takes a produced event.</summary>
    private const string CollectMethodName = "Collect";

    /// <summary>The translator interface whose implementations produce their event.</summary>
    private const string TranslatorInterfaceName = "IDomainEventTranslator";

    /// <summary>The outbox call names that carry a produced event.</summary>
    private static readonly string[] OutboxMethodNames =
    [
        "PublishAsync", "EnqueueAsync", "StageAsync", "AddAsync", "AppendAsync", "WriteAsync",
        "Publish", "Enqueue", "Stage", "Add", "Append", "Write",
    ];

    /// <summary>
    ///     Reads every event type the file produces, in source order, without duplicates of one
    ///     qualified type, kind and line.
    /// </summary>
    /// <param name="tree">The parsed file to read.</param>
    /// <param name="semanticModel">The semantic model of the tree, or null to resolve types as written.</param>
    /// <returns>The produced event types, in source order.</returns>
    /// <exception cref="ArgumentNullException">The tree is null.</exception>
    public static IReadOnlyList<EventProducer> Of(SyntaxTree tree, SemanticModel? semanticModel = null)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }

        var root = tree.GetRoot();
        var aliases = AliasMapOf(root);
        var usings = UsingNamespacesOf(root);
        var declaredTypes = DeclaredTypesOf(root);
        var found = new List<EventProducer>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void AddQualified(string qualified, int line, string kind)
        {
            if (qualified.Length == 0 || !seen.Add(qualified + "|" + kind + "|" + line))
            {
                return;
            }

            found.Add(new EventProducer(SimpleOf(qualified), qualified, line, kind));
        }

        void Add(TypeSyntax type, SyntaxNode scope, int line, string kind) =>
            AddQualified(QualifiedNameOf(type, scope, aliases, usings, declaredTypes, semanticModel), line, kind);

        void AddCreation(ObjectCreationExpressionSyntax creation, string kind)
        {
            Add(creation.Type, creation, LineOf(tree, creation.Span), kind);
        }

        foreach (var node in root.DescendantNodes())
        {
            switch (node)
            {
                case InvocationExpressionSyntax invocation:
                    HandleInvocation(tree, invocation, Add, AddQualified, AddCreation, semanticModel);
                    break;
                case TypeDeclarationSyntax declaration when IsTranslator(declaration):
                    foreach (var creation in TranslatorCreations(declaration))
                    {
                        AddCreation(creation, "translator");
                    }

                    AddTranslatorFactories(tree, declaration, Add, AddQualified, semanticModel);
                    break;
                case TypeDeclarationSyntax bridge when IsBridgeHandler(bridge):
                    foreach (var creation in BridgeCreations(bridge))
                    {
                        AddCreation(creation, "bridge");
                    }

                    break;
            }
        }

        return found;
    }

    /// <summary>
    ///     Resolves a type as written to its namespace-qualified name: through the semantic model to the
    ///     symbol it binds when one reads, else a qualified name as written without <c>global::</c>, an
    ///     alias through the file's <c>using</c> alias map, a same-file declaration's namespace, and a
    ///     simple name in the enclosing namespace only on the syntax-only path when the file imports no namespace.
    /// </summary>
    /// <param name="type">The type as written.</param>
    /// <param name="scope">The node the type is written in.</param>
    /// <param name="semanticModel">The semantic model of the type's tree, or null to resolve as written.</param>
    /// <returns>The qualified name, or the simple name when no namespace holds it.</returns>
    /// <exception cref="ArgumentNullException">The type or scope is null.</exception>
    public static string QualifiedNameOf(TypeSyntax type, SyntaxNode scope, SemanticModel? semanticModel = null)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }

        if (scope is null)
        {
            throw new ArgumentNullException(nameof(scope));
        }

        var root = scope.SyntaxTree.GetRoot();

        return QualifiedNameOf(type, scope, AliasMapOf(root), UsingNamespacesOf(root), DeclaredTypesOf(root), semanticModel);
    }

    /// <summary>Reads the produced types one invocation carries, by the name it calls.</summary>
    /// <param name="tree">The parsed file.</param>
    /// <param name="invocation">The invocation to read.</param>
    /// <param name="add">Adds one produced type as written.</param>
    /// <param name="addQualified">Adds one produced type by its qualified name.</param>
    /// <param name="addCreation">Adds one produced type from its construction.</param>
    /// <param name="semanticModel">The semantic model of the tree, or null to resolve as written.</param>
    private static void HandleInvocation(
        SyntaxTree tree,
        InvocationExpressionSyntax invocation,
        Action<TypeSyntax, SyntaxNode, int, string> add,
        Action<string, int, string> addQualified,
        Action<ObjectCreationExpressionSyntax, string> addCreation,
        SemanticModel? semanticModel)
    {
        var name = InvocationName(invocation);
        var line = LineOf(tree, invocation.Span);

        if (name == RaiseMethodName)
        {
            foreach (var creation in ArgumentCreations(invocation, eventsOnly: false))
            {
                addCreation(creation, "raise");
            }

            AddFactoryArguments(invocation, "raise", add, addQualified, semanticModel);

            return;
        }

        if (name == TranslateMethodName)
        {
            // The produced types are the ones the translation stages: each To<T>() and each
            // constructed event in the call. The domain event type argument is consumed, not produced.
            foreach (var nested in invocation.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (InvocationName(nested) == "To")
                {
                    foreach (var target in TypeArgumentsOf(nested))
                    {
                        add(target, nested, LineOf(tree, nested.Span), "translate");
                    }
                }
            }

            foreach (var creation in invocation.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                if (SimpleName(creation.Type).EndsWith("Event", StringComparison.Ordinal))
                {
                    addCreation(creation, "translate");
                }
            }

            return;
        }

        if (name == StageMethodName)
        {
            foreach (var type in TypeArgumentsOf(invocation))
            {
                add(type, invocation, line, "stage");
            }

            foreach (var creation in ArgumentCreations(invocation, eventsOnly: false))
            {
                addCreation(creation, "stage");
            }

            AddFactoryArguments(invocation, "stage", add, addQualified, semanticModel);

            return;
        }

        if (name == HarvestMethodName || name == StageCollectedMethodName
            || name == CollectMethodName)
        {
            var kind = name == CollectMethodName ? "collect" : "harvest";

            foreach (var type in TypeArgumentsOf(invocation))
            {
                add(type, invocation, line, kind);
            }

            foreach (var creation in ArgumentCreations(invocation, eventsOnly: false))
            {
                addCreation(creation, kind);
            }

            AddFactoryArguments(invocation, kind, add, addQualified, semanticModel);

            return;
        }

        if (name is not null && OutboxMethodNames.Contains(name, StringComparer.Ordinal))
        {
            foreach (var type in TypeArgumentsOf(invocation))
            {
                add(type, invocation, line, "outbox");
            }

            foreach (var creation in ArgumentCreations(invocation, eventsOnly: false))
            {
                addCreation(creation, "outbox");
            }

            AddFactoryArguments(invocation, "outbox", add, addQualified, semanticModel);
        }
    }

    /// <summary>
    ///     Adds the event type of each static factory argument the invocation carries: an
    ///     <c>EventType.From(...)</c> or <c>EventType.For(...)</c> written directly, or held by a
    ///     local the invocation names. The caller that passes the factory result to the producing
    ///     call is the producer; the factory definition alone produces nothing.
    /// </summary>
    /// <param name="invocation">The producing invocation to read.</param>
    /// <param name="kind">The producing shape of the invocation.</param>
    /// <param name="add">Adds one produced type as written.</param>
    /// <param name="addQualified">Adds one produced type by its qualified name.</param>
    /// <param name="semanticModel">The semantic model of the tree, or null to resolve as written.</param>
    private static void AddFactoryArguments(
        InvocationExpressionSyntax invocation,
        string kind,
        Action<TypeSyntax, SyntaxNode, int, string> add,
        Action<string, int, string> addQualified,
        SemanticModel? semanticModel)
    {
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            var receiver = FactoryReceiverOf(argument.Expression)
                ?? LocalFactoryReceiver(invocation, argument.Expression);

            if (receiver is null)
            {
                continue;
            }

            var line = LineOf(invocation.SyntaxTree, argument.Span);

            if (SemanticQualifiedOf(receiver, semanticModel) is { } qualified)
            {
                if (SimpleOf(qualified).EndsWith("Event", StringComparison.Ordinal))
                {
                    addQualified(qualified, line, kind);
                }

                continue;
            }

            if (receiver is TypeSyntax type && SimpleName(type).EndsWith("Event", StringComparison.Ordinal))
            {
                add(type, type, line, kind);
            }
        }
    }

    /// <summary>The receiver type expression of a static factory call, or null when the expression calls no <c>From</c> or <c>For</c> factory.</summary>
    /// <param name="expression">The expression to read.</param>
    /// <returns>The factory receiver as written, or null.</returns>
    private static ExpressionSyntax? FactoryReceiverOf(ExpressionSyntax expression) =>
        expression is InvocationExpressionSyntax factory
        && InvocationName(factory) is "From" or "For"
        && factory.Expression is MemberAccessExpressionSyntax member
            ? member.Expression
            : null;

    /// <summary>The factory receiver a local naming expression holds, or null when it holds none.</summary>
    /// <param name="invocation">The invocation naming the local.</param>
    /// <param name="expression">The argument expression naming the local.</param>
    /// <returns>The factory receiver the local holds, or null.</returns>
    private static ExpressionSyntax? LocalFactoryReceiver(InvocationExpressionSyntax invocation, ExpressionSyntax expression)
    {
        if (expression is not IdentifierNameSyntax variable)
        {
            return null;
        }

        var scope = invocation.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();

        if (scope is null)
        {
            return null;
        }

        foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (declarator.Identifier.ValueText == variable.Identifier.ValueText
                && declarator.Initializer?.Value is { } initial)
            {
                return FactoryReceiverOf(initial);
            }
        }

        return null;
    }

    /// <summary>The constructions an invocation carries directly, or through a local it names.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <param name="eventsOnly">Whether only constructions of an <c>*Event</c> type count.</param>
    /// <returns>The carried constructions, in argument order.</returns>
    private static IEnumerable<ObjectCreationExpressionSyntax> ArgumentCreations(
        InvocationExpressionSyntax invocation,
        bool eventsOnly)
    {
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            ObjectCreationExpressionSyntax? creation = argument.Expression switch
            {
                ObjectCreationExpressionSyntax direct => direct,
                IdentifierNameSyntax variable => LocalCreation(invocation, variable.Identifier.ValueText),
                _ => null,
            };

            if (creation is not null
                && (!eventsOnly || SimpleName(creation.Type).EndsWith("Event", StringComparison.Ordinal)))
            {
                yield return creation;
            }
        }
    }

    /// <summary>The construction a local of the enclosing member holds, or null when it holds none.</summary>
    /// <param name="invocation">The invocation naming the local.</param>
    /// <param name="name">The local's name.</param>
    /// <returns>The local's construction, or null.</returns>
    private static ObjectCreationExpressionSyntax? LocalCreation(InvocationExpressionSyntax invocation, string name)
    {
        var scope = invocation.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();

        if (scope is null)
        {
            return null;
        }

        foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (declarator.Identifier.ValueText == name
                && declarator.Initializer?.Value is ObjectCreationExpressionSyntax creation)
            {
                return creation;
            }
        }

        return null;
    }

    /// <summary>Whether the declaration implements <c>IDomainEventTranslator&lt;T&gt;</c>.</summary>
    /// <param name="declaration">The type declaration to test.</param>
    /// <returns>True when a base type names the translator interface.</returns>
    private static bool IsTranslator(TypeDeclarationSyntax declaration)
    {
        if (declaration.BaseList is null)
        {
            return false;
        }

        foreach (var baseType in declaration.BaseList.Types)
        {
            GenericNameSyntax? generic = baseType.Type switch
            {
                GenericNameSyntax plain => plain,
                QualifiedNameSyntax qualified => qualified.Right as GenericNameSyntax,
                AliasQualifiedNameSyntax alias => alias.Name as GenericNameSyntax,
                _ => null,
            };

            if (generic is not null
                && string.Equals(generic.Identifier.ValueText, TranslatorInterfaceName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is a host bridge handler: its name opens with <c>Bridge</c> and closes with <c>Handler</c>.</summary>
    /// <param name="declaration">The type declaration to test.</param>
    /// <returns>True when the type name is a bridge handler name.</returns>
    private static bool IsBridgeHandler(TypeDeclarationSyntax declaration) =>
        declaration.Identifier.ValueText.StartsWith("Bridge", StringComparison.Ordinal)
        && declaration.Identifier.ValueText.EndsWith("Handler", StringComparison.Ordinal);

    /// <summary>The event constructions a translator directly produces: event-named constructions plus any returned or yielded constructions.</summary>
    /// <param name="declaration">The translator type declaration.</param>
    /// <returns>The event constructions produced by the translator.</returns>
    private static IEnumerable<ObjectCreationExpressionSyntax> TranslatorCreations(TypeDeclarationSyntax declaration)
    {
        foreach (var creation in declaration.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
        {
            if (SimpleName(creation.Type).EndsWith("Event", StringComparison.Ordinal)
                || creation.Parent is ReturnStatementSyntax or YieldStatementSyntax or ArrowExpressionClauseSyntax)
            {
                yield return creation;
            }
        }
    }

    /// <summary>Adds static <c>EventType.From(...)</c> or <c>EventType.For(...)</c> factory invocations inside a domain-event translator.</summary>
    /// <param name="tree">The syntax tree being walked.</param>
    /// <param name="declaration">The translator type declaration.</param>
    /// <param name="add">Adds one produced type as written.</param>
    /// <param name="addQualified">Adds one produced type by its qualified name.</param>
    /// <param name="semanticModel">The semantic model of the tree, or null to resolve as written.</param>
    private static void AddTranslatorFactories(
        SyntaxTree tree,
        TypeDeclarationSyntax declaration,
        Action<TypeSyntax, SyntaxNode, int, string> add,
        Action<string, int, string> addQualified,
        SemanticModel? semanticModel)
    {
        foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var receiver = FactoryReceiverOf(invocation);

            if (receiver is null)
            {
                continue;
            }

            var line = LineOf(tree, invocation.Span);

            if (SemanticQualifiedOf(receiver, semanticModel) is { } qualified)
            {
                if (SimpleOf(qualified).EndsWith("Event", StringComparison.Ordinal))
                {
                    addQualified(qualified, line, "translator");
                }

                continue;
            }

            if (receiver is TypeSyntax type && SimpleName(type).EndsWith("Event", StringComparison.Ordinal))
            {
                add(type, type, line, "translator");
            }
        }
    }

    /// <summary>The event constructions a bridge handler produces: event-named constructions plus top-level arguments to Collect/Publish/Stage.</summary>
    /// <param name="declaration">The bridge handler type declaration.</param>
    /// <returns>The event constructions produced by the bridge handler.</returns>
    private static IEnumerable<ObjectCreationExpressionSyntax> BridgeCreations(TypeDeclarationSyntax declaration)
    {
        foreach (var creation in declaration.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
        {
            if (SimpleName(creation.Type).EndsWith("Event", StringComparison.Ordinal)
                || (creation.Parent is ArgumentSyntax argument
                    && argument.Parent is ArgumentListSyntax list
                    && list.Parent is InvocationExpressionSyntax invocation
                    && InvocationName(invocation) is CollectMethodName or StageMethodName or "PublishAsync" or "Publish"))
            {
                yield return creation;
            }
        }
    }

    /// <summary>Reads the simple name an invocation calls.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>The called name, or null when the invocation calls no simple name.</returns>
    private static string? InvocationName(InvocationExpressionSyntax invocation)
    {
        switch (invocation.Expression)
        {
            case IdentifierNameSyntax plain:
                return plain.Identifier.ValueText;
            case GenericNameSyntax generic:
                return generic.Identifier.ValueText;
            case MemberAccessExpressionSyntax member:
                return member.Name.Identifier.ValueText;
            case MemberBindingExpressionSyntax binding:
                return binding.Name.Identifier.ValueText;
            default:
                return null;
        }
    }

    /// <summary>The type arguments an invocation writes, or null when it writes none.</summary>
    /// <param name="invocation">The invocation to read.</param>
    /// <returns>The type argument list's types, or null.</returns>
    private static SeparatedSyntaxList<TypeSyntax> TypeArgumentsOf(InvocationExpressionSyntax invocation)
    {
        GenericNameSyntax? generic = invocation.Expression switch
        {
            GenericNameSyntax plain => plain,
            MemberAccessExpressionSyntax member => member.Name as GenericNameSyntax,
            MemberBindingExpressionSyntax binding => binding.Name as GenericNameSyntax,
            _ => null,
        };

        return generic is null
            ? default
            : generic.TypeArgumentList.Arguments;
    }

    /// <summary>The file's <c>using Alias = ...</c> map: each alias to the qualified name it stands for.</summary>
    /// <param name="root">The file root.</param>
    /// <returns>The alias map, by alias name.</returns>
    private static Dictionary<string, string> AliasMapOf(SyntaxNode root)
    {
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var directive in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
        {
            if (directive.Alias is not null && directive.Name is not null)
            {
                aliases[directive.Alias.Name.Identifier.ValueText] =
                    StripGlobal(directive.Name.ToString());
            }
        }

        return aliases;
    }

    /// <summary>Resolves a type as written through the semantic model, else through aliases, same-file declarations and usings.</summary>
    /// <param name="type">The type as written.</param>
    /// <param name="scope">The node the type is written in.</param>
    /// <param name="aliases">The file's alias map.</param>
    /// <param name="usings">The file's plain using namespaces.</param>
    /// <param name="declaredTypes">The namespace of each type the file declares, by simple name.</param>
    /// <param name="semanticModel">The semantic model of the tree, or null to resolve as written.</param>
    /// <returns>The qualified name of the type.</returns>
    private static string QualifiedNameOf(
        TypeSyntax type,
        SyntaxNode scope,
        Dictionary<string, string> aliases,
        IReadOnlyList<string> usings,
        IReadOnlyDictionary<string, string> declaredTypes,
        SemanticModel? semanticModel)
    {
        switch (type)
        {
            case IdentifierNameSyntax plain:
                return ResolveSimple(plain.Identifier.ValueText, scope, aliases, usings, declaredTypes, semanticModel, type);
            case GenericNameSyntax generic:
                return ResolveSimple(generic.Identifier.ValueText, scope, aliases, usings, declaredTypes, semanticModel, type);
            case QualifiedNameSyntax qualified:
                return SemanticQualifiedOf(qualified, semanticModel)
                    ?? ResolveQualifiedText(StripGlobal(qualified.ToString()), aliases);
            case AliasQualifiedNameSyntax alias:
                if (SemanticQualifiedOf(alias, semanticModel) is { } semanticAlias)
                {
                    return semanticAlias;
                }

                var name = alias.Name.ToString();
                return aliases.TryGetValue(alias.Alias.Identifier.ValueText, out var target)
                    ? target + "." + name
                    : name;
            case ArrayTypeSyntax array:
                return QualifiedNameOf(array.ElementType, scope, aliases, usings, declaredTypes, semanticModel);
            case NullableTypeSyntax nullable:
                return QualifiedNameOf(nullable.ElementType, scope, aliases, usings, declaredTypes, semanticModel);
            default:
                return SemanticQualifiedOf(type, semanticModel) ?? SimpleName(type);
        }
    }

    /// <summary>Resolves one simple name: through the semantic model, the alias map, or a same-file declaration; in the scope's namespace only on the syntax-only path when the file imports nothing. A semantic model that binds no non-error symbol never takes the caller's namespace.</summary>
    /// <param name="name">The simple name as written.</param>
    /// <param name="scope">The node the name is written in.</param>
    /// <param name="aliases">The file's alias map.</param>
    /// <param name="usings">The file's plain using namespaces.</param>
    /// <param name="declaredTypes">The namespace of each type the file declares, by simple name.</param>
    /// <param name="semanticModel">The semantic model of the tree, or null to resolve as written.</param>
    /// <param name="written">The type as written, for semantic binding.</param>
    /// <returns>The qualified name of the simple name.</returns>
    private static string ResolveSimple(
        string name,
        SyntaxNode scope,
        Dictionary<string, string> aliases,
        IReadOnlyList<string> usings,
        IReadOnlyDictionary<string, string> declaredTypes,
        SemanticModel? semanticModel,
        TypeSyntax written)
    {
        if (SemanticQualifiedOf(written, semanticModel) is { } semantic)
        {
            return semantic;
        }

        if (aliases.TryGetValue(name, out var target))
        {
            return target;
        }

        if (declaredTypes.TryGetValue(name, out var declaredNamespace))
        {
            return declaredNamespace.Length == 0 ? name : declaredNamespace + "." + name;
        }

        if (semanticModel is not null || usings.Count > 0)
        {
            return name;
        }

        var space = NamespaceOf(scope);

        return space.Length == 0 ? name : space + "." + name;
    }

    /// <summary>
    ///     The namespace-qualified name a semantic model binds one written type or receiver expression
    ///     to, built from the symbol's namespace and containing types. Null when no model reads, or the
    ///     binding is an error type that names nothing yet.
    /// </summary>
    /// <param name="node">The type or receiver expression as written.</param>
    /// <param name="semanticModel">The semantic model of the node's tree, or null.</param>
    /// <returns>The qualified name of the bound symbol, or null.</returns>
    private static string? SemanticQualifiedOf(SyntaxNode node, SemanticModel? semanticModel)
    {
        if (semanticModel is null)
        {
            return null;
        }

        ISymbol? symbol = node switch
        {
            TypeSyntax type => semanticModel.GetSymbolInfo(type).Symbol,
            ExpressionSyntax expression => semanticModel.GetTypeInfo(expression).Type,
            _ => null,
        };

        if (symbol is not INamedTypeSymbol { Name.Length: > 0, TypeKind: not TypeKind.Error } named)
        {
            return null;
        }

        var parts = new List<string>();

        for (var current = named; current is not null; current = current.ContainingType)
        {
            parts.Add(current.Name);
        }

        parts.Reverse();
        var space = named.ContainingNamespace.IsGlobalNamespace
            ? ""
            : named.ContainingNamespace.ToDisplayString();

        return space.Length == 0 ? string.Join(".", parts) : space + "." + string.Join(".", parts);
    }

    /// <summary>The file's plain <c>using</c> namespaces, without aliases.</summary>
    /// <param name="root">The file root.</param>
    /// <returns>The imported namespace names as written.</returns>
    private static List<string> UsingNamespacesOf(SyntaxNode root)
    {
        var usings = new List<string>();

        foreach (var directive in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
        {
            if (directive.Alias is null && directive.Name is not null)
            {
                usings.Add(StripGlobal(directive.Name.ToString()));
            }
        }

        return usings;
    }

    /// <summary>The namespace of each type the file declares, by simple type name; a name two namespaces declare keeps the first.</summary>
    /// <param name="root">The file root.</param>
    /// <returns>The declaring namespace of each declared type, by simple name.</returns>
    private static Dictionary<string, string> DeclaredTypesOf(SyntaxNode root)
    {
        var declared = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (!declared.ContainsKey(declaration.Identifier.ValueText))
            {
                declared[declaration.Identifier.ValueText] = NamespaceOf(declaration);
            }
        }

        return declared;
    }

    /// <summary>Resolves a dotted name as written through the alias map's first segment.</summary>
    /// <param name="text">The dotted name without <c>global::</c>.</param>
    /// <param name="aliases">The file's alias map.</param>
    /// <returns>The qualified name.</returns>
    private static string ResolveQualifiedText(string text, Dictionary<string, string> aliases)
    {
        var dot = text.IndexOf('.');

        if (dot > 0 && aliases.TryGetValue(text.Substring(0, dot), out var target))
        {
            return target + text.Substring(dot);
        }

        return text;
    }

    /// <summary>Reads the simple name of a type as written.</summary>
    /// <param name="type">The type as written.</param>
    /// <returns>The simple name, or null when the type has none.</returns>
    private static string SimpleName(TypeSyntax type)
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
            case ArrayTypeSyntax array:
                return SimpleName(array.ElementType);
            case NullableTypeSyntax nullable:
                return SimpleName(nullable.ElementType);
            default:
                return type.ToString();
        }
    }

    /// <summary>The simple name at the end of a qualified name.</summary>
    /// <param name="qualified">The qualified name.</param>
    /// <returns>The text after the last dot, or the whole name.</returns>
    private static string SimpleOf(string qualified)
    {
        var dot = qualified.LastIndexOf('.');

        return dot >= 0 ? qualified.Substring(dot + 1) : qualified;
    }

    /// <summary>Strips one leading <c>global::</c> from a name as written.</summary>
    /// <param name="name">The name as written.</param>
    /// <returns>The name without the global qualifier.</returns>
    private static string StripGlobal(string name) =>
        name.StartsWith("global::", StringComparison.Ordinal) ? name.Substring("global::".Length) : name;

    /// <summary>The 1-based line a span starts on.</summary>
    /// <param name="tree">The parsed file.</param>
    /// <param name="span">The span to locate.</param>
    /// <returns>The 1-based line.</returns>
    private static int LineOf(SyntaxTree tree, Microsoft.CodeAnalysis.Text.TextSpan span) =>
        tree.GetLineSpan(span).StartLinePosition.Line + 1;

    /// <summary>The namespace holding a node, innermost first, or empty in the global namespace.</summary>
    /// <param name="node">The node to locate.</param>
    /// <returns>The enclosing namespace name, or empty.</returns>
    private static string NamespaceOf(SyntaxNode node)
    {
        for (var current = node; current is not null; current = current.Parent)
        {
            if (current is BaseNamespaceDeclarationSyntax space)
            {
                return space.Name.ToString();
            }
        }

        return "";
    }
}
