using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;
using LiteSpec.Analyzers.Rules;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;

using static LiteSpec.Analyzers.Generation.Sources.GeneratedText;

namespace LiteSpec.Analyzers.Generation.Sources;

/// <summary>Writes the assembly registry: the use case each message and published operation runs, and the operation map of the endpoints a module-layout host holds.</summary>
/// <follows>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</follows>
internal static class RegistryWriter
{
    /// <summary>
    /// Names the endpoint operation from the use-case name: the part after the module dot, with
    /// each kebab word capitalized. An identifier that carries no use-case name yields null and
    /// the endpoint takes no operation entry; the checks own the malformed mark.
    /// </summary>
    /// <param name="id">The use-case identifier.</param>
    /// <returns>The operation name, or null when the identifier carries none.</returns>
    internal static string? OperationName(string id)
    {
        if (!Identifiers.TrySplit(id, out var prefix, out var home, out var name)
            || prefix != "use-case"
            || home is null
            || name.Length == 0)
        {
            return null;
        }

        return PascalName(name);
    }

    /// <summary>Emits the registry.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    /// <param name="grants">The access grants read from the record pages, by use-case identifier.</param>
    /// <param name="domainEventTranslations">Each domain event with its translated module and integration events.</param>
    internal static void EmitRegistry(
        SourceProductionContext context,
        List<MarkedType> types,
        Dictionary<string, string> grants,
        ImmutableArray<DomainEventTranslationFacts> domainEventTranslations)
    {
        var messages = MessageUseCasesOf(context, types);
        var operations = OperationUseCasesOf(types);
        context.AddSource("LiteSpecRegistry.g.cs", RegistryText(types, grants, messages, operations, domainEventTranslations));
    }

    /// <summary>
    /// Maps each message one marked handler serves to that handler's use case: a class with
    /// exactly one use-case mark whose handler interface names a message. A message two marked
    /// handlers serve with different use cases reports LS5011 naming both handlers and takes no
    /// entry; two handlers sharing one use case take one entry.
    /// </summary>
    /// <param name="context">The source production context.</param>
    /// <param name="types">The marked types in full-name order.</param>
    /// <returns>The message entries in message order.</returns>
    private static List<MessageUseCase> MessageUseCasesOf(SourceProductionContext context, List<MarkedType> types)
    {
        var grouped = new Dictionary<string, List<MessageClaim>>(StringComparer.Ordinal);

        foreach (var type in types)
        {
            if (type.MessageFullName.Length == 0
                || type.UseCaseMarkCount != 1
                || type.FirstBareWithPrefix("use-case/") is not string useCase)
            {
                continue;
            }

            if (!grouped.TryGetValue(type.MessageFullName, out var group))
            {
                group = new List<MessageClaim>();
                grouped[type.MessageFullName] = group;
            }

            group.Add(new MessageClaim(type.FullName, useCase, type.MarkLocation()));
        }

        var messages = new List<MessageUseCase>();

        foreach (var pair in grouped)
        {
            var first = pair.Value[0];
            MessageClaim? second = null;

            foreach (var candidate in pair.Value)
            {
                if (!string.Equals(candidate.UseCase, first.UseCase, StringComparison.Ordinal))
                {
                    second = candidate;
                    break;
                }
            }

            if (second is null)
            {
                messages.Add(new MessageUseCase(pair.Key, first.UseCase));
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS5011,
                second.Location ?? first.Location ?? Location.None,
                pair.Key,
                first.Handler,
                second.Handler));
        }

        messages.Sort(static (left, right) => string.Compare(left.Message, right.Message, StringComparison.Ordinal));

