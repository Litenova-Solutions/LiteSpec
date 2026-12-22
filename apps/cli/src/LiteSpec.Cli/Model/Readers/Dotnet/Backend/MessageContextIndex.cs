using LiteSpec.Cli.Model.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>
///     Indexes declared C# record and class member types, implemented message interfaces, and
///     per-message-overload dispatches of <c>I*ContextLoader&lt;TMessage, TContext&gt;</c>
///     implementations across the parsed backend files.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
sealed class MessageContextIndex
{
    /// <summary>The recognized context-loader interface simple names.</summary>
    private static readonly HashSet<string> LoaderInterfaceNames = new(StringComparer.Ordinal)
    {
        "ICommandContextLoader",
        "IQueryContextLoader",
        "IEventContextLoader",
        "IMessageContextLoader",
    };

    /// <summary>Declared properties and primary-constructor parameters keyed by declaring type simple name.</summary>
    private readonly Dictionary<string, Dictionary<string, string>> _typeProperties;

    /// <summary>Implemented non-framework message interfaces keyed by concrete message simple name.</summary>
    private readonly Dictionary<string, HashSet<string>> _messageInterfaces;

    /// <summary>Attributed context-loader dispatches keyed by context type and handled message/interface type.</summary>
    private readonly Dictionary<(string ContextType, string MessageType), List<CodeDispatch>> _loaderDispatches;

    /// <summary>Initializes a new instance of the <see cref="MessageContextIndex" /> class.</summary>
    /// <param name="typeProperties">The declared properties by type simple name.</param>
    /// <param name="messageInterfaces">The implemented interfaces by message simple name.</param>
    /// <param name="loaderDispatches">The context-loader dispatches by context and message type.</param>
    private MessageContextIndex(
        Dictionary<string, Dictionary<string, string>> typeProperties,
        Dictionary<string, HashSet<string>> messageInterfaces,
        Dictionary<(string ContextType, string MessageType), List<CodeDispatch>> loaderDispatches)
    {
        _typeProperties = typeProperties;
        _messageInterfaces = messageInterfaces;
        _loaderDispatches = loaderDispatches;
    }

    /// <summary>Gets an empty context index for isolated syntax-only unit tests.</summary>
    public static MessageContextIndex Empty { get; } = new([], [], []);

    /// <summary>Builds a property-only context index from parsed syntax roots when no full backend read is active.</summary>
    /// <param name="roots">The syntax roots to index.</param>
    /// <returns>The property-only context index.</returns>
    public static MessageContextIndex BuildPropertiesOnly(IEnumerable<SyntaxNode> roots)
    {
        var typeProperties = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var root in roots)
        {
            foreach (var declared in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                var typeName = declared.Identifier.ValueText;
                if (typeName.Length > 0)
                {
                    CollectTypeProperties(declared, typeName, typeProperties);
                }
            }
        }

