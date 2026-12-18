using LiteSpec.Cli.Model.Code;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>Reads one handler, one event handler, or one job host, with its shape.</summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
static class HandlerReader
{
    /// <summary>Reads one handler: its use case from its one use-case mark, its shape from its class.</summary>
    /// <param name="file">The file.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="declared">The handler declaration.</param>
    /// <param name="marks">The marks the handler carries.</param>
    /// <param name="model">The code model the handler adds to.</param>
    /// <param name="helpers">The helper index of this read.</param>
    /// <param name="aggregateRoots">The simple names of known aggregate roots.</param>
    /// <param name="holders">The classes whose constructor takes a repository.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <param name="constants">The constant string value by declaring type and member.</param>
    /// <param name="semantics">The read semantics, or null when the syntax-only path runs.</param>
    /// <param name="contexts">The message-context index of this read, or null.</param>
    public static void ReadHandler(
        string file,
        SyntaxTree tree,
        TypeDeclarationSyntax declared,
        IReadOnlyList<CodeMark> marks,
        CodeFacts model,
        Dictionary<string, List<CalledMethod>> helpers,
        HashSet<string> aggregateRoots,
        HashSet<string> holders,
        QualifiedKinds qualified,
        IReadOnlyDictionary<string, string> constants,
        BackendSemantics? semantics,
        MessageContextIndex? contexts = null)
    {
        var useCase = ElementReader.SingleMark(marks, "use-case/") ?? "";

        Identifiers.TrySplit(useCase, out _, out var home, out var name);

        var message = ClassDetailsReader.MessageTypeOf(declared, tree, semantics);
        var qualifiedName = DotnetNames.QualifiedNameOf(declared);
        var handlesQuery = qualified.QueryHandlers.Contains(qualifiedName) || ImplementsFace(declared, "IQueryHandler", tree, semantics);
        var handlesCommand = qualified.CommandHandlers.Contains(qualifiedName) || ImplementsFace(declared, "ICommandHandler", tree, semantics);
        var kind = handlesQuery && !handlesCommand
            ? "query"
            : "command";
        var details = ClassDetailsReader.HandlerDetailsOf(declared, tree, file, helpers, aggregateRoots, holders, kind == "query", qualified, constants, semantics, contexts);

        model.Handlers.Add(new CodeHandler(
            useCase,
            home ?? "",
            name,
            OperationOf(message),
            kind,
            file,
            details.Class,
            details.Line,
            details.Repositories,
            details.Refusals,
            details.Thrown,
            details.Dispatches,
            details.MessageType,
            details.DependencyCount,
            details.AggregateCalls,
            details.Collaborators,
            details.LoopReads,
            details.MemoryFilters)
        {
            FactoryCalls = details.FactoryCalls,
        });
    }

