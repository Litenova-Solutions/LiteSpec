using System.IO;
using LiteSpec.Cli.Model.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>
///     The dispatch calls a class makes: commands through <c>ICommandMediator</c>, queries
///     through <c>IQueryMediator</c>, events through a publisher or the outbox, notifications
///     through a messenger, notifier or sender, and a call on an interface anchored to an
///     external-system record as a calls edge.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
static class DispatchReader
{
    /// <summary>
    ///     The dispatch calls a class makes, direct and through a helper, in line order.
    /// </summary>
    /// <param name="declared">The class declaration.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <param name="helpers">The helper index of this read.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <returns>The dispatch calls the class makes, in line order.</returns>
    public static List<CodeDispatch> DispatchesOf(
        BaseTypeDeclarationSyntax declared,
        SyntaxTree tree,
        string file,
        Dictionary<string, List<CalledMethod>> helpers,
        QualifiedKinds qualified)
    {
        var receivers = ClassDetailsReader.ReceiverTypes(declared);

        if (receivers.Count == 0)
        {
            return [];
        }

        var found = ScanDispatches(declared, receivers, tree, file, qualified)
            .Select(entry => entry.Dispatch)
            .ToList();
        found.AddRange(CalledMethodDispatchReader.HelperDispatches(declared, tree, file, receivers, helpers, qualified));
        found.AddRange(TransitiveDispatches(declared, tree, file, receivers, qualified, found));

        found.Sort((left, right) =>
        {
            var line = left.Line.CompareTo(right.Line);

            if (line != 0)
            {
                return line;
            }

            var target = string.Compare(left.Target, right.Target, StringComparison.Ordinal);

            return target != 0
                ? target
                : string.Compare(left.Via ?? "", right.Via ?? "", StringComparison.Ordinal);
        });

        return found;
    }

    /// <summary>
    ///     The dispatch calls reachable from one specific method on a class (such as a single
    ///     <c>LoadAsync(TMessage, ...)</c> overload on a multi-overload context loader),
    ///     including intra-class private helpers called by that method and same-folder helpers
    ///     to which a held receiver is passed.
    /// </summary>
    /// <param name="declared">The declaring class.</param>
    /// <param name="entryMethod">The entry method to trace from.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <param name="helpers">The helper index of this read.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <returns>The dispatch calls reachable from <paramref name="entryMethod" />, in line order.</returns>
    public static List<CodeDispatch> DispatchesOfMethod(
        BaseTypeDeclarationSyntax declared,
        MethodDeclarationSyntax entryMethod,
        SyntaxTree tree,
        string file,
        Dictionary<string, List<CalledMethod>> helpers,
        QualifiedKinds qualified)
    {
        var receivers = ClassDetailsReader.ReceiverTypes(declared);
        if (receivers.Count == 0 || declared is not TypeDeclarationSyntax typed)
        {
            return [];
        }

        var classMethodsByName = typed.Members
            .OfType<MethodDeclarationSyntax>()
            .Where(candidate => candidate.Identifier.ValueText != "LoadAsync")
            .GroupBy(candidate => candidate.Identifier.ValueText, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var reachableMethods = new List<MethodDeclarationSyntax> { entryMethod };
        var visitedMethods = new HashSet<MethodDeclarationSyntax> { entryMethod };
        var methodQueue = new Queue<MethodDeclarationSyntax>();
        methodQueue.Enqueue(entryMethod);

        while (methodQueue.Count > 0)
        {
            var current = methodQueue.Dequeue();
            var scope = (SyntaxNode?)current.Body ?? current.ExpressionBody;
            if (scope is null)
            {
                continue;
            }

            foreach (var call in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var calleeName = call.Expression switch
                {
                    IdentifierNameSyntax bare => bare.Identifier.ValueText,
                    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } thisAccess => thisAccess.Name.Identifier.ValueText,
                    MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax typeRef } memberAccess
                        when string.Equals(typeRef.Identifier.ValueText, typed.Identifier.ValueText, StringComparison.Ordinal) =>
                        memberAccess.Name.Identifier.ValueText,
                    _ => null,
                };

                if (calleeName is null || !classMethodsByName.TryGetValue(calleeName, out var overloads))
                {
                    continue;
                }

                foreach (var targetMethod in overloads)
                {
                    if (visitedMethods.Add(targetMethod))
                    {
                        reachableMethods.Add(targetMethod);
                        methodQueue.Enqueue(targetMethod);
                    }
                }
            }
        }

        var found = new List<CodeDispatch>();
        foreach (var reachable in reachableMethods)
        {
            found.AddRange(ScanDispatches(reachable, receivers, tree, file, qualified).Select(item => item.Dispatch));
        }

        var allHelperDispatches = CalledMethodDispatchReader.HelperDispatches(declared, tree, file, receivers, helpers, qualified);
        var allTransitive = TransitiveDispatches(declared, tree, file, receivers, qualified, found);
        var reachableLineRanges = reachableMethods
            .Select(m =>
            {
                var span = tree.GetLineSpan(m.Span);
                return (Start: span.StartLinePosition.Line + 1, End: span.EndLinePosition.Line + 1);
            })
            .ToList();

        foreach (var candidate in allHelperDispatches.Concat(allTransitive))
        {
            if (reachableLineRanges.Any(range => candidate.Line >= range.Start && candidate.Line <= range.End))
            {
                found.Add(candidate);
            }
        }

        found.Sort((left, right) =>
        {
            var line = left.Line.CompareTo(right.Line);
            if (line != 0)
            {
                return line;
            }

            var target = string.Compare(left.Target, right.Target, StringComparison.Ordinal);
            return target != 0
                ? target
                : string.Compare(left.Via ?? "", right.Via ?? "", StringComparison.Ordinal);
        });