        return messages;
    }

    /// <summary>One handler claiming a message for its use case.</summary>
    private sealed class MessageClaim
    {
        /// <summary>Initializes a new instance of the <see cref="MessageClaim"/> class.Creates a message claim.</summary>
        /// <param name="handler">The handler's full name.</param>
        /// <param name="useCase">The handler's use case.</param>
        /// <param name="location">The location of the handler's mark, or null when it reads nowhere.</param>
        public MessageClaim(string handler, string useCase, Location? location)
        {
            Handler = handler;
            UseCase = useCase;
            Location = location;
        }

        /// <summary>Gets the handler's full name.</summary>
        public string Handler { get; }

        /// <summary>Gets the handler's use case.</summary>
        public string UseCase { get; }

        /// <summary>Gets the location of the handler's mark, or null when it reads nowhere.</summary>
        public Location? Location { get; }
    }

    /// <summary>One message type with the use case its marked handler serves.</summary>
    private sealed class MessageUseCase
    {
        /// <summary>Initializes a new instance of the <see cref="MessageUseCase"/> class.Creates a message entry.</summary>
        /// <param name="message">The fully qualified message name.</param>
        /// <param name="useCase">The handler's use case.</param>
        public MessageUseCase(string message, string useCase)
        {
            Message = message;
            UseCase = useCase;
        }

        /// <summary>Gets the fully qualified message name.</summary>
        public string Message { get; }

        /// <summary>Gets the handler's use case.</summary>
        public string UseCase { get; }
    }

    /// <summary>
    /// Maps each operation name to its use case: the PascalCase use-case name of every use case
    /// an endpoint in this assembly carries in an implements mark. Use-case names are unique
    /// project-wide, so each operation name maps to one use case; the first endpoint in
    /// full-name order wins when two marks produce one name.
    /// </summary>
    /// <param name="types">The marked types in full-name order.</param>
    /// <returns>The operation entries in operation order.</returns>
    internal static List<OperationUseCase> OperationUseCasesOf(List<MarkedType> types)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var type in types)
        {
            if (type.Kind != CodeKind.Endpoint
                || type.FirstBareWithPrefix("use-case/") is not string useCase
                || OperationName(useCase) is not string operation)
            {
                continue;
            }

            if (!entries.ContainsKey(operation))
            {
                entries.Add(operation, useCase);
            }
        }

        var operations = new List<OperationUseCase>();

        foreach (var pair in entries)
        {
            operations.Add(new OperationUseCase(pair.Key, pair.Value));
        }

        operations.Sort(static (left, right) => string.Compare(left.Operation, right.Operation, StringComparison.Ordinal));

        return operations;
    }

    /// <summary>One operation name with the use case its marked endpoint serves.</summary>
    internal sealed class OperationUseCase
    {
        /// <summary>Initializes a new instance of the <see cref="OperationUseCase"/> class.Creates an operation entry.</summary>
        /// <param name="operation">The PascalCase use-case name.</param>
        /// <param name="useCase">The endpoint's use case.</param>
        public OperationUseCase(string operation, string useCase)
        {
            Operation = operation;
            UseCase = useCase;
        }

        /// <summary>Gets the PascalCase use-case name.</summary>
        public string Operation { get; }

        /// <summary>Gets the endpoint's use case.</summary>
        public string UseCase { get; }
    }

    /// <summary>Returns the generated assembly registry text for the marked types.</summary>
    /// <param name="types">The types collected so far, in discovery order.</param>
    /// <param name="grants">The access grants read from the record pages, by use-case identifier.</param>
    /// <param name="messages">The use cases whose message the registry maps, in record order.</param>
    /// <param name="operations">The use cases whose operation the registry maps, in record order.</param>
    /// <param name="domainEventTranslations">Each domain event with its translated module and integration events.</param>
    /// <returns>The assembly registry text.</returns>
    private static string RegistryText(
        List<MarkedType> types,
        Dictionary<string, string> grants,
        List<MessageUseCase> messages,
        List<OperationUseCase> operations,
        ImmutableArray<DomainEventTranslationFacts> domainEventTranslations)
    {
        var text = new StringBuilder();
        text.AppendLine("// <auto-generated/>");
        text.AppendLine("#nullable enable");
        text.AppendLine("// The assembly registry the analyzer package generates from the marks and the records.");
        text.AppendLine();
        text.AppendLine("namespace LiteSpec");
        text.AppendLine("{");
        text.AppendLine("    internal static class LiteSpecRegistry");
        text.AppendLine("    {");

        if (types.Count == 0)
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string[]> MarkedTypes = new System.Collections.Generic.Dictionary<string, string[]>();");
        }
        else
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string[]> MarkedTypes = new System.Collections.Generic.Dictionary<string, string[]>");
            text.AppendLine("        {");

            foreach (var type in types)
            {
                var ids = new StringBuilder();

                foreach (var id in type.BareMarkIds())
                {
                    if (ids.Length > 0)
                    {
                        ids.Append(", ");
                    }

                    ids.Append("\"" + Escape(id) + "\"");
                }

                text.AppendLine("            [\"" + Escape(type.FullName) + "\"] = new string[] { " + ids.ToString() + " },");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();

        var useCases = new List<string>();

        foreach (var type in types)
        {
            foreach (var id in type.BareMarkIds())
            {
                if (id.StartsWith("use-case/", StringComparison.Ordinal)
                    && grants.ContainsKey(id)
                    && !useCases.Contains(id))
                {
                    useCases.Add(id);
                }
            }
        }

        useCases.Sort(static (left, right) => string.Compare(left, right, StringComparison.Ordinal));

        if (useCases.Count == 0)
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> UseCaseGrants = new System.Collections.Generic.Dictionary<string, string>();");
        }
        else
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> UseCaseGrants = new System.Collections.Generic.Dictionary<string, string>");
            text.AppendLine("        {");

            foreach (var id in useCases)
            {
                text.AppendLine("            [\"" + Escape(id) + "\"] = \"" + Escape(grants[id]) + "\",");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();

        if (messages.Count == 0)
        {
            text.AppendLine("        private static readonly System.Collections.Generic.IReadOnlyDictionary<System.Type, string> MessageUseCases = new System.Collections.Generic.Dictionary<System.Type, string>();");
        }
        else
        {
            text.AppendLine("        private static readonly System.Collections.Generic.IReadOnlyDictionary<System.Type, string> MessageUseCases = new System.Collections.Generic.Dictionary<System.Type, string>");
            text.AppendLine("        {");

            foreach (var message in messages)
            {
                text.AppendLine("            [typeof(" + message.Message + ")] = \"" + Escape(message.UseCase) + "\",");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();
        text.AppendLine("        public static string? UseCaseOf(System.Type messageType) =>");
        text.AppendLine("            MessageUseCases.TryGetValue(messageType, out var useCase) ? useCase : null;");
        text.AppendLine();
        text.AppendLine("        public static string? GrantOf(System.Type messageType) =>");
        text.AppendLine("            UseCaseOf(messageType) is string useCase && UseCaseGrants.TryGetValue(useCase, out var grant) ? grant : null;");
        text.AppendLine();
        text.AppendLine("        public static string? UseCaseOfType(System.Type type)");
        text.AppendLine("        {");
        text.AppendLine("            string? name = type.FullName?.Replace('+', '.');");
        text.AppendLine();
        text.AppendLine("            if (name is not null && MarkedTypes.TryGetValue(name, out var ids))");
        text.AppendLine("            {");
        text.AppendLine("                foreach (string id in ids)");
        text.AppendLine("                {");
        text.AppendLine("                    if (id.StartsWith(\"use-case/\", System.StringComparison.Ordinal))");
        text.AppendLine("                    {");
        text.AppendLine("                        return id;");
        text.AppendLine("                    }");
        text.AppendLine("                }");
        text.AppendLine("            }");
        text.AppendLine();
        text.AppendLine("            return null;");
        text.AppendLine("        }");

        text.AppendLine();

        if (operations.Count == 0)
        {
            text.AppendLine("        private static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> OperationUseCases = new System.Collections.Generic.Dictionary<string, string>();");
        }
        else
        {
            text.AppendLine("        private static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> OperationUseCases = new System.Collections.Generic.Dictionary<string, string>");
            text.AppendLine("        {");

            foreach (var operation in operations)
            {
                text.AppendLine("            [\"" + Escape(operation.Operation) + "\"] = \"" + Escape(operation.UseCase) + "\",");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();
        text.AppendLine("        public static string? UseCaseOfOperation(string operationName) =>");
        text.AppendLine("            OperationUseCases.TryGetValue(operationName, out var useCase) ? useCase : null;");
        text.AppendLine();
        AppendDomainEventTranslations(text, domainEventTranslations);
        text.AppendLine("    }");
        text.AppendLine("}");

        return text.ToString();
    }

    /// <summary>Returns the compile-time operation and translation map for a host assembly.</summary>
    /// <param name="endpointOperations">The operation names and use cases of endpoints directly inside the host assembly.</param>
    /// <param name="recordOperations">The operation facts read from all use-case records in the project.</param>
    /// <param name="domainEventTranslations">Each domain event with its translated module and integration events.</param>
    /// <returns>The generated source text.</returns>
    internal static string HostOperationsText(
        List<OperationUseCase> endpointOperations,
        ImmutableArray<UseCaseOperationFacts> recordOperations,
        ImmutableArray<DomainEventTranslationFacts> domainEventTranslations)
    {
        var mergedUseCases = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var operation in endpointOperations)
        {
            if (!mergedUseCases.ContainsKey(operation.Operation))
            {
                mergedUseCases.Add(operation.Operation, operation.UseCase);
            }
        }

        foreach (var operation in recordOperations)
        {
            if (!mergedUseCases.ContainsKey(operation.Operation))
            {
                mergedUseCases.Add(operation.Operation, operation.UseCaseId);
            }
        }

        var orderedUseCases = new List<OperationUseCase>(mergedUseCases.Count);

        foreach (var pair in mergedUseCases)
        {
            orderedUseCases.Add(new OperationUseCase(pair.Key, pair.Value));
        }

        orderedUseCases.Sort(static (left, right) => string.Compare(left.Operation, right.Operation, StringComparison.Ordinal));

        var text = new StringBuilder();
        text.AppendLine("// <auto-generated/>");
        text.AppendLine("#nullable enable");
        text.AppendLine("// Compile-time operation metadata and domain-event translations generated from the records for this host.");
        text.AppendLine();
        text.AppendLine("namespace LiteSpec");
        text.AppendLine("{");
        text.AppendLine("    internal static class LiteSpecHostOperations");
        text.AppendLine("    {");
        text.AppendLine("        public readonly struct OperationRefusal");
        text.AppendLine("        {");
        text.AppendLine("            public OperationRefusal(string code, int status, string category)");
        text.AppendLine("            {");
        text.AppendLine("                Code = code;");
        text.AppendLine("                Status = status;");
        text.AppendLine("                Category = category;");
        text.AppendLine("            }");
        text.AppendLine();
        text.AppendLine("            public string Code { get; }");
        text.AppendLine("            public int Status { get; }");
        text.AppendLine("            public string Category { get; }");
        text.AppendLine("        }");
        text.AppendLine();

        if (orderedUseCases.Count == 0)
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> OperationUseCases = new System.Collections.Generic.Dictionary<string, string>();");
        }
        else
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> OperationUseCases = new System.Collections.Generic.Dictionary<string, string>");
            text.AppendLine("        {");

            foreach (var operation in orderedUseCases)
            {
                text.AppendLine("            [\"" + Escape(operation.Operation) + "\"] = \"" + Escape(operation.UseCase) + "\",");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();

        var withKinds = new List<UseCaseOperationFacts>();

        foreach (var operation in recordOperations)
        {
            if (operation.Kind.Length > 0)
            {
                withKinds.Add(operation);
            }
        }

        if (withKinds.Count == 0)
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> OperationKinds = new System.Collections.Generic.Dictionary<string, string>();");
        }
        else
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> OperationKinds = new System.Collections.Generic.Dictionary<string, string>");
            text.AppendLine("        {");

            foreach (var operation in withKinds)
            {
                text.AppendLine("            [\"" + Escape(operation.Operation) + "\"] = \"" + Escape(operation.Kind) + "\",");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();

        var withPermissions = new List<UseCaseOperationFacts>();

        foreach (var operation in recordOperations)
        {
            if (!operation.Permissions.IsEmpty)
            {
                withPermissions.Add(operation);
            }
        }

        if (withPermissions.Count == 0)
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string[]> OperationPermissions = new System.Collections.Generic.Dictionary<string, string[]>();");
        }
        else
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string[]> OperationPermissions = new System.Collections.Generic.Dictionary<string, string[]>");
            text.AppendLine("        {");

            foreach (var operation in withPermissions)
            {
                text.AppendLine("            [\"" + Escape(operation.Operation) + "\"] = new string[] { " + FormatStringArray(operation.Permissions) + " },");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();

        var withRefusals = new List<UseCaseOperationFacts>();

        foreach (var operation in recordOperations)
        {
            if (!operation.Refusals.IsEmpty)
            {
                withRefusals.Add(operation);
            }
        }

        if (withRefusals.Count == 0)
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, OperationRefusal[]> OperationRefusals = new System.Collections.Generic.Dictionary<string, OperationRefusal[]>();");
        }
        else
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, OperationRefusal[]> OperationRefusals = new System.Collections.Generic.Dictionary<string, OperationRefusal[]>");
            text.AppendLine("        {");

            foreach (var operation in withRefusals)
            {
                var items = new StringBuilder();

                foreach (var refusal in operation.Refusals)
                {
                    if (items.Length > 0)
                    {
                        items.Append(", ");
                    }

                    items.Append("new OperationRefusal(\"");
                    items.Append(Escape(refusal.Code));
                    items.Append("\", ");
                    items.Append(refusal.Status);
                    items.Append(", \"");
                    items.Append(Escape(refusal.Category));
                    items.Append("\")");
                }

                text.AppendLine("            [\"" + Escape(operation.Operation) + "\"] = new OperationRefusal[] { " + items.ToString() + " },");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();

        var withInvalidates = new List<UseCaseOperationFacts>();

        foreach (var operation in recordOperations)
        {
            if (!operation.Invalidates.IsEmpty)
            {
                withInvalidates.Add(operation);
            }
        }

        if (withInvalidates.Count == 0)
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string[]> OperationInvalidates = new System.Collections.Generic.Dictionary<string, string[]>();");
        }
        else
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string[]> OperationInvalidates = new System.Collections.Generic.Dictionary<string, string[]>");
            text.AppendLine("        {");

            foreach (var operation in withInvalidates)
            {
                text.AppendLine("            [\"" + Escape(operation.Operation) + "\"] = new string[] { " + FormatStringArray(operation.Invalidates) + " },");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();
        AppendDomainEventTranslations(text, domainEventTranslations);
        text.AppendLine();
        text.AppendLine("        public static string? UseCaseOfOperation(string operationName) =>");
        text.AppendLine("            OperationUseCases.TryGetValue(operationName, out var useCase) ? useCase : null;");
        text.AppendLine();
        text.AppendLine("        public static string? KindOfOperation(string operationName) =>");
        text.AppendLine("            OperationKinds.TryGetValue(operationName, out var kind) ? kind : null;");
        text.AppendLine();
        text.AppendLine("        public static string[] PermissionsOfOperation(string operationName) =>");
        text.AppendLine("            OperationPermissions.TryGetValue(operationName, out var permissions) ? permissions : System.Array.Empty<string>();");
        text.AppendLine();
        text.AppendLine("        public static OperationRefusal[] RefusalsOfOperation(string operationName) =>");
        text.AppendLine("            OperationRefusals.TryGetValue(operationName, out var refusals) ? refusals : System.Array.Empty<OperationRefusal>();");
        text.AppendLine();
        text.AppendLine("        public static string[] InvalidatesOfOperation(string operationName) =>");
        text.AppendLine("            OperationInvalidates.TryGetValue(operationName, out var queries) ? queries : System.Array.Empty<string>();");
        text.AppendLine("    }");
        text.AppendLine("}");

        return text.ToString();
    }

    /// <summary>Appends the <c>DomainEventTranslations</c> dictionary and lookup helper to a generated class body.</summary>
    /// <param name="text">The output buffer.</param>
    /// <param name="domainEventTranslations">The sorted domain-event translation facts.</param>
    private static void AppendDomainEventTranslations(
        StringBuilder text,
        ImmutableArray<DomainEventTranslationFacts> domainEventTranslations)
    {
        if (domainEventTranslations.IsEmpty)
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string[]> DomainEventTranslations = new System.Collections.Generic.Dictionary<string, string[]>();");
        }
        else
        {
            text.AppendLine("        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string[]> DomainEventTranslations = new System.Collections.Generic.Dictionary<string, string[]>");
            text.AppendLine("        {");

            foreach (var translation in domainEventTranslations)
            {
                text.AppendLine("            [\"" + Escape(translation.DomainEventId) + "\"] = new string[] { " + FormatStringArray(translation.ContractEventIds) + " },");
            }

            text.AppendLine("        };");
        }

        text.AppendLine();
        text.AppendLine("        public static string[] TranslationsOfDomainEvent(string domainEventId) =>");
        text.AppendLine("            DomainEventTranslations.TryGetValue(domainEventId, out var targets) ? targets : System.Array.Empty<string>();");
    }

    /// <summary>Formats an array of string values as comma-separated escaped C# string literals.</summary>
    /// <param name="values">The values to format.</param>
    /// <returns>The formatted literal list.</returns>
    private static string FormatStringArray(ImmutableArray<string> values)
    {
        var items = new StringBuilder();

        foreach (var value in values)
        {
            if (items.Length > 0)
            {
                items.Append(", ");
            }

            items.Append("\"" + Escape(value) + "\"");
        }

        return items.ToString();
    }
}
