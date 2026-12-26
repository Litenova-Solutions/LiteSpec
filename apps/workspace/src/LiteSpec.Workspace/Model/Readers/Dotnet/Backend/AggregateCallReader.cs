using LiteSpec.Cli.Model.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>The calls a class makes on an aggregate root it holds, or on a root type.</summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
static class AggregateCallReader
{
    /// <summary>
    ///     The calls a handler makes on an aggregate root it holds: an invocation on a
    ///     local, parameter or field whose type is a domain aggregate root, in line order.
    /// </summary>
    /// <param name="declared">The class declaration.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <param name="aggregateRoots">The simple names of known aggregate roots.</param>
    /// <param name="contexts">The message-context index of this read, or null.</param>
    /// <returns>The calls the class makes on a held aggregate root, in line order.</returns>
    public static List<CodeCall> AggregateCallsOf(
        BaseTypeDeclarationSyntax declared,
        SyntaxTree tree,
        string file,
        HashSet<string> aggregateRoots,
        MessageContextIndex? contexts = null)
    {
        var found = new List<CodeCall>();

        if (aggregateRoots.Count == 0)
        {
            return found;
        }

        var receivers = ClassDetailsReader.ReceiverTypes(declared);
        var fields = FieldTypes(declared);
        var aliases = UsingAliases(tree);
        var localContexts = contexts ?? BuildLocalContextFallback(file, tree, receivers);

        foreach (var invocation in declared.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax member)
            {
                continue;
            }

            var receiverLabel = member.Expression switch
            {
                IdentifierNameSyntax plain => plain.Identifier.ValueText,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access => access.Name.Identifier.ValueText,
                MemberAccessExpressionSyntax chain => chain.Name.Identifier.ValueText,
                _ => null,
            };

            if (receiverLabel is null)
            {
                continue;
            }

            var type = ResolveReceiverType(
                member.Expression,
                invocation,
                receivers,
                fields,
                aliases,
                aggregateRoots,
                localContexts,
                []);

            if (type is null)
            {
                continue;
            }

            if (aggregateRoots.Contains(ResolveAlias(aliases, DotnetNames.SimpleName(type))))
            {
                found.Add(new CodeCall(
                    receiverLabel,
                    member.Name.Identifier.ValueText,
                    file,
                    tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1));
            }
        }

        found.Sort((left, right) => left.Line.CompareTo(right.Line));