        return found;
    }

    /// <summary>
    ///     The dispatches a scope makes through its receivers, each with the receiver name
    ///     that carried it, so a helper's dispatch is attributed only through the receiver
    ///     the caller passes.
    /// </summary>
    /// <param name="scope">The scope to scan.</param>
    /// <param name="receivers">The names the scope may call, each with its type.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <returns>The dispatches the scope makes through its receivers.</returns>
    public static List<(string Receiver, CodeDispatch Dispatch)> ScanDispatches(
        SyntaxNode scope,
        Dictionary<string, string> receivers,
        SyntaxTree tree,
        string file,
        QualifiedKinds qualified)
    {
        var found = new List<(string Receiver, CodeDispatch Dispatch)>();

        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax member)
            {
                continue;
            }

            var receiver = member.Expression switch
            {
                IdentifierNameSyntax plain => plain.Identifier.ValueText,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access => access.Name.Identifier.ValueText,
                _ => null,
            };

            if (receiver is null)
            {
                continue;
            }

            // A per-record unit of work resolves its own mediator from a scope it opens, so a
            // receiver the class neither injects nor holds may still be a local it resolved.
            var type = receivers.TryGetValue(receiver, out var injected)
                ? injected
                : CalledMethodDispatchReader.LocalType(invocation, receiver);

            if (type is null)
            {
                continue;
            }

            var kind = DotnetNames.KindOf(type);
            var method = member.Name.Identifier.ValueText;
            var line = tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1;

            if (kind == "ICommandMediator" && method == "SendAsync")
            {
                if (MessageTarget(invocation, templateCounts: false, tree, file) is { } runs)
                {
                    found.Add((receiver, new CodeDispatch("runs", runs.Target, "", file, line)));
                }
            }
            else if (kind == "IQueryMediator" && method == "QueryAsync")
            {
                if (MessageTarget(invocation, templateCounts: false, tree, file) is { } queries)
                {
                    found.Add((receiver, new CodeDispatch("queries", queries.Target, "", file, line)));
                }
            }
            else if (PublishesThrough(kind))
            {
                if (MessageTarget(invocation, templateCounts: false, tree, file) is { } published)
                {
                    found.Add((receiver, new CodeDispatch("publishes", published.Target, "", file, line)));
                }
            }
            else if (SendsThrough(kind))
            {
                if (MessageTarget(invocation, templateCounts: true, tree, file) is { } sends)
                {
                    // A message built from a rendered template names that template: the key the
                    // enclosing method passes to Render is the notification the send carries.
                    if (sends.Detail == "type" && RenderedTemplate(invocation) is { } rendered)
                    {
                        sends = (rendered, "template");
                    }

                    found.Add((receiver, new CodeDispatch("sends", sends.Target, sends.Detail, file, line)));
                }
            }
            else if (!ExcludedReceiver(kind) && qualified.IsExternalPort(scope, kind))
            {
                found.Add((receiver, new CodeDispatch("calls", method, kind, file, line)));
            }
        }

        return found;
    }

    /// <summary>Whether a receiver kind publishes events: a publisher or the outbox.</summary>
    /// <param name="kind">The receiver kind.</param>
    /// <returns>True when a receiver kind publishes events.</returns>
    public static bool PublishesThrough(string kind) =>
        kind.EndsWith("Publisher", StringComparison.Ordinal)
        || kind.Contains("Outbox", StringComparison.Ordinal);

    /// <summary>Whether a receiver kind sends notifications: a messenger, notifier, sender, or notification dispatcher.</summary>
    /// <param name="kind">The receiver kind.</param>
    /// <returns>True when a receiver kind sends notifications.</returns>
    public static bool SendsThrough(string kind) =>
        kind.Contains("Messenger", StringComparison.Ordinal)
        || kind.EndsWith("Notifier", StringComparison.Ordinal)
        || kind.EndsWith("Sender", StringComparison.Ordinal)
        || kind.EndsWith("NotificationDispatcher", StringComparison.Ordinal);

    /// <summary>Whether a held receiver kind can carry a dispatch the checks read.</summary>
    /// <param name="type">The held receiver type.</param>
    /// <param name="scope">The scope the name is written in.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <returns>True when a held receiver kind can carry a dispatch the checks read.</returns>
    public static bool DispatchCapable(string type, SyntaxNode scope, QualifiedKinds qualified)
    {
        var kind = DotnetNames.KindOf(type);

        return kind is "ICommandMediator" or "IQueryMediator"
            || PublishesThrough(kind)
            || SendsThrough(kind)
            || (!ExcludedReceiver(kind) && qualified.IsExternalPort(scope, kind));
    }

    /// <summary>
    ///     The message a dispatch call carries: the constructed type, or the template key when
    ///     the call sends through the messenger. A topic or key first with the message second
    ///     reads the message. Null when the call names neither.
    /// </summary>
    /// <param name="invocation">The dispatch invocation.</param>
    /// <param name="templateCounts">Whether a template key first names the message.</param>
    /// <returns>The message a dispatch call carries, or null when it names neither.</returns>
    public static (string Target, string Detail)? MessageTarget(InvocationExpressionSyntax invocation, bool templateCounts) =>
        MessageTarget(invocation, templateCounts, invocation.SyntaxTree, invocation.SyntaxTree.FilePath);

    /// <summary>
    ///     The message a dispatch call carries: the constructed type, a helper factory return type,
    ///     or the template key when the call sends through the messenger.
    /// </summary>
    /// <param name="invocation">The dispatch invocation.</param>
    /// <param name="templateCounts">Whether a template key first names the message.</param>
    /// <param name="tree">The parsed syntax tree holding the invocation.</param>
    /// <param name="file">The file path holding the invocation.</param>
    /// <returns>The message a dispatch call carries, or null when it names neither.</returns>
    public static (string Target, string Detail)? MessageTarget(
        InvocationExpressionSyntax invocation,
        bool templateCounts,
        SyntaxTree tree,
        string file)
    {
        var args = invocation.ArgumentList.Arguments;

        if (args.Count == 0)
        {
            return null;
        }

        if (args.Count > 1
            && args[0].Expression is LiteralExpressionSyntax
            && ConstructionOf(args[1].Expression, invocation, tree, file) is { } second)
        {
            return (second, "type");
        }

        if (ConstructionOf(args[0].Expression, invocation, tree, file) is { } first)
        {
            return (first, "type");
        }

        if (templateCounts
            && args[0].Expression is LiteralExpressionSyntax literal
            && literal.Token.Value is string text
            && text.Length > 0)
        {
            return (text, "template");
        }

        return null;
    }

    /// <summary>
    ///     The template key the send's enclosing method renders: the string literal passed first to a
    ///     call named Render. Null when the method renders no template, or renders more than one.
    /// </summary>
    /// <param name="send">The send invocation.</param>
    /// <returns>The template key the send's enclosing method renders, or null when it renders none or several.</returns>
    public static string? RenderedTemplate(InvocationExpressionSyntax send)
    {
        var scope = send.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();

        if (scope is null)
        {
            return null;
        }

        var keys = scope.DescendantNodes()
                        .OfType<InvocationExpressionSyntax>()
                        .Where(call => call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Render" }
                                       && call.ArgumentList.Arguments.Count > 0
                                       && call.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax { Token.Value: string })
                        .Select(call => (string)((LiteralExpressionSyntax)call.ArgumentList.Arguments[0].Expression).Token.Value!)
                        .Distinct(StringComparer.Ordinal)
                        .ToList();

        return keys.Count == 1 ? keys[0] : null;
    }

    /// <summary>The constructed type an argument carries, directly or through a local it names.</summary>
    /// <param name="expression">The argument expression.</param>
    /// <param name="invocation">The dispatch invocation.</param>
    /// <returns>The constructed type an argument carries, or null when it carries none.</returns>
    public static string? ConstructionOf(ExpressionSyntax expression, InvocationExpressionSyntax invocation) =>
        ConstructionOf(expression, invocation, invocation.SyntaxTree, invocation.SyntaxTree.FilePath);

    /// <summary>The constructed type an argument carries, directly, through a local, or through a same-folder helper return type.</summary>
    /// <param name="expression">The argument expression.</param>
    /// <param name="invocation">The dispatch invocation.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file path.</param>
    /// <returns>The constructed type an argument carries, or null when it carries none.</returns>
    public static string? ConstructionOf(ExpressionSyntax expression, InvocationExpressionSyntax invocation, SyntaxTree tree, string file) =>
        Unwrap(expression) switch
        {
            ObjectCreationExpressionSyntax creation => DotnetNames.SimpleTypeName(creation.Type),
            InvocationExpressionSyntax factoryCall => FactoryMessageTypeOf(factoryCall, tree, file),
            MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Command" } access =>
                Unwrap(access.Expression) is IdentifierNameSyntax local
                    ? LocalConstruction(invocation, local.Identifier.ValueText, tree, file)
                    : ConstructionOf(access.Expression, invocation, tree, file),
            PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression) =>
                ConstructionOf(postfix.Operand, invocation, tree, file),
            IdentifierNameSyntax variable => LocalConstruction(invocation, variable.Identifier.ValueText, tree, file),
            _ => null,
        };

    /// <summary>The type a local builds or declares before the call, for a message held in a local or tuple deconstruction.</summary>
    /// <param name="invocation">The dispatch invocation.</param>
    /// <param name="name">The local's name.</param>
    /// <returns>The type a local builds or declares before the call, or null when it names none.</returns>
    public static string? LocalConstruction(InvocationExpressionSyntax invocation, string name) =>
        LocalConstruction(invocation, name, invocation.SyntaxTree, invocation.SyntaxTree.FilePath);

    /// <summary>The type a local builds or declares before the call, resolving same-folder helper return types.</summary>
    /// <param name="invocation">The dispatch invocation.</param>
    /// <param name="name">The local's name.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file path.</param>
    /// <returns>The type a local builds or declares before the call, or null when it names none.</returns>
    public static string? LocalConstruction(InvocationExpressionSyntax invocation, string name, SyntaxTree tree, string file)
    {
        var scope = invocation.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();

        if (scope is null)
        {
            return null;
        }

        foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (declarator.Identifier.ValueText != name)
            {
                continue;
            }

            if (declarator.Initializer?.Value is { } initializer
                && FactoryOrCreationTypeOf(initializer, tree, file) is { } created)
            {
                return created;
            }

            // A local declared with its message type names the message however it is built,
            // for example by a factory method on a posting.
            if (declarator.Parent is VariableDeclarationSyntax { Type: { IsVar: false } declaredType })
            {
                return UnwrapMessageReturnType(declaredType) ?? DotnetNames.SimpleTypeName(declaredType);
            }
        }

        foreach (var pattern in scope.DescendantNodes().OfType<DeclarationPatternSyntax>())
        {
            if (pattern.Designation is SingleVariableDesignationSyntax singlePattern
                && singlePattern.Identifier.ValueText == name)
            {
                if (!pattern.Type.IsVar)
                {
                    return UnwrapMessageReturnType(pattern.Type) ?? DotnetNames.SimpleTypeName(pattern.Type);
                }

                if (pattern.Ancestors().OfType<IsPatternExpressionSyntax>().FirstOrDefault() is { } isExpr
                    && FactoryOrCreationTypeOf(isExpr.Expression, tree, file) is { } patternBuilt)
                {
                    return patternBuilt;
                }
            }
        }

        foreach (var recursive in scope.DescendantNodes().OfType<RecursivePatternSyntax>())
        {
            if (recursive.Designation is SingleVariableDesignationSyntax singleRec
                && singleRec.Identifier.ValueText == name)
            {
                if (recursive.Type is { IsVar: false } recType)
                {
                    return UnwrapMessageReturnType(recType) ?? DotnetNames.SimpleTypeName(recType);
                }

                if (recursive.Ancestors().OfType<IsPatternExpressionSyntax>().FirstOrDefault() is { } isExpr
                    && FactoryOrCreationTypeOf(isExpr.Expression, tree, file) is { } recBuilt)
                {
                    return recBuilt;
                }
            }
        }

        foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
            {
                continue;
            }

            if (assignment.Left is DeclarationExpressionSyntax { Designation: ParenthesizedVariableDesignationSyntax paren }
                && paren.Variables.Count >= 1
                && paren.Variables[0] is SingleVariableDesignationSyntax first
                && first.Identifier.ValueText == name
                && FactoryOrCreationTypeOf(assignment.Right, tree, file) is { } tupleMessage)
            {
                return tupleMessage;
            }

            if (assignment.Left is TupleExpressionSyntax tuple && tuple.Arguments.Count >= 1)
            {
                var firstArg = tuple.Arguments[0].Expression;

                if (firstArg is DeclarationExpressionSyntax { Designation: SingleVariableDesignationSyntax single } decl
                    && single.Identifier.ValueText == name)
                {
                    if (!decl.Type.IsVar)
                    {
                        return DotnetNames.SimpleTypeName(decl.Type);
                    }

                    if (FactoryOrCreationTypeOf(assignment.Right, tree, file) is { } declTupleMessage)
                    {
                        return declTupleMessage;
                    }
                }
                else if (firstArg is IdentifierNameSyntax plain
                    && plain.Identifier.ValueText == name
                    && FactoryOrCreationTypeOf(assignment.Right, tree, file) is { } assignedTupleMessage)
                {
                    return assignedTupleMessage;
                }
            }

            if (assignment.Left is IdentifierNameSyntax target
                && target.Identifier.ValueText == name
                && FactoryOrCreationTypeOf(assignment.Right, tree, file) is { } assignedMessage)
            {
                return assignedMessage;
            }
        }

        return null;
    }

    /// <summary>The message type name built by an object creation, a dispatch/helper factory call, or a <c>.Command</c> member access on one.</summary>
    /// <param name="expression">The initializer or right-hand expression.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file path.</param>
    /// <returns>The simple message type name, or null when the expression builds none.</returns>
    private static string? FactoryOrCreationTypeOf(ExpressionSyntax expression, SyntaxTree tree, string file)
    {
        var current = Unwrap(expression);

        while (true)
        {
            if (current is AwaitExpressionSyntax awaited)
            {
                current = Unwrap(awaited.Expression);
                continue;
            }

            if (current is PostfixUnaryExpressionSyntax postfix && postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression))
            {
                current = Unwrap(postfix.Operand);
                continue;
            }

            if (current is InvocationExpressionSyntax configured
                && configured.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ConfigureAwait" } cfgMember)
            {
                current = Unwrap(cfgMember.Expression);
                continue;
            }

            break;
        }

        return current switch
        {
            ObjectCreationExpressionSyntax creation => DotnetNames.SimpleTypeName(creation.Type),
            InvocationExpressionSyntax factoryCall => FactoryMessageTypeOf(factoryCall, tree, file),
            MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Command" } access =>
                FactoryOrCreationTypeOf(access.Expression, tree, file),
            _ => null,
        };
    }

    /// <summary>The message type name returned by a <c>{Message}.ForSystem</c>, <c>{Message}.Create</c>, <c>{Message}Dispatch</c> call, or a same-class/same-folder helper method returning a message or tuple.</summary>
    /// <param name="invocation">The factory invocation expression.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file path.</param>
    /// <returns>The message type name, or null when the call is no recognized message factory.</returns>
    private static string? FactoryMessageTypeOf(InvocationExpressionSyntax invocation, SyntaxTree tree, string file)
    {
        if (invocation.Expression is MemberAccessExpressionSyntax member
            && member.Name.Identifier.ValueText is ("ForSystem" or "Create"))
        {
            var typeName = Unwrap(member.Expression) switch
            {
                IdentifierNameSyntax plain => plain.Identifier.ValueText,
                MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
                GenericNameSyntax generic => generic.Identifier.ValueText,
                QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
                _ => null,
            };

            if (typeName is { Length: > 0 } && !typeName.EndsWith("Mappings", StringComparison.Ordinal))
            {
                return StripDispatchSuffix(typeName);
            }
        }

        var enclosingType = invocation.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText ?? "";
        (string? ReceiverType, string MethodName) target = invocation.Expression switch
        {
            IdentifierNameSyntax bare => (enclosingType, bare.Identifier.ValueText),
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } self => (enclosingType, self.Name.Identifier.ValueText),
            MemberAccessExpressionSyntax access => (Unwrap(access.Expression) switch
            {
                IdentifierNameSyntax plain => plain.Identifier.ValueText,
                MemberAccessExpressionSyntax inner => inner.Name.Identifier.ValueText,
                QualifiedNameSyntax qual => qual.Right.Identifier.ValueText,
                _ => null,
            }, access.Name.Identifier.ValueText),
            _ => (null, ""),
        };

        if (target.ReceiverType is not { Length: > 0 } receiver || target.MethodName.Length == 0)
        {
            return null;
        }

        var (pool, _, _) = HelperPool(tree, file);
        if (!pool.TryGetValue($"{receiver}.{target.MethodName}", out var candidates) || candidates.Count == 0)
        {
            return null;
        }

        foreach (var helper in candidates)
        {
            if (UnwrapMessageReturnType(helper.Declaration.ReturnType) is { Length: > 0 } returned)
            {
                return StripDispatchSuffix(returned);
            }
        }

        return null;
    }

    /// <summary>Strips a trailing <c>Dispatch</c> suffix from a message factory type name.</summary>
    /// <param name="typeName">The simple type name.</param>
    /// <returns>The normalized message type name.</returns>
    private static string StripDispatchSuffix(string typeName)
    {
        const string dispatchSuffix = "Dispatch";
        return typeName.EndsWith(dispatchSuffix, StringComparison.Ordinal) && typeName.Length > dispatchSuffix.Length
            ? typeName[..^dispatchSuffix.Length]
            : typeName;
    }

    /// <summary>Unwraps task, nullable, and tuple wrappers around a helper return type to recover a message type name.</summary>
    /// <param name="returnType">The declared return type syntax.</param>
    /// <returns>The simple message type name, or null when the return type is no message.</returns>
    private static string? UnwrapMessageReturnType(TypeSyntax? returnType)
    {
        var current = returnType;
        while (current is not null)
        {
            if (current is NullableTypeSyntax nullable)
            {
                current = nullable.ElementType;
                continue;
            }

            var generic = current switch
            {
                GenericNameSyntax g => g,
                QualifiedNameSyntax { Right: GenericNameSyntax g } => g,
                _ => null,
            };

            if (generic is { TypeArgumentList.Arguments.Count: 1 }
                && generic.Identifier.ValueText is "Task" or "ValueTask")
            {
                current = generic.TypeArgumentList.Arguments[0];
                continue;
            }

            if (current is TupleTypeSyntax { Elements.Count: >= 1 } tuple)
            {
                current = tuple.Elements[0].Type;
                continue;
            }

            break;
        }

        if (current is null)
        {
            return null;
        }

        var simple = DotnetNames.SimpleName(DotnetNames.SimpleTypeName(current));
        return simple.EndsWith("Command", StringComparison.Ordinal)
            || simple.EndsWith("CommandDispatch", StringComparison.Ordinal)
            || simple.EndsWith("Query", StringComparison.Ordinal)
            || simple.EndsWith("QueryDispatch", StringComparison.Ordinal)
            || simple.EndsWith("Event", StringComparison.Ordinal)
            || simple.EndsWith("Notification", StringComparison.Ordinal)
                ? simple
                : null;
    }

    /// <summary>
    ///     The dispatches a held receiver carries through two or more helper hops: the handler
    ///     passes a dispatch-capable receiver to a helper in its own class or in the same folder,
    ///     that helper passes the receiver on to a further helper, and the furthest helper
    ///     dispatches through it. The walk is cycle-safe: a helper already visited with the same
    ///     bound receiver types is never entered again.
    /// </summary>
    /// <param name="declared">The class declaration.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <param name="receivers">The injected names the class may call, each with its type.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <param name="existing">The dispatches the direct and one-hop scans already found.</param>
    /// <returns>The dispatches reached through two or more hops, in first-reached order.</returns>
    private static List<CodeDispatch> TransitiveDispatches(
        BaseTypeDeclarationSyntax declared,
        SyntaxTree tree,
        string file,
        Dictionary<string, string> receivers,
        QualifiedKinds qualified,
        List<CodeDispatch> existing)
    {
        var (pool, constructors, fieldTypes) = HelperPool(tree, file);
        if (pool.Count == 0)
        {
            return [];
        }

        var held = receivers
            .Where(entry => DispatchCapable(entry.Value, declared, qualified))
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        if (held.Count == 0)
        {
            return [];
        }

        var seen = existing
            .Select(dispatch => (dispatch.Via ?? string.Empty, dispatch.Verb, dispatch.Target, dispatch.Detail))
            .ToHashSet();
        var seenEffects = existing
            .Select(dispatch => (dispatch.Verb, dispatch.Target, dispatch.Detail))
            .ToHashSet();
        var found = new List<CodeDispatch>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<(HelperMethod Helper, Dictionary<string, string> Bound, int OriginLine)>();

        void Enqueue(HelperMethod helper, Dictionary<string, string> bound, int originLine)
        {
            var key = string.Join(",", bound.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => $"{pair.Key}:{pair.Value}"));
            if (visited.Add($"{helper.TypeName}.{helper.MethodName}|{key}"))
            {
                queue.Enqueue((helper, bound, originLine));
            }
        }

        foreach (var invocation in declared.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (!PassesHeldReceiver(invocation, held))
            {
                continue;
            }

            var line = tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1;
            foreach (var helper in ResolveCallees(invocation, declared.Identifier.ValueText, receivers, pool, fieldTypes))
            {
                Enqueue(helper, BindArguments(helper, invocation, held, constructors), line);
            }
        }

        while (queue.Count > 0)
        {
            var (helper, bound, originLine) = queue.Dequeue();
            var scope = (SyntaxNode?)helper.Declaration.Body ?? helper.Declaration.ExpressionBody;
            if (scope is null)
            {
                continue;
            }

            var via = $"{helper.TypeName}.{helper.MethodName}";
            foreach (var (_, dispatch) in ScanDispatches(scope, bound, helper.Tree, file, qualified))
            {
                var key = (via, dispatch.Verb, dispatch.Target, dispatch.Detail);
                var effect = (dispatch.Verb, dispatch.Target, dispatch.Detail);
                if (!seen.Add(key) || !seenEffects.Add(effect))
                {
                    continue;
                }

                if (existing.Any(foundDispatch => foundDispatch.Verb == dispatch.Verb
                    && foundDispatch.Target == dispatch.Target
                    && foundDispatch.Detail == dispatch.Detail
                    && string.IsNullOrEmpty(foundDispatch.Via)))
                {
                    continue;
                }

                found.Add(dispatch with { File = file, Line = originLine, Via = via });
            }

            foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (!PassesHeldReceiver(invocation, bound))
                {
                    continue;
                }

                foreach (var next in ResolveCallees(invocation, helper.TypeName, bound, pool, fieldTypes))
                {
                    Enqueue(next, BindArguments(next, invocation, bound, constructors), originLine);
                }
            }
        }

        return found;
    }

    /// <summary>Whether a call passes a named receiver the map holds: directly, through this, through a local alias, inside a constructed argument, or into the constructor of the instance it calls.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="receiversByName">The receiver names the caller may pass, each with its type.</param>
    /// <returns>True when an argument or the called instance carries a held receiver.</returns>
    private static bool PassesHeldReceiver(InvocationExpressionSyntax invocation, Dictionary<string, string> receiversByName)
    {
        bool Carries(ExpressionSyntax expression)
        {
            var current = Unwrap(expression);

            return HeldTypeOf(current, receiversByName, invocation, []) is not null
                || current is ObjectCreationExpressionSyntax creation
                    && creation.ArgumentList is not null
                    && creation.ArgumentList.Arguments.Any(argument => Carries(argument.Expression));
        }

        if (invocation.ArgumentList.Arguments.Any(argument => Carries(argument.Expression)))
        {
            return true;
        }

        return ConstructionOfCallee(invocation) is { } constructed
            && constructed.ArgumentList is not null
            && constructed.ArgumentList.Arguments.Any(argument => Carries(argument.Expression));
    }

    /// <summary>The receiver type an expression carries when it names, aliases or holds through this a receiver the map holds.</summary>
    /// <param name="expression">The argument expression to read.</param>
    /// <param name="receiversByName">The receiver names the caller may pass, each with its type.</param>
    /// <param name="context">The invocation whose enclosing method holds any alias local.</param>
    /// <param name="seen">The alias names already followed, guarding a cyclic alias.</param>
    /// <returns>The carried receiver type, or null when the expression carries none.</returns>
    private static string? HeldTypeOf(
        ExpressionSyntax expression,
        Dictionary<string, string> receiversByName,
        InvocationExpressionSyntax context,
        HashSet<string> seen)
    {
        var current = Unwrap(expression);

        switch (current)
        {
            case IdentifierNameSyntax plain:
                var name = plain.Identifier.ValueText;

                if (receiversByName.TryGetValue(name, out var held))
                {
                    return held;
                }

                return seen.Add(name) && InitializerOf(context, name) is { } initializer
                    ? HeldTypeOf(initializer, receiversByName, context, seen)
                    : null;
            case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access:
                return receiversByName.TryGetValue(access.Name.Identifier.ValueText, out var field)
                    ? field
                    : null;
            default:
                return null;
        }
    }

    /// <summary>The expression with its parentheses removed.</summary>
    /// <param name="expression">The expression to unwrap.</param>
    /// <returns>The inner expression.</returns>
    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        var current = expression;

        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return current;
    }

    /// <summary>The object creation the called instance is built by: directly on the receiver, or held in the local the call names.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The construction, or null when the called instance is no local construction.</returns>
    private static ObjectCreationExpressionSyntax? ConstructionOfCallee(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax member)
        {
            return null;
        }

        return Unwrap(member.Expression) switch
        {
            ObjectCreationExpressionSyntax creation => creation,
            IdentifierNameSyntax plain when InitializerOf(invocation, plain.Identifier.ValueText) is { } initializer
                && Unwrap(initializer) is ObjectCreationExpressionSyntax built => built,
            _ => null,
        };
    }

    /// <summary>The initializer a local of the enclosing method holds: its declaration initializer, else its last assignment before the context call.</summary>
    /// <param name="context">The invocation to read.</param>
    /// <param name="name">The local name to resolve.</param>
    /// <returns>The initializer expression, or null when the method holds no such local.</returns>
    private static ExpressionSyntax? InitializerOf(InvocationExpressionSyntax context, string name)
    {
        var scope = context.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();

        if (scope is null)
        {
            return null;
        }

        foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (declarator.Identifier.ValueText == name && declarator.Initializer is not null)
            {
                return declarator.Initializer.Value;
            }
        }

        ExpressionSyntax? assigned = null;

        foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                && assignment.Left is IdentifierNameSyntax plain
                && plain.Identifier.ValueText == name
                && assignment.SpanStart < context.SpanStart)
            {
                assigned = assignment.Right;
            }
        }

        return assigned;
    }

    /// <summary>The simple type a local declares, when it declares one without var.</summary>
    /// <param name="context">The invocation to read.</param>
    /// <param name="name">The local name to resolve.</param>
    /// <returns>The declared simple type name, or null.</returns>
    private static string? DeclaredTypeOf(InvocationExpressionSyntax context, string name)
    {
        var scope = context.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();

        if (scope is null)
        {
            return null;
        }

        foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (declarator.Identifier.ValueText == name
                && declarator.Parent is VariableDeclarationSyntax { Type: { IsVar: false } declaredType })
            {
                return DotnetNames.SimpleTypeName(declaredType);
            }
        }

        return null;
    }

    /// <summary>
    ///     Every helper method of the class itself and of the same-folder files, by
    ///     <c>Type.Method</c> and by each interface the declaring type implements, so an
    ///     interface-typed call resolves to the method behind it.
    /// </summary>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <returns>The helper methods by simple type and method name, the constructors by declaring type, and the field types by declaring type.</returns>
    private static (Dictionary<string, List<HelperMethod>> Pool, Dictionary<string, List<CtorInfo>> Constructors, Dictionary<string, Dictionary<string, string>> FieldTypes) HelperPool(SyntaxTree tree, string file)
    {
        var roots = new List<(SyntaxNode Root, SyntaxTree Tree)> { (tree.GetRoot(), tree) };

        try
        {
            var fullFile = Path.GetFullPath(file);
            var folder = Path.GetDirectoryName(fullFile);
            if (folder is not null && Directory.Exists(folder))
            {
                foreach (var sibling in Directory.GetFiles(folder, "*.cs"))
                {
                    if (string.Equals(Path.GetFullPath(sibling), fullFile, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var parsed = CSharpSyntaxTree.ParseText(File.ReadAllText(sibling), path: sibling);
                    roots.Add((parsed.GetRoot(), parsed));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The same-file roots still trace intra-class hops; the index still carries one hop.
        }

        var pool = new Dictionary<string, List<HelperMethod>>(StringComparer.Ordinal);
        var constructors = new Dictionary<string, List<CtorInfo>>(StringComparer.Ordinal);
        var fieldTypes = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var (root, rootTree) in roots)
        {
            foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                var typeName = type.Identifier.ValueText;
                CollectTypeFacts(type, typeName, constructors, fieldTypes);
                var aliases = new List<string> { typeName };
                if (type.BaseList is not null)
                {
                    foreach (var baseType in type.BaseList.Types)
                    {
                        var face = DotnetNames.KindOf(DotnetNames.BaseName(baseType.Type));
                        var dot = face.LastIndexOf('.');
                        aliases.Add(dot >= 0 ? face[(dot + 1)..] : face);
                    }
                }

                foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
                {
                    var helper = new HelperMethod(typeName, method.Identifier.ValueText, method, rootTree);
                    foreach (var alias in aliases.Distinct(StringComparer.Ordinal))
                    {
                        var key = $"{alias}.{method.Identifier.ValueText}";
                        if (!pool.TryGetValue(key, out var helpers))
                        {
                            helpers = [];
                            pool[key] = helpers;
                        }

                        helpers.Add(helper);
                    }
                }
            }
        }

        return (pool, constructors, fieldTypes);
    }

    /// <summary>Collects the constructors and field types one declared type carries, so a locally constructed helper instance and a this-held helper resolve to their types.</summary>
    /// <param name="type">The declared type to read.</param>
    /// <param name="typeName">The declaring type simple name.</param>
    /// <param name="constructors">The constructors collected so far, by declaring type.</param>
    /// <param name="fieldTypes">The field types collected so far, by declaring type.</param>
    private static void CollectTypeFacts(
        TypeDeclarationSyntax type,
        string typeName,
        Dictionary<string, List<CtorInfo>> constructors,
        Dictionary<string, Dictionary<string, string>> fieldTypes)
    {
        if (!fieldTypes.TryGetValue(typeName, out var fields))
        {
            fields = new Dictionary<string, string>(StringComparer.Ordinal);
            fieldTypes.Add(typeName, fields);
        }

        if (type.ParameterList is not null)
        {
            foreach (var parameter in type.ParameterList.Parameters)
            {
                if (parameter.Type is not null)
                {
                    fields.TryAdd(parameter.Identifier.ValueText, DotnetNames.SimpleTypeName(parameter.Type));
                }
            }
        }

        foreach (var member in type.Members)
        {
            switch (member)
            {
                case FieldDeclarationSyntax field:
                    foreach (var variable in field.Declaration.Variables)
                    {
                        fields.TryAdd(variable.Identifier.ValueText, DotnetNames.SimpleTypeName(field.Declaration.Type));
                    }

                    break;
                case ConstructorDeclarationSyntax constructor:
                    var paramNames = constructor.ParameterList.Parameters
                        .Select(parameter => parameter.Identifier.ValueText)
                        .ToList();
                    var paramFields = new Dictionary<string, string>(StringComparer.Ordinal);
                    var scope = (SyntaxNode?)constructor.Body ?? constructor.ExpressionBody;

                    if (scope is not null)
                    {
                        foreach (var assignment in scope.DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>())
                        {
                            if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                                && assignment.Right is IdentifierNameSyntax source
                                && paramNames.Contains(source.Identifier.ValueText, StringComparer.Ordinal))
                            {
                                paramFields.TryAdd(
                                    source.Identifier.ValueText,
                                    FieldNameOf(assignment.Left));
                            }
                        }
                    }

                    if (!constructors.TryGetValue(typeName, out var ctors))
                    {
                        ctors = [];
                        constructors.Add(typeName, ctors);
                    }

                    ctors.Add(new CtorInfo(paramNames, paramFields));
                    break;
            }
        }
    }

    /// <summary>The field name an assignment target writes: its identifier, or the last member of a this-qualified target.</summary>
    /// <param name="target">The assignment target to read.</param>
    /// <returns>The field name as written.</returns>
    private static string FieldNameOf(ExpressionSyntax target) => target switch
    {
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        _ => target.ToString(),
    };

    /// <summary>The helper methods an invocation names in the pool.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <param name="currentType">The type declaring the calling method.</param>
    /// <param name="receiversByName">The receiver names the caller may pass, each with its type.</param>
    /// <param name="pool">The helper pool by simple type and method name.</param>
    /// <param name="fieldTypes">The field types by declaring type, for a this-held helper instance.</param>
    /// <returns>The helper methods the invocation names.</returns>
    private static List<HelperMethod> ResolveCallees(
        InvocationExpressionSyntax invocation,
        string currentType,
        Dictionary<string, string> receiversByName,
        Dictionary<string, List<HelperMethod>> pool,
        Dictionary<string, Dictionary<string, string>> fieldTypes)
    {
        (string Type, string Method)? callee = invocation.Expression switch
        {
            IdentifierNameSyntax bare => (currentType, bare.Identifier.ValueText),
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access =>
                (currentType, access.Name.Identifier.ValueText),
            MemberAccessExpressionSyntax member => MemberCallee(member, currentType, receiversByName, invocation, fieldTypes),
            _ => null,
        };

        return callee is { } named && pool.TryGetValue($"{named.Type}.{named.Method}", out var helpers)
            ? helpers
            : [];
    }

    /// <summary>The helper a member-access call names: a static type, a held instance, a this-held field, or a locally constructed instance.</summary>
    /// <param name="member">The member access carrying the call.</param>
    /// <param name="currentType">The type declaring the calling method.</param>
    /// <param name="receiversByName">The receiver names the caller may pass, each with its type.</param>
    /// <param name="invocation">The invocation carrying the call, whose enclosing method holds any local instance.</param>
    /// <param name="fieldTypes">The field types by declaring type, for a this-held helper instance.</param>
    /// <returns>The helper the call names, or null when it names none.</returns>
    private static (string Type, string Method)? MemberCallee(
        MemberAccessExpressionSyntax member,
        string currentType,
        Dictionary<string, string> receiversByName,
        InvocationExpressionSyntax invocation,
        Dictionary<string, Dictionary<string, string>> fieldTypes)
    {
        var method = member.Name.Identifier.ValueText;
        switch (Unwrap(member.Expression))
        {
            case IdentifierNameSyntax plain:
                var name = plain.Identifier.ValueText;
                if (name.Equals(currentType, StringComparison.Ordinal))
                {
                    return (currentType, method);
                }

                if (receiversByName.TryGetValue(name, out var instance))
                {
                    var type = DotnetNames.KindOf(instance);
                    var dot = type.LastIndexOf('.');
                    return (dot >= 0 ? type[(dot + 1)..] : type, method);
                }

                if (InitializerOf(invocation, name) is { } initializer
                    && Unwrap(initializer) is ObjectCreationExpressionSyntax created)
                {
                    return (DotnetNames.SimpleTypeName(created.Type), method);
                }

                if (DeclaredTypeOf(invocation, name) is { } declared)
                {
                    return (declared, method);
                }

                return name.Length > 0 && char.IsUpper(name[0]) ? (name, method) : null;
            case ObjectCreationExpressionSyntax creation:
                return (DotnetNames.SimpleTypeName(creation.Type), method);
            case MemberAccessExpressionSyntax chain:
                if (chain.Expression is ThisExpressionSyntax
                    && fieldTypes.TryGetValue(currentType, out var fields)
                    && fields.TryGetValue(chain.Name.Identifier.ValueText, out var fieldType))
                {
                    var kind = DotnetNames.KindOf(fieldType);
                    var dot = kind.LastIndexOf('.');
                    return (dot >= 0 ? kind[(dot + 1)..] : kind, method);
                }

                return (chain.Name.Identifier.ValueText, method);
            default:
                return null;
        }
    }

    /// <summary>The receiver types a call binds to a helper parameter, by position or by name, each with its receiver type.</summary>
    /// <param name="helper">The helper the call names.</param>
    /// <param name="invocation">The call passing the receivers.</param>
    /// <param name="receiversByName">The receiver names the caller may pass, each with its type.</param>
    /// <param name="constructors">The constructors by declaring type, for a locally constructed helper instance.</param>
    /// <returns>The helper parameter names bound by this call, each with its receiver type.</returns>
    private static Dictionary<string, string> BindArguments(
        HelperMethod helper,
        InvocationExpressionSyntax invocation,
        Dictionary<string, string> receiversByName,
        Dictionary<string, List<CtorInfo>> constructors)
    {
        var bound = new Dictionary<string, string>(StringComparer.Ordinal);
        var parameters = helper.Declaration.ParameterList.Parameters;
        var arguments = invocation.ArgumentList.Arguments;

        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            var parameterName = argument.NameColon?.Name.Identifier.ValueText
                ?? (index < parameters.Count ? parameters[index].Identifier.ValueText : null);

            if (parameterName is null)
            {
                continue;
            }

            var expression = Unwrap(argument.Expression);

            if (expression is ObjectCreationExpressionSyntax creation)
            {
                var createdType = DotnetNames.SimpleTypeName(creation.Type);

                if (createdType.Length > 0)
                {
                    bound.TryAdd(parameterName, createdType);
                }

                MergeCtorBindings(bound, creation, receiversByName, invocation, constructors);
            }
            else if (HeldTypeOf(expression, receiversByName, invocation, []) is { } type)
            {
                bound.TryAdd(parameterName, type);
            }
        }

        if (ConstructionOfCallee(invocation) is { } constructed)
        {
            MergeCtorBindings(bound, constructed, receiversByName, invocation, constructors);
        }

        return bound;
    }

    /// <summary>Binds the receivers a construction passes to the fields its constructor assigns, under both the parameter and the field name.</summary>
    /// <param name="bound">The bound receiver types collected so far.</param>
    /// <param name="creation">The object creation carrying the constructor arguments.</param>
    /// <param name="receiversByName">The receiver names the caller may pass, each with its type.</param>
    /// <param name="context">The invocation whose enclosing method holds any alias local.</param>
    /// <param name="constructors">The constructors by declaring type.</param>
    private static void MergeCtorBindings(
        Dictionary<string, string> bound,
        ObjectCreationExpressionSyntax creation,
        Dictionary<string, string> receiversByName,
        InvocationExpressionSyntax context,
        Dictionary<string, List<CtorInfo>> constructors)
    {
        if (creation.ArgumentList is null
            || !constructors.TryGetValue(DotnetNames.SimpleTypeName(creation.Type), out var candidates)
            || candidates.Count == 0)
        {
            return;
        }

        var ctor = candidates.FirstOrDefault(candidate => candidate.ParamNames.Count == creation.ArgumentList.Arguments.Count)
            ?? candidates[0];

        for (var index = 0; index < creation.ArgumentList.Arguments.Count; index++)
        {
            var argument = creation.ArgumentList.Arguments[index];
            var parameterName = argument.NameColon?.Name.Identifier.ValueText
                ?? (index < ctor.ParamNames.Count ? ctor.ParamNames[index] : null);

            if (parameterName is null
                || HeldTypeOf(argument.Expression, receiversByName, context, []) is not { } type)
            {
                continue;
            }

            bound.TryAdd(parameterName, type);

            if (ctor.ParamFields.TryGetValue(parameterName, out var field))
            {
                bound.TryAdd(field, type);
            }
        }
    }

    /// <summary>One declared constructor: its parameter names in order, and the field each parameter is assigned to.</summary>
    /// <param name="ParamNames">The constructor parameter names in declaration order.</param>
    /// <param name="ParamFields">The field name each parameter is assigned to, by parameter name.</param>
    private sealed record CtorInfo(List<string> ParamNames, Dictionary<string, string> ParamFields);

    /// <summary>One helper method the same class or folder declares, with its declaring tree.</summary>
    /// <param name="TypeName">The declaring type simple name.</param>
    /// <param name="MethodName">The method name.</param>
    /// <param name="Declaration">The method declaration.</param>
    /// <param name="Tree">The tree declaring the method.</param>
    private sealed record HelperMethod(
        string TypeName, string MethodName, MethodDeclarationSyntax Declaration, SyntaxTree Tree);

    /// <summary>
    ///     Whether an injected type is infrastructure rather than an external port: repositories,
    ///     mediators, publishers, messengers, sessions, clocks, loggers, validators and the rest
    ///     a handler takes without taking an edge to an external system.
    /// </summary>
    /// <param name="type">The injected type name.</param>
    /// <returns>True when an injected type is infrastructure rather than an external port.</returns>
    public static bool ExcludedReceiver(string type)
    {
        if (type.EndsWith("Repository", StringComparison.Ordinal)
            || type.EndsWith("Mediator", StringComparison.Ordinal)
            || type.EndsWith("Publisher", StringComparison.Ordinal)
            || type.Contains("Messenger", StringComparison.Ordinal)
            || type.EndsWith("Notifier", StringComparison.Ordinal)
            || type.EndsWith("Sender", StringComparison.Ordinal)
            || type.Contains("Outbox", StringComparison.Ordinal))
        {
            return true;
        }

        if (type is "IClock" or "Clock" or "TimeProvider"
            or "IQuerySession" or "IDocumentSession" or "IApplicationDbContext"
            or "IMapper" or "IConfiguration"
            or "ICurrentUser" or "IUserContext" or "ICurrentActor" or "IActorAccessor" or "IActorContext"
            or "IMemoryCache" or "IDistributedCache"
            or "IGuidGenerator" or "IGuidFactory" or "IIdGenerator"
            or "ISerializer" or "IJsonSerializer"
            or "IMetrics" or "IMeterFactory" or "ActivitySource")
        {
            return true;
        }

        return type.StartsWith("ILogger", StringComparison.Ordinal)
            || type.StartsWith("IMessageContext", StringComparison.Ordinal)
            || type.StartsWith("IParsedMessage", StringComparison.Ordinal)
            || type.EndsWith("DbContext", StringComparison.Ordinal)
            || type.EndsWith("Validator", StringComparison.Ordinal)
            || type.StartsWith("IOptions", StringComparison.Ordinal)
            || type.EndsWith("Environment", StringComparison.Ordinal)
            || type.EndsWith("Accessor", StringComparison.Ordinal)
            || type.Contains("Localiz", StringComparison.Ordinal);
    }
}