        return new MessageContextIndex(typeProperties, [], []);
    }

    /// <summary>Builds the context index across all parsed backend files.</summary>
    /// <param name="trees">The parsed syntax trees keyed by file path.</param>
    /// <param name="summaries">The file summaries keyed by file path.</param>
    /// <param name="files">The ordered file list.</param>
    /// <param name="helpers">The called-method helper index.</param>
    /// <param name="qualified">The namespace-qualified kinds of this read.</param>
    /// <returns>The populated message context index.</returns>
    public static MessageContextIndex Build(
        IReadOnlyDictionary<string, SyntaxTree> trees,
        IReadOnlyDictionary<string, SyntaxTreeCache.FileSummary> summaries,
        IReadOnlyList<string> files,
        Dictionary<string, List<CalledMethod>> helpers,
        QualifiedKinds qualified)
    {
        var typeProperties = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var messageInterfaces = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var loaderDispatches = new Dictionary<(string ContextType, string MessageType), List<CodeDispatch>>();

        foreach (var file in files)
        {
            if (!summaries.TryGetValue(file, out var summary) || !trees.TryGetValue(file, out var tree))
            {
                continue;
            }

            foreach (var declared in summary.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                var typeName = declared.Identifier.ValueText;
                if (typeName.Length == 0)
                {
                    continue;
                }

                CollectTypeProperties(declared, typeName, typeProperties);
                CollectImplementedInterfaces(declared, typeName, messageInterfaces);
                CollectContextLoaderDispatches(declared, tree, file, helpers, qualified, loaderDispatches);
            }
        }

        return new MessageContextIndex(typeProperties, messageInterfaces, loaderDispatches);
    }

    /// <summary>Resolves the simple type name of property <paramref name="propertyName" /> on <paramref name="declaringTypeName" />, or null when unknown.</summary>
    /// <param name="declaringTypeName">The simple or generic declaring type name.</param>
    /// <param name="propertyName">The member name accessed on an instance of that type.</param>
    /// <returns>The simple property type (preserving generic arguments), or null.</returns>
    public string? PropertyTypeOf(string declaringTypeName, string propertyName)
    {
        var simple = DotnetNames.SimpleName(declaringTypeName.TrimEnd('?'));
        return _typeProperties.TryGetValue(simple, out var props)
            && props.TryGetValue(propertyName, out var propType)
                ? propType
                : null;
    }

    /// <summary>Returns all context-loader dispatches attributable to a handler or reaction handling <paramref name="handledMessageType" /> and injecting the given receivers.</summary>
    /// <param name="declared">The handler or reaction declaration.</param>
    /// <param name="handledMessageType">The simple message type handled by the class.</param>
    /// <returns>The context-loader dispatches matched strictly to <paramref name="handledMessageType" /> or its marker interfaces.</returns>
    public List<CodeDispatch> DispatchesForHandler(BaseTypeDeclarationSyntax declared, string handledMessageType)
    {
        if (string.IsNullOrEmpty(handledMessageType) || _loaderDispatches.Count == 0)
        {
            return [];
        }

        var messageSimple = DotnetNames.SimpleName(handledMessageType);
        var receivers = ClassDetailsReader.ReceiverTypes(declared);
        var contextTypes = new List<string>();

        foreach (var type in receivers.Values)
        {
            if (DotnetNames.KindOf(type) == "IMessageContext" && ExtractFirstGenericArgument(type) is { Length: > 0 } ctxType)
            {
                if (!contextTypes.Contains(ctxType, StringComparer.Ordinal))
                {
                    contextTypes.Add(ctxType);
                }
            }
        }

        if (contextTypes.Count == 0)
        {
            return [];
        }

        var candidateMessages = new List<string> { messageSimple };
        if (_messageInterfaces.TryGetValue(messageSimple, out var implemented))
        {
            foreach (var face in implemented.OrderBy(item => item, StringComparer.Ordinal))
            {
                if (!candidateMessages.Contains(face, StringComparer.Ordinal))
                {
                    candidateMessages.Add(face);
                }
            }
        }

        var found = new List<CodeDispatch>();
        foreach (var contextType in contextTypes)
        {
            foreach (var candidateMessage in candidateMessages)
            {
                if (_loaderDispatches.TryGetValue((contextType, candidateMessage), out var dispatches))
                {
                    found.AddRange(dispatches);
                }
            }
        }

        return found;
    }

    /// <summary>Extracts the first generic type argument simple name from a type text like <c>IMessageContext&lt;OrderContext&gt;</c>.</summary>
    /// <param name="type">The type text.</param>
    /// <returns>The simple name of the first type argument, or null.</returns>
    public static string? ExtractFirstGenericArgument(string type)
    {
        var open = type.IndexOf('<');
        var close = type.LastIndexOf('>');
        if (open < 0 || close <= open + 1)
        {
            return null;
        }

        var arg = type[(open + 1)..close].Split(',')[0].Trim().TrimEnd('?');
        return DotnetNames.SimpleName(arg);
    }

    /// <summary>Collects the primary-constructor parameters and declared properties of one type declaration.</summary>
    /// <param name="declared">The type declaration to inspect.</param>
    /// <param name="typeName">The simple type name.</param>
    /// <param name="typeProperties">The destination map of properties by type name.</param>
    private static void CollectTypeProperties(
        TypeDeclarationSyntax declared,
        string typeName,
        Dictionary<string, Dictionary<string, string>> typeProperties)
    {
        if (!typeProperties.TryGetValue(typeName, out var props))
        {
            props = new Dictionary<string, string>(StringComparer.Ordinal);
            typeProperties[typeName] = props;
        }

        if (declared.ParameterList is not null)
        {
            foreach (var parameter in declared.ParameterList.Parameters)
            {
                if (parameter.Type is not null && parameter.Identifier.ValueText.Length > 0)
                {
                    props.TryAdd(parameter.Identifier.ValueText, DotnetNames.SimpleTypeName(parameter.Type));
                }
            }
        }

        foreach (var property in declared.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (property.Identifier.ValueText.Length > 0)
            {
                props.TryAdd(property.Identifier.ValueText, DotnetNames.SimpleTypeName(property.Type));
            }
        }
    }

    /// <summary>Collects the non-framework base interfaces implemented by one type declaration.</summary>
    /// <param name="declared">The type declaration to inspect.</param>
    /// <param name="typeName">The simple type name.</param>
    /// <param name="messageInterfaces">The destination map of implemented interfaces by type name.</param>
    private static void CollectImplementedInterfaces(
        TypeDeclarationSyntax declared,
        string typeName,
        Dictionary<string, HashSet<string>> messageInterfaces)
    {
        if (declared.BaseList is null)
        {
            return;
        }

        foreach (var baseType in declared.BaseList.Types)
        {
            var face = DotnetNames.SimpleName(DotnetNames.SimpleTypeName(baseType.Type));
            if (face.Length == 0 || face is "ICommand" or "IQuery" or "IEvent" or "IMessage")
            {
                continue;
            }

            if (!messageInterfaces.TryGetValue(typeName, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                messageInterfaces[typeName] = set;
            }

            set.Add(face);
        }
    }

    /// <summary>Collects per-overload <c>LoadAsync</c> dispatches on a context-loader type declaration.</summary>
    /// <param name="declared">The candidate context-loader type declaration.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file path.</param>
    /// <param name="helpers">The called-method helper index.</param>
    /// <param name="qualified">The namespace-qualified kinds of this read.</param>
    /// <param name="loaderDispatches">The destination map of dispatches by context and message type.</param>
    private static void CollectContextLoaderDispatches(
        TypeDeclarationSyntax declared,
        SyntaxTree tree,
        string file,
        Dictionary<string, List<CalledMethod>> helpers,
        QualifiedKinds qualified,
        Dictionary<(string ContextType, string MessageType), List<CodeDispatch>> loaderDispatches)
    {
        if (declared.BaseList is null)
        {
            return;
        }

        var loaderBindings = new List<(string MessageType, string ContextType)>();

        foreach (var baseType in declared.BaseList.Types)
        {
            var typeSyntax = baseType.Type is QualifiedNameSyntax q ? q.Right : baseType.Type;
            if (typeSyntax is GenericNameSyntax generic
                && LoaderInterfaceNames.Contains(generic.Identifier.ValueText)
                && generic.TypeArgumentList.Arguments.Count == 2)
            {
                var msgType = DotnetNames.SimpleName(DotnetNames.SimpleTypeName(generic.TypeArgumentList.Arguments[0]));
                var ctxType = DotnetNames.SimpleName(DotnetNames.SimpleTypeName(generic.TypeArgumentList.Arguments[1]));
                if (msgType.Length > 0 && ctxType.Length > 0)
                {
                    loaderBindings.Add((msgType, ctxType));
                }
            }
        }

        if (loaderBindings.Count == 0)
        {
            return;
        }

        foreach (var method in declared.Members.OfType<MethodDeclarationSyntax>())
        {
            if (method.Identifier.ValueText != "LoadAsync" || method.ParameterList.Parameters.Count == 0)
            {
                continue;
            }

            var firstParamType = method.ParameterList.Parameters[0].Type;
            if (firstParamType is null)
            {
                continue;
            }

            var paramMessageType = DotnetNames.SimpleName(DotnetNames.SimpleTypeName(firstParamType));
            if (paramMessageType.Length == 0)
            {
                continue;
            }

            var matchingContexts = loaderBindings
                .Where(binding => string.Equals(binding.MessageType, paramMessageType, StringComparison.Ordinal))
                .Select(binding => binding.ContextType)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (matchingContexts.Count == 0)
            {
                matchingContexts = loaderBindings
                    .Select(binding => binding.ContextType)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
            }

            var dispatches = DispatchReader.DispatchesOfMethod(declared, method, tree, file, helpers, qualified);
            if (dispatches.Count == 0)
            {
                continue;
            }

            foreach (var ctxType in matchingContexts)
            {
                var key = (ctxType, paramMessageType);
                if (!loaderDispatches.TryGetValue(key, out var list))
                {
                    list = [];
                    loaderDispatches[key] = list;
                }

                list.AddRange(dispatches);
            }
        }
    }
}