    /// <summary>Reads one event handler: its reaction mark, and a use-case mark when one sits beside it.</summary>
    /// <param name="file">The file.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="declared">The event handler declaration.</param>
    /// <param name="marks">The marks the event handler carries.</param>
    /// <param name="model">The code model the reaction adds to.</param>
    /// <param name="helpers">The helper index of this read.</param>
    /// <param name="holders">The classes whose constructor takes a repository.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <param name="constants">The constant string value by declaring type and member.</param>
    /// <param name="semantics">The read semantics, or null when the syntax-only path runs.</param>
    /// <param name="contexts">The message-context index of this read, or null.</param>
    public static void ReadReaction(
        string file,
        SyntaxTree tree,
        TypeDeclarationSyntax declared,
        IReadOnlyList<CodeMark> marks,
        CodeFacts model,
        Dictionary<string, List<CalledMethod>> helpers,
        HashSet<string> holders,
        QualifiedKinds qualified,
        IReadOnlyDictionary<string, string> constants,
        BackendSemantics? semantics,
        MessageContextIndex? contexts = null)
    {
        var eventType = EventTypeOf(declared, tree, semantics);
        var dispatches = DispatchReader.DispatchesOf(declared, tree, file, helpers, qualified);
        if (contexts is not null)
        {
            var seenEffects = dispatches
                .Select(dispatch => (dispatch.Verb, dispatch.Target, dispatch.Detail))
                .ToHashSet();
            foreach (var loaderDispatch in contexts.DispatchesForHandler(declared, eventType))
            {
                if (seenEffects.Add((loaderDispatch.Verb, loaderDispatch.Target, loaderDispatch.Detail)))
                {
                    dispatches.Add(loaderDispatch);
                }
            }
        }

        model.Reactions.Add(new CodeReaction(
            declared.Identifier.ValueText,
            file,
            tree.GetLineSpan(declared.Span).StartLinePosition.Line + 1,
            ElementReader.SingleMark(marks, "use-case/"),
            ElementReader.SingleMark(marks, "reaction/"),
            ClassDetailsReader.RepositoriesOf(declared, tree, file),
            ClassDetailsReader.RefusalsOf(declared, tree, file, constants, semantics),
            ClassDetailsReader.ThrownOf(declared, tree, file, semantics),
            dispatches,
            ClassDetailsReader.DependencyCountOf(declared),
            ClassActivityReader.CollaboratorsOf(declared, tree, file, holders),
            ClassActivityReader.LoopReadsOf(declared, tree, file),
            eventType,
            QualifiedEventTypeOf(declared, tree, semantics, eventType),
            DotnetNames.QualifiedNameOf(declared),
            declared.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AbstractKeyword)),
            IsInterfaceEventName(eventType)));
    }

    /// <summary>Whether an event type name is an open interface event, such as <c>IIntegrationEvent</c> or <c>IModuleEvent</c>.</summary>
    /// <param name="eventType">The simple subscribed event type name.</param>
    /// <returns>True when the name opens with <c>I</c> before a capital letter and closes with <c>Event</c>.</returns>
    static bool IsInterfaceEventName(string eventType) =>
        eventType.Length > 2
        && eventType[0] == 'I'
        && char.IsUpper(eventType[1])
        && eventType.EndsWith("Event", StringComparison.Ordinal);

    /// <summary>
    ///     The subscribed event type qualified through the file's usings and aliases: the semantic
    ///     type's fully qualified name when the semantic read resolves it, else the base list's type
    ///     argument resolved as written, else the simple name in the declaring namespace.
    /// </summary>
    /// <param name="declared">The event handler declaration.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="semantics">The read semantics, or null when the syntax-only path runs.</param>
    /// <param name="eventType">The simple subscribed event type name.</param>
    /// <returns>The qualified subscribed event type name, or the simple name when nothing qualifies it.</returns>
    private static string QualifiedEventTypeOf(TypeDeclarationSyntax declared, SyntaxTree tree, BackendSemantics? semantics, string eventType)
    {
        if ((declared.BaseList is not null
                || declared.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
            && semantics?.ModelFor(tree) is { } model
            && model.GetDeclaredSymbol(declared) is INamedTypeSymbol symbol)
        {
            foreach (var face in symbol.AllInterfaces)
            {
                if (face.Name is "IEventHandler" or "IDomainEventReaction"
                    && face.TypeArguments.Length > 0
                    && face.TypeArguments[0] is not IErrorTypeSymbol)
                {
                    var shown = face.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                    return shown.StartsWith("global::", StringComparison.Ordinal) ? shown["global::".Length..] : shown;
                }
            }
        }

        if (declared.BaseList is not null)
        {
            foreach (var baseType in declared.BaseList.Types)
            {
                var name = baseType.Type is QualifiedNameSyntax qualified ? qualified.Right : baseType.Type;

                if (name is GenericNameSyntax generic
                    && generic.Identifier.ValueText is "IEventHandler" or "IDomainEventReaction"
                    && generic.TypeArgumentList.Arguments.FirstOrDefault() is { } argument)
                {
                    return EventProducers.QualifiedNameOf(argument, declared, semantics?.ModelFor(tree));
                }
            }
        }

        var space = DotnetNames.NamespaceOf(declared);

        return space.Length == 0 || eventType.Length == 0 ? eventType : space + "." + eventType;
    }

    /// <summary>The event a handler subscribes to: the first event-handler interface's type argument, or its Handle method's first parameter.</summary>
    /// <param name="declared">The event handler declaration.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="semantics">The read semantics, or null when the syntax-only path runs.</param>
    /// <returns>The simple name of the subscribed event type, or empty when the handler names none.</returns>
    private static string EventTypeOf(TypeDeclarationSyntax declared, SyntaxTree tree, BackendSemantics? semantics)
    {
        // The semantic read needs a base list or a partial part to carry the
        // event-handler interface; without either it finds nothing.
        if ((declared.BaseList is not null
                || declared.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
            && semantics?.ModelFor(tree) is { } model
            && model.GetDeclaredSymbol(declared) is INamedTypeSymbol symbol
            && HandlerInterfaces.EventOf(symbol) is { Length: > 0 } subscribed)
        {
            return subscribed;
        }

        if (declared.BaseList is not null)
        {
            foreach (var baseType in declared.BaseList.Types)
            {
                var name = baseType.Type is QualifiedNameSyntax qualified ? qualified.Right : baseType.Type;

                if (name is GenericNameSyntax generic
                    && generic.Identifier.ValueText is "IEventHandler" or "IDomainEventReaction"
                    && generic.TypeArgumentList.Arguments.FirstOrDefault() is { } argument)
                {
                    return DotnetNames.SimpleName(DotnetNames.SimpleTypeName(argument));
                }
            }
        }

        return DotnetNames.SimpleName(ClassDetailsReader.MessageTypeOf(declared, tree, semantics));
    }

    /// <summary>Reads one job host: its job mark, and a use-case mark when one sits beside it.</summary>
    /// <param name="file">The file.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="declared">The job host declaration.</param>
    /// <param name="marks">The marks the job host carries.</param>
    /// <param name="model">The code model the job adds to.</param>
    /// <param name="helpers">The helper index of this read.</param>
    /// <param name="holders">The classes whose constructor takes a repository.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <param name="constants">The constant string value by declaring type and member.</param>
    /// <param name="semantics">The read semantics, or null when the syntax-only path runs.</param>
    public static void ReadJob(
        string file,
        SyntaxTree tree,
        TypeDeclarationSyntax declared,
        IReadOnlyList<CodeMark> marks,
        CodeFacts model,
        Dictionary<string, List<CalledMethod>> helpers,
        HashSet<string> holders,
        QualifiedKinds qualified,
        IReadOnlyDictionary<string, string> constants,
        BackendSemantics? semantics)
    {
        var dispatches = DispatchReader.DispatchesOf(declared, tree, file, helpers, qualified);

        // A registration host sends no command: it registers the commands for the runtime to run,
        // so each message it constructs is the runs edge it takes, except a message it already
        // sends itself, such as the query that selects what to register.
        if (!dispatches.Any(dispatch => dispatch.Verb == "runs"))
        {
            var sent = dispatches.Select(dispatch => dispatch.Target).ToHashSet(StringComparer.Ordinal);
            dispatches.AddRange(ConstructedMessages(declared, tree, file)
                .Where(constructed => !sent.Contains(constructed.Target)));
        }

        model.Jobs.Add(new CodeJob(
            declared.Identifier.ValueText,
            file,
            tree.GetLineSpan(declared.Span).StartLinePosition.Line + 1,
            ElementReader.SingleMark(marks, "use-case/"),
            ElementReader.SingleMark(marks, "job/"),
            ClassDetailsReader.RepositoriesOf(declared, tree, file),
            ClassDetailsReader.RefusalsOf(declared, tree, file, constants, semantics),
            ClassDetailsReader.ThrownOf(declared, tree, file, semantics),
            dispatches,
            ClassDetailsReader.DependencyCountOf(declared),
            ClassActivityReader.CollaboratorsOf(declared, tree, file, holders),
            ClassActivityReader.LoopReadsOf(declared, tree, file)));
    }

    /// <summary>The messages a job host constructs: each <c>*Command</c> or <c>*Query</c> it builds, as a runs edge.</summary>
    /// <param name="declared">The job host declaration.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <returns>The runs dispatches the constructed messages take, in line order.</returns>
    static List<CodeDispatch> ConstructedMessages(TypeDeclarationSyntax declared, SyntaxTree tree, string file)
    {
        var found = new List<CodeDispatch>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var creation in declared.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
        {
            var message = DotnetNames.SimpleName(DotnetNames.SimpleTypeName(creation.Type));
            var stem = message.EndsWith("Command", StringComparison.Ordinal)
                ? message[..^"Command".Length]
                : message.EndsWith("Query", StringComparison.Ordinal)
                    ? message[..^"Query".Length]
                    : null;

            if (stem is { Length: > 0 } && seen.Add(message))
            {
                found.Add(new CodeDispatch(
                    "runs",
                    message,
                    "",
                    file,
                    tree.GetLineSpan(creation.Span).StartLinePosition.Line + 1));
            }
        }

        found.Sort((left, right) => left.Line.CompareTo(right.Line));

        return found;
    }

    /// <summary>The message stem: the message type name without its Command or Query suffix.</summary>
    /// <param name="message">The message type name.</param>
    /// <returns>The message stem.</returns>
    public static string OperationOf(string message)
    {
        foreach (var suffix in new[] { "Command", "Query" })
        {
            if (message.EndsWith(suffix, StringComparison.Ordinal) && message.Length > suffix.Length)
            {
                return message[..^suffix.Length];
            }
        }

        return message;
    }

    /// <summary>Whether the type lists the interface among its bases, generic or not, or implements it through a base type.</summary>
    /// <param name="declared">The type declaration.</param>
    /// <param name="face">The interface name.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="semantics">The read semantics, or null when the syntax-only path runs.</param>
    /// <returns>True when the type lists or implements the interface.</returns>
    public static bool ImplementsFace(TypeDeclarationSyntax declared, string face, SyntaxTree tree, BackendSemantics? semantics)
    {
        // A face listed directly already decides the answer, so the semantic
        // read runs only when the base list does not name it.
        if (declared.BaseList is not null
            && declared.BaseList.Types
                .Select(type => DotnetNames.BaseName(type.Type))
                .Any(baseName => baseName == face || baseName.StartsWith(face + "<", StringComparison.Ordinal)))
        {
            return true;
        }

        return semantics?.ModelFor(tree) is { } model
            && model.GetDeclaredSymbol(declared) is INamedTypeSymbol symbol
            && HandlerInterfaces.Implements(symbol, face);
    }
}