        return found;
    }

    /// <summary>
    ///     The static calls a handler makes on aggregate root types: an invocation
    ///     whose bare receiver names a root type rather than a held value, with the
    ///     root type name as receiver, in line order.
    /// </summary>
    /// <param name="declared">The class declaration.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <param name="aggregateRoots">The simple names of known aggregate roots.</param>
    /// <returns>The static calls the class makes on aggregate root types, in line order.</returns>
    public static List<CodeCall> FactoryCallsOf(
        BaseTypeDeclarationSyntax declared,
        SyntaxTree tree,
        string file,
        HashSet<string> aggregateRoots)
    {
        var found = new List<CodeCall>();

        if (aggregateRoots.Count == 0)
        {
            return found;
        }

        var receivers = ClassDetailsReader.ReceiverTypes(declared);
        var fields = FieldTypes(declared);
        var aliases = UsingAliases(tree);

        foreach (var invocation in declared.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax member
                || member.Expression is not IdentifierNameSyntax plain)
            {
                continue;
            }

            var name = plain.Identifier.ValueText;

            // A name the class injects, holds or declares is a call on a held
            // aggregate; only a bare root type name is a static factory call.
            if (receivers.ContainsKey(name)
                || fields.ContainsKey(name)
                || AggregateLocalType(invocation, name, receivers, aliases, aggregateRoots) is not null)
            {
                continue;
            }

            if (aggregateRoots.Contains(ResolveAlias(aliases, name)))
            {
                found.Add(new CodeCall(
                    ResolveAlias(aliases, name),
                    member.Name.Identifier.ValueText,
                    file,
                    tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1));
                continue;
            }

            if (name.EndsWith("Mappings", StringComparison.Ordinal))
            {
                var line = tree.GetLineSpan(invocation.Span).StartLinePosition.Line + 1;
                foreach (var delegated in SiblingMappingsFactoryCalls(file, name, member.Name.Identifier.ValueText, aggregateRoots))
                {
                    found.Add(new CodeCall(delegated.Receiver, delegated.Method, file, line));
                }
            }
        }

        found.Sort((left, right) => left.Line.CompareTo(right.Line));

        return found;
    }

    /// <summary>The declared field and property types a class holds, by member name.</summary>
    /// <param name="declared">The class declaration.</param>
    /// <returns>The declared field and property types the class holds, by member name.</returns>
    public static Dictionary<string, string> FieldTypes(BaseTypeDeclarationSyntax declared)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);

        if (declared is not TypeDeclarationSyntax typed)
        {
            return types;
        }

        foreach (var field in typed.Members.OfType<FieldDeclarationSyntax>())
        {
            foreach (var variable in field.Declaration.Variables)
            {
                types.TryAdd(variable.Identifier.ValueText, DotnetNames.SimpleTypeName(field.Declaration.Type));
            }
        }

        foreach (var property in typed.Members.OfType<PropertyDeclarationSyntax>())
        {
            types.TryAdd(property.Identifier.ValueText, DotnetNames.SimpleTypeName(property.Type));
        }

        return types;
    }

    /// <summary>
    ///     The type a local holds: what it builds with <c>new</c>, its declared type, the
    ///     aggregate a repository load returns, inferred from the repository interface, the
    ///     element a loop variable takes from what it enumerates, or a method parameter's type.
    /// </summary>
    /// <param name="invocation">The invocation on the local.</param>
    /// <param name="name">The local's name.</param>
    /// <param name="receivers">The injected names the class may call, each with its type.</param>
    /// <returns>The type the local holds, or null when it holds none the reader names.</returns>
    public static string? AggregateLocalType(
        InvocationExpressionSyntax invocation,
        string name,
        Dictionary<string, string> receivers) =>
        AggregateLocalType(invocation, name, receivers, new Dictionary<string, string>(), new HashSet<string>(), null, []);

    /// <summary>
    ///     The type a local holds: what it builds with <c>new</c>, its declared type, the
    ///     aggregate a repository load returns, inferred from the repository interface, the
    ///     root a static call on a root type returns, the element a loop variable takes from
    ///     what it enumerates, or a method parameter's type.
    /// </summary>
    /// <param name="invocation">The invocation on the local.</param>
    /// <param name="name">The local's name.</param>
    /// <param name="receivers">The injected names the class may call, each with its type.</param>
    /// <param name="aliases">The file's using aliases, each with the simple name it names.</param>
    /// <param name="aggregateRoots">The simple names of known aggregate roots.</param>
    /// <returns>The type the local holds, or null when it holds none the reader names.</returns>
    public static string? AggregateLocalType(
        InvocationExpressionSyntax invocation,
        string name,
        Dictionary<string, string> receivers,
        Dictionary<string, string> aliases,
        HashSet<string> aggregateRoots) =>
        AggregateLocalType(invocation, name, receivers, aliases, aggregateRoots, null, []);

    /// <summary>Resolves the receiver type of an invocation target through fields, locals, and context property chains.</summary>
    /// <param name="expression">The receiver expression.</param>
    /// <param name="invocation">The invocation being analyzed.</param>
    /// <param name="receivers">The injected constructor receivers.</param>
    /// <param name="fields">The declared fields and properties of the class.</param>
    /// <param name="aliases">The file's using aliases.</param>
    /// <param name="aggregateRoots">The simple names of known aggregate roots.</param>
    /// <param name="contexts">The message-context index, or null.</param>
    /// <param name="seen">The visited local names guarding against cycles.</param>
    /// <returns>The resolved type name, or null.</returns>
    static string? ResolveReceiverType(
        ExpressionSyntax expression,
        InvocationExpressionSyntax invocation,
        Dictionary<string, string> receivers,
        Dictionary<string, string> fields,
        Dictionary<string, string> aliases,
        HashSet<string> aggregateRoots,
        MessageContextIndex? contexts,
        HashSet<string> seen)
    {
        var current = UnwrapReceiverExpression(expression);

        switch (current)
        {
            case IdentifierNameSyntax plain:
                var name = plain.Identifier.ValueText;
                if (receivers.TryGetValue(name, out var injected))
                {
                    return injected;
                }

                if (fields.TryGetValue(name, out var field))
                {
                    return field;
                }

                return AggregateLocalType(invocation, name, receivers, aliases, aggregateRoots, contexts, seen);

            case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } thisAccess:
                var memberName = thisAccess.Name.Identifier.ValueText;
                return receivers.TryGetValue(memberName, out var thisInjected)
                    ? thisInjected
                    : fields.TryGetValue(memberName, out var thisField)
                        ? thisField
                        : null;

            case MemberAccessExpressionSyntax access:
                var parentType = ResolveReceiverType(
                    access.Expression,
                    invocation,
                    receivers,
                    fields,
                    aliases,
                    aggregateRoots,
                    contexts,
                    seen);
                if (parentType is null)
                {
                    return null;
                }

                var propertyName = access.Name.Identifier.ValueText;
                if (propertyName == "Value"
                    && DotnetNames.KindOf(parentType) is "IMessageContext" or "IParsedMessage"
                    && MessageContextIndex.ExtractFirstGenericArgument(parentType) is { Length: > 0 } unwrapped)
                {
                    return unwrapped;
                }

                return contexts?.PropertyTypeOf(parentType, propertyName);

            default:
                return null;
        }
    }

    /// <summary>Unwraps parentheses, null-forgiving operators, and null-coalescing guards around a receiver expression.</summary>
    /// <param name="expression">The expression to unwrap.</param>
    /// <returns>The inner receiver expression.</returns>
    static ExpressionSyntax UnwrapReceiverExpression(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            if (current is ParenthesizedExpressionSyntax paren)
            {
                current = paren.Expression;
                continue;
            }

            if (current is PostfixUnaryExpressionSyntax postfix && postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression))
            {
                current = postfix.Operand;
                continue;
            }

            if (current is BinaryExpressionSyntax coalesce && coalesce.IsKind(SyntaxKind.CoalesceExpression))
            {
                current = coalesce.Left;
                continue;
            }

            break;
        }

        return current;
    }

    /// <summary>The type a local holds, following loop variables, context properties, and LINQ lambdas.</summary>
    /// <param name="invocation">The invocation on the local.</param>
    /// <param name="name">The local's name.</param>
    /// <param name="receivers">The injected names the class may call, each with its type.</param>
    /// <param name="aliases">The file's using aliases, each with the simple name it names.</param>
    /// <param name="aggregateRoots">The simple names of known aggregate roots.</param>
    /// <param name="contexts">The message-context index, or null.</param>
    /// <param name="seen">The names already followed, so a loop enumerating itself ends.</param>
    /// <returns>The type the local holds, or null when it holds none the reader names.</returns>
    static string? AggregateLocalType(
        InvocationExpressionSyntax invocation,
        string name,
        Dictionary<string, string> receivers,
        Dictionary<string, string> aliases,
        HashSet<string> aggregateRoots,
        MessageContextIndex? contexts,
        HashSet<string> seen)
    {
        if (!seen.Add(name))
        {
            return null;
        }

        foreach (var lambda in invocation.Ancestors().OfType<LambdaExpressionSyntax>())
        {
            var matchesParam = lambda switch
            {
                SimpleLambdaExpressionSyntax simple => simple.Parameter.Identifier.ValueText == name,
                ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 1 } paren =>
                    paren.ParameterList.Parameters[0].Identifier.ValueText == name,
                _ => false,
            };

            if (matchesParam
                && lambda.Parent is ArgumentSyntax
                && lambda.Parent.Parent is ArgumentListSyntax
                && lambda.Parent.Parent.Parent is InvocationExpressionSyntax linqCall
                && linqCall.Expression is MemberAccessExpressionSyntax linqMember
                && ResolveReceiverType(linqMember.Expression, invocation, receivers, new Dictionary<string, string>(), aliases, aggregateRoots, contexts, seen) is { } collectionType)
            {
                return ElementType(collectionType);
            }
        }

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

            if (declarator.Initializer?.Value is ObjectCreationExpressionSyntax creation)
            {
                return DotnetNames.SimpleTypeName(creation.Type);
            }

            if (LoadTarget(declarator.Initializer?.Value) is AwaitExpressionSyntax awaited
                && UnwrapAwaited(awaited.Expression) is InvocationExpressionSyntax load
                && load.Expression is MemberAccessExpressionSyntax member
                && member.Expression is IdentifierNameSyntax repository
                && receivers.TryGetValue(repository.Identifier.ValueText, out var repoType)
                && DotnetNames.KindOf(repoType).EndsWith("Repository", StringComparison.Ordinal)
                && member.Name.Identifier.ValueText is { } method
                && method.EndsWith("Async", StringComparison.Ordinal)
                && (method.StartsWith("Get", StringComparison.Ordinal)
                    || method.StartsWith("Find", StringComparison.Ordinal)
                    || method.StartsWith("Load", StringComparison.Ordinal)
                    || method.StartsWith("Single", StringComparison.Ordinal)
                    || method.StartsWith("List", StringComparison.Ordinal))
                && RepositoryAggregateName(DotnetNames.KindOf(repoType)) is { } aggregate)
            {
                return aggregate;
            }

            if (declarator.Parent is VariableDeclarationSyntax declaration
                && declaration.Type is not IdentifierNameSyntax { Identifier.ValueText: "var" })
            {
                return DotnetNames.SimpleTypeName(declaration.Type);
            }

            if (declarator.Initializer?.Value is InvocationExpressionSyntax factory
                && factory.Expression is MemberAccessExpressionSyntax factoryMember
                && factoryMember.Expression is IdentifierNameSyntax factoryType
                && aggregateRoots.Contains(ResolveAlias(aliases, factoryType.Identifier.ValueText)))
            {
                return ResolveAlias(aliases, factoryType.Identifier.ValueText);
            }

            if (declarator.Initializer?.Value is InvocationExpressionSyntax linqInit
                && linqInit.Expression is MemberAccessExpressionSyntax linqInitMember
                && linqInitMember.Name.Identifier.ValueText is "FirstOrDefault" or "First" or "SingleOrDefault" or "Single" or "LastOrDefault" or "Last" or "MaxBy" or "MinBy"
                && ResolveReceiverType(linqInitMember.Expression, invocation, receivers, new Dictionary<string, string>(), aliases, aggregateRoots, contexts, seen) is { } sourceCollection)
            {
                return ElementType(sourceCollection);
            }

            if (declarator.Initializer?.Value is { } initExpr
                && ResolveReceiverType(initExpr, invocation, receivers, new Dictionary<string, string>(), aliases, aggregateRoots, contexts, seen) is { } resolvedInit)
            {
                return resolvedInit;
            }
        }

        foreach (var loop in scope.DescendantNodes().OfType<ForEachStatementSyntax>())
        {
            if (loop.Identifier.ValueText == name)
            {
                if (loop.Expression is IdentifierNameSyntax enumerated
                    && AggregateLocalType(invocation, enumerated.Identifier.ValueText, receivers, aliases, aggregateRoots, contexts, seen) is { } element)
                {
                    return ElementType(element);
                }

                if (ResolveReceiverType(loop.Expression, invocation, receivers, new Dictionary<string, string>(), aliases, aggregateRoots, contexts, seen) is { } chainElement)
                {
                    return ElementType(chainElement);
                }
            }
        }

        if (scope is MethodDeclarationSyntax methodScope)
        {
            foreach (var parameter in methodScope.ParameterList.Parameters)
            {
                if (parameter.Identifier.ValueText == name && parameter.Type is not null)
                {
                    return DotnetNames.SimpleTypeName(parameter.Type);
                }
            }
        }

        return null;
    }

    /// <summary>Builds a local property-only context index from sibling files and the module <c>Contexts</c> folder when no global index was supplied.</summary>
    /// <param name="file">The file path being read.</param>
    /// <param name="tree">The parsed syntax tree of the file.</param>
    /// <param name="receivers">The injected receivers of the class.</param>
    /// <returns>A local property-only context index, or null.</returns>
    static MessageContextIndex? BuildLocalContextFallback(string file, SyntaxTree tree, Dictionary<string, string> receivers)
    {
        if (!receivers.Values.Any(type => DotnetNames.KindOf(type) == "IMessageContext")
            && string.IsNullOrWhiteSpace(file))
        {
            return null;
        }

        try
        {
            var fullFile = System.IO.Path.GetFullPath(file);
            var folder = System.IO.Path.GetDirectoryName(fullFile);
            if (folder is null || !System.IO.Directory.Exists(folder))
            {
                return null;
            }

            var candidateFiles = new List<string>();
            candidateFiles.AddRange(System.IO.Directory.GetFiles(folder, "*.cs"));
            var dir = new System.IO.DirectoryInfo(folder);
            for (var step = 0; step < 4 && dir is not null; step++, dir = dir.Parent)
            {
                var contextsDir = System.IO.Path.Combine(dir.FullName, "Contexts");
                if (System.IO.Directory.Exists(contextsDir))
                {
                    candidateFiles.AddRange(System.IO.Directory.GetFiles(contextsDir, "*.cs"));
                    break;
                }
            }

            var roots = new List<SyntaxNode>();
            foreach (var candidate in candidateFiles.Distinct(StringComparer.Ordinal))
            {
                var parsed = string.Equals(candidate, fullFile, StringComparison.Ordinal)
                    ? tree
                    : CSharpSyntaxTree.ParseText(System.IO.File.ReadAllText(candidate), path: candidate);
                roots.Add(parsed.GetRoot());
            }

            return MessageContextIndex.BuildPropertiesOnly(roots);
        }
        catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Finds static aggregate factory calls delegated to a sibling <c>*Mappings</c> class in the same folder.</summary>
    /// <param name="file">The handler file path.</param>
    /// <param name="mappingsTypeName">The sibling mappings class simple name.</param>
    /// <param name="mappingsMethodName">The called static method name on the mappings class.</param>
    /// <param name="aggregateRoots">The simple names of known aggregate roots.</param>
    /// <returns>The delegated aggregate root static calls.</returns>
    static List<(string Receiver, string Method)> SiblingMappingsFactoryCalls(
        string file,
        string mappingsTypeName,
        string mappingsMethodName,
        HashSet<string> aggregateRoots)
    {
        var results = new List<(string Receiver, string Method)>();
        if (string.IsNullOrWhiteSpace(file))
        {
            return results;
        }

        try
        {
            var folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file));
            if (folder is null)
            {
                return results;
            }

            var mappingsFile = System.IO.Path.Combine(folder, mappingsTypeName + ".cs");
            if (!System.IO.File.Exists(mappingsFile))
            {
                return results;
            }

            var tree = CSharpSyntaxTree.ParseText(System.IO.File.ReadAllText(mappingsFile), path: mappingsFile);
            var aliases = UsingAliases(tree);
            foreach (var type in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(type.Identifier.ValueText, mappingsTypeName, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (!string.Equals(method.Identifier.ValueText, mappingsMethodName, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (var call in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
                    {
                        if (call.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax target } access)
                        {
                            var resolved = ResolveAlias(aliases, target.Identifier.ValueText);
                            if (aggregateRoots.Contains(resolved))
                            {
                                results.Add((resolved, access.Name.Identifier.ValueText));
                            }
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException or ArgumentException)
        {
            return results;
        }

        return results;
    }

    /// <summary>The using aliases the file declares, each with the simple name it names.</summary>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <returns>The alias name with its target's simple name.</returns>
    static Dictionary<string, string> UsingAliases(SyntaxTree tree)
    {
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var directive in tree.GetRoot().DescendantNodes().OfType<UsingDirectiveSyntax>())
        {
            if (directive.Alias is null || directive.Name is null)
            {
                continue;
            }

            var target = directive.Name.ToString();
            var generic = target.IndexOf('<');

            if (generic >= 0)
            {
                target = target[..generic];
            }

            var dot = target.LastIndexOf('.');

            aliases[directive.Alias.Name.Identifier.ValueText] = dot >= 0 ? target[(dot + 1)..] : target;
        }

        return aliases;
    }

    /// <summary>The simple name a file name means: its alias target, or itself when the file aliases nothing by it.</summary>
    /// <param name="aliases">The file's using aliases, each with the simple name it names.</param>
    /// <param name="name">The name as written.</param>
    /// <returns>The alias target's simple name, or the name itself.</returns>
    static string ResolveAlias(Dictionary<string, string> aliases, string name) =>
        aliases.TryGetValue(name, out var target) ? target : name;

    /// <summary>The loaded value of an initializer: the left side of a null-coalescing fallback, or the value itself.</summary>
    /// <param name="value">The local's initializer value.</param>
    /// <returns>The loaded value, or null when the local has no initializer.</returns>
    static ExpressionSyntax? LoadTarget(ExpressionSyntax? value) =>
        value is BinaryExpressionSyntax coalesce && coalesce.IsKind(SyntaxKind.CoalesceExpression)
            ? coalesce.Left
            : value;

    /// <summary>The awaited call without its <c>ConfigureAwait</c>, so an awaited load reads through it.</summary>
    /// <param name="awaited">The awaited expression.</param>
    /// <returns>The repository load call, or the expression itself when it configures no await.</returns>
    static ExpressionSyntax UnwrapAwaited(ExpressionSyntax awaited)
    {
        if (awaited is InvocationExpressionSyntax configured
            && configured.Expression is MemberAccessExpressionSyntax configuredMember
            && configuredMember.Name.Identifier.ValueText == "ConfigureAwait"
            && configuredMember.Expression is InvocationExpressionSyntax inner)
        {
            return inner;
        }

        return awaited;
    }

    /// <summary>The element type a loop variable takes: the type itself, or its first type argument for a collection.</summary>
    /// <param name="enumerated">The resolved type of what the loop enumerates.</param>
    /// <returns>The element type the loop variable holds.</returns>
    static string ElementType(string enumerated)
    {
        var open = enumerated.IndexOf('<');
        var close = enumerated.LastIndexOf('>');

        if (open < 0 || close < open)
        {
            return enumerated;
        }

        var first = enumerated[(open + 1)..close].Split(',')[0].Trim();
        var dot = first.LastIndexOf('.');

        return dot >= 0 ? first[(dot + 1)..] : first;
    }

    /// <summary>The aggregate a repository interface serves, or null when it names none.</summary>
    /// <param name="face">The repository interface name.</param>
    /// <returns>The interface name without its leading I and trailing Repository, or null when it does not end with Repository.</returns>
    public static string? RepositoryAggregateName(string face)
    {
        var type = face;

        if (type.StartsWith('I') && type.Length > 1 && char.IsUpper(type[1]))
        {
            type = type[1..];
        }

        return type.EndsWith("Repository", StringComparison.Ordinal) && type.Length > "Repository".Length
            ? type[..^"Repository".Length]
            : null;
    }
}
