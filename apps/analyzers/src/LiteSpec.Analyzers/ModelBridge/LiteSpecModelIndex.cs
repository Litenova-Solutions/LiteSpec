using System;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.ModelBridge;

/// <summary>
///     Per-compilation immutable index parsed once from <c>litespec-model.json</c>
///     (Bridge v1 or Bridge v2) Roslyn <see cref="AdditionalText" />, providing zero-I/O
///     lookups for use cases, events, reactions, generated types, sanctioned partials,
///     custom handlers, endpoints, cross-module readers, reader registrations, and the
///     <c>recordsHash</c> freshness stamp.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
internal sealed class LiteSpecModelIndex
{
    /// <summary>The canonical AdditionalFile file name carrying the synced model bridge.</summary>
    internal const string FileName = "litespec-model.json";

    /// <summary>Per-SourceText parse cache shared across analyzers within a compilation so the bridge JSON is parsed once.</summary>
    private static readonly ConditionalWeakTable<SourceText, LiteSpecModelIndex> SourceTextCache = new();

    /// <summary>Gets an empty model index used when no <c>litespec-model.json</c> AdditionalFile is supplied.</summary>
    internal static LiteSpecModelIndex Empty { get; } = new(
        isPresent: false,
        schemaVersion: 0,
        toolVersion: string.Empty,
        recordsHash: string.Empty,
        modules: ImmutableArray<string>.Empty,
        useCases: ImmutableArray<UseCaseEntry>.Empty,
        events: ImmutableArray<EventEntry>.Empty,
        reactions: ImmutableArray<ReactionEntry>.Empty,
        generatedTypes: ImmutableArray<GeneratedTypeEntry>.Empty,
        sanctionedPartials: ImmutableArray<SanctionedPartialEntry>.Empty,
        customHandlers: ImmutableArray<CustomHandlerEntry>.Empty,
        endpoints: ImmutableArray<EndpointEntry>.Empty,
        crossModuleReaders: ImmutableArray<CrossModuleReaderEntry>.Empty,
        readerRegistrations: ImmutableArray<ReaderRegistrationEntry>.Empty);

    /// <summary>One use case entry from <c>litespec-model.json</c>.</summary>
    internal sealed class UseCaseEntry
    {
        /// <summary>Initializes a new instance of the <see cref="UseCaseEntry" /> class.</summary>
        /// <param name="id">The canonical use-case identifier.</param>
        /// <param name="module">The owning module slug.</param>
        /// <param name="messageType">The simple CLR command or query message type name.</param>
        /// <param name="auditReasonSource">The declared <c>audit.reasonSource</c>, or null.</param>
        /// <param name="crossModuleDispatches">The declared cross-module command message types dispatched by this use case.</param>
        public UseCaseEntry(
            string id,
            string module,
            string messageType,
            string? auditReasonSource,
            ImmutableArray<string> crossModuleDispatches)
        {
            Id = id;
            Module = module;
            MessageType = messageType;
            AuditReasonSource = auditReasonSource;
            CrossModuleDispatches = crossModuleDispatches;
        }

        /// <summary>Gets the canonical use-case identifier.</summary>
        public string Id { get; }

        /// <summary>Gets the owning module slug.</summary>
        public string Module { get; }

        /// <summary>Gets the simple CLR message type name.</summary>
        public string MessageType { get; }

        /// <summary>Gets the declared <c>audit.reasonSource</c>, or null.</summary>
        public string? AuditReasonSource { get; }

        /// <summary>Gets the declared cross-module dispatches.</summary>
        public ImmutableArray<string> CrossModuleDispatches { get; }
    }

    /// <summary>One event entry from <c>litespec-model.json</c>.</summary>
    internal sealed class EventEntry
    {
        /// <summary>Initializes a new instance of the <see cref="EventEntry" /> class.</summary>
        /// <param name="id">The canonical event identifier.</param>
        /// <param name="visibility">The declared event visibility.</param>
        /// <param name="clrType">The simple CLR event type name.</param>
        public EventEntry(string id, string visibility, string clrType)
        {
            Id = id;
            Visibility = visibility;
            ClrType = clrType;
        }

        /// <summary>Gets the canonical event identifier.</summary>
        public string Id { get; }

        /// <summary>Gets the declared event visibility.</summary>
        public string Visibility { get; }

        /// <summary>Gets the simple CLR event type name.</summary>
        public string ClrType { get; }
    }

    /// <summary>One reaction entry from <c>litespec-model.json</c>.</summary>
    internal sealed class ReactionEntry
    {
        /// <summary>Initializes a new instance of the <see cref="ReactionEntry" /> class.</summary>
        /// <param name="id">The canonical reaction identifier.</param>
        /// <param name="triggerEventId">The event identifier that triggers the reaction.</param>
        /// <param name="expectedVisibility">The expected visibility of the trigger event.</param>
        public ReactionEntry(string id, string triggerEventId, string expectedVisibility)
        {
            Id = id;
            TriggerEventId = triggerEventId;
            ExpectedVisibility = expectedVisibility;
        }

        /// <summary>Gets the canonical reaction identifier.</summary>
        public string Id { get; }

        /// <summary>Gets the trigger event identifier.</summary>
        public string TriggerEventId { get; }

        /// <summary>Gets the expected visibility of the trigger event.</summary>
        public string ExpectedVisibility { get; }
    }

    /// <summary>One generated type entry from Bridge v2.</summary>
    internal sealed class GeneratedTypeEntry
    {
        /// <summary>Initializes a new instance of the <see cref="GeneratedTypeEntry" /> class.</summary>
        /// <param name="typeName">The simple CLR type name generated by sync.</param>
        /// <param name="kind">The sync target kind.</param>
        /// <param name="recordId">The record identifier driving generation.</param>
        /// <param name="module">The owning module slug.</param>
        public GeneratedTypeEntry(string typeName, string kind, string recordId, string module)
        {
            TypeName = typeName;
            Kind = kind;
            RecordId = recordId;
            Module = module;
        }

        /// <summary>Gets the generated simple CLR type name.</summary>
        public string TypeName { get; }

        /// <summary>Gets the sync target kind.</summary>
        public string Kind { get; }

        /// <summary>Gets the driving record identifier.</summary>
        public string RecordId { get; }

        /// <summary>Gets the owning module slug.</summary>
        public string Module { get; }
    }

    /// <summary>One sanctioned partial slot entry from Bridge v2.</summary>
    internal sealed class SanctionedPartialEntry
    {
        /// <summary>Initializes a new instance of the <see cref="SanctionedPartialEntry" /> class.</summary>
        /// <param name="typeName">The simple CLR type name of the sanctioned partial.</param>
        /// <param name="kind">The slot kind (<c>aggregate</c> or <c>module-entry</c>).</param>
        /// <param name="recordId">The driving record identifier.</param>
        public SanctionedPartialEntry(string typeName, string kind, string recordId)
        {
            TypeName = typeName;
            Kind = kind;
            RecordId = recordId;
        }

        /// <summary>Gets the sanctioned partial simple CLR type name.</summary>
        public string TypeName { get; }

        /// <summary>Gets the slot kind.</summary>
        public string Kind { get; }

        /// <summary>Gets the driving record identifier.</summary>
        public string RecordId { get; }
    }

    /// <summary>One declared custom-handler entry from Bridge v2.</summary>
    internal sealed class CustomHandlerEntry
    {
        /// <summary>Initializes a new instance of the <see cref="CustomHandlerEntry" /> class.</summary>
        /// <param name="useCaseId">The use-case record identifier.</param>
        /// <param name="module">The owning module slug.</param>
        /// <param name="handlerType">The simple CLR handler type name.</param>
        /// <param name="reason">The closed <c>customHandlerReason</c>, or null.</param>
        public CustomHandlerEntry(string useCaseId, string module, string handlerType, string? reason)
        {
            UseCaseId = useCaseId;
            Module = module;
            HandlerType = handlerType;
            Reason = reason;
        }

        /// <summary>Gets the use-case record identifier.</summary>
        public string UseCaseId { get; }

        /// <summary>Gets the owning module slug.</summary>
        public string Module { get; }

        /// <summary>Gets the simple CLR handler type name.</summary>
        public string HandlerType { get; }

        /// <summary>Gets the declared closed <c>customHandlerReason</c>, or null.</summary>
        public string? Reason { get; }
    }

    /// <summary>One declared HTTP endpoint entry from Bridge v2.</summary>
    internal sealed class EndpointEntry
    {
        /// <summary>Initializes a new instance of the <see cref="EndpointEntry" /> class.</summary>
        /// <param name="useCaseId">The use-case record identifier.</param>
        /// <param name="module">The owning module slug.</param>
        /// <param name="method">The uppercase HTTP verb.</param>
        /// <param name="route">The declared HTTP route template.</param>
        /// <param name="endpointType">The generated endpoint simple CLR type name.</param>
        public EndpointEntry(string useCaseId, string module, string method, string route, string endpointType)
        {
            UseCaseId = useCaseId;
            Module = module;
            Method = method;
            Route = route;
            EndpointType = endpointType;
        }

        /// <summary>Gets the use-case record identifier.</summary>
        public string UseCaseId { get; }

        /// <summary>Gets the owning module slug.</summary>
        public string Module { get; }

        /// <summary>Gets the uppercase HTTP verb.</summary>
        public string Method { get; }

        /// <summary>Gets the declared HTTP route template.</summary>
        public string Route { get; }

        /// <summary>Gets the generated endpoint simple CLR type name.</summary>
        public string EndpointType { get; }
    }

    /// <summary>One owner-side cross-module reader entry from Bridge v2.</summary>
    internal sealed class CrossModuleReaderEntry
    {
        /// <summary>Initializes a new instance of the <see cref="CrossModuleReaderEntry" /> class.</summary>
        /// <param name="readModelId">The read-model record identifier.</param>
        /// <param name="ownerModule">The owning module slug.</param>
        /// <param name="interfaceType">The public reader interface simple name.</param>
        /// <param name="implementationType">The generated implementation class simple name.</param>
        public CrossModuleReaderEntry(string readModelId, string ownerModule, string interfaceType, string implementationType)
        {
            ReadModelId = readModelId;
            OwnerModule = ownerModule;
            InterfaceType = interfaceType;
            ImplementationType = implementationType;
        }

        /// <summary>Gets the read-model record identifier.</summary>
        public string ReadModelId { get; }

        /// <summary>Gets the owning module slug.</summary>
        public string OwnerModule { get; }

        /// <summary>Gets the public reader interface simple name.</summary>
        public string InterfaceType { get; }

        /// <summary>Gets the generated reader implementation simple name.</summary>
        public string ImplementationType { get; }
    }

    /// <summary>One required reader DI registration entry from Bridge v2.</summary>
    internal sealed class ReaderRegistrationEntry
    {
        /// <summary>Initializes a new instance of the <see cref="ReaderRegistrationEntry" /> class.</summary>
        /// <param name="module">The owning module slug.</param>
        /// <param name="interfaceType">The public reader interface simple name.</param>
        /// <param name="implementationType">The generated reader implementation simple name.</param>
        public ReaderRegistrationEntry(string module, string interfaceType, string implementationType)
        {
            Module = module;
            InterfaceType = interfaceType;
            ImplementationType = implementationType;
        }

        /// <summary>Gets the owning module slug.</summary>
        public string Module { get; }

        /// <summary>Gets the public reader interface simple name.</summary>
        public string InterfaceType { get; }

        /// <summary>Gets the generated reader implementation simple name.</summary>
        public string ImplementationType { get; }
    }

    /// <summary>Initializes a new instance of the <see cref="LiteSpecModelIndex" /> class.</summary>
    /// <param name="isPresent">Whether a readable bridge file was present.</param>
    /// <param name="schemaVersion">The model bridge schema version.</param>
    /// <param name="toolVersion">The LiteSpec tool version that wrote the bridge.</param>
    /// <param name="recordsHash">The SHA-256 digest of consumer YAML records.</param>
    /// <param name="modules">The declared module slugs.</param>
    /// <param name="useCases">The declared use-case entries.</param>
    /// <param name="events">The declared event entries.</param>
    /// <param name="reactions">The declared reaction entries.</param>
    /// <param name="generatedTypes">The declared generated-type entries.</param>
    /// <param name="sanctionedPartials">The declared sanctioned partial companion entries.</param>
    /// <param name="customHandlers">The declared custom-handler entries.</param>
    /// <param name="endpoints">The declared HTTP endpoint entries.</param>
    /// <param name="crossModuleReaders">The owner-side cross-module reader entries.</param>
    /// <param name="readerRegistrations">The required reader DI registration entries.</param>
    private LiteSpecModelIndex(
        bool isPresent,
        int schemaVersion,
        string toolVersion,
        string recordsHash,
        ImmutableArray<string> modules,
        ImmutableArray<UseCaseEntry> useCases,
        ImmutableArray<EventEntry> events,
        ImmutableArray<ReactionEntry> reactions,
        ImmutableArray<GeneratedTypeEntry> generatedTypes,
        ImmutableArray<SanctionedPartialEntry> sanctionedPartials,
        ImmutableArray<CustomHandlerEntry> customHandlers,
        ImmutableArray<EndpointEntry> endpoints,
        ImmutableArray<CrossModuleReaderEntry> crossModuleReaders,
        ImmutableArray<ReaderRegistrationEntry> readerRegistrations)
    {
        IsPresent = isPresent;
        SchemaVersion = schemaVersion;
        ToolVersion = toolVersion;
        RecordsHash = recordsHash;
        Modules = modules;
        UseCases = useCases;
        Events = events;
        Reactions = reactions;
        GeneratedTypes = generatedTypes;
        SanctionedPartials = sanctionedPartials;
        CustomHandlers = customHandlers;
        Endpoints = endpoints;
        CrossModuleReaders = crossModuleReaders;
        ReaderRegistrations = readerRegistrations;

        var useCasesById = ImmutableDictionary.CreateBuilder<string, UseCaseEntry>(StringComparer.Ordinal);
        var useCasesByMessage = ImmutableDictionary.CreateBuilder<string, UseCaseEntry>(StringComparer.Ordinal);
        foreach (var entry in useCases)
        {
            if (entry.Id.Length > 0 && !useCasesById.ContainsKey(entry.Id))
            {
                useCasesById.Add(entry.Id, entry);
            }

            if (entry.MessageType.Length > 0 && !useCasesByMessage.ContainsKey(entry.MessageType))
            {
                useCasesByMessage.Add(entry.MessageType, entry);
            }
        }

        UseCasesById = useCasesById.ToImmutable();
        UseCasesByMessageType = useCasesByMessage.ToImmutable();

        var eventsById = ImmutableDictionary.CreateBuilder<string, EventEntry>(StringComparer.Ordinal);
        var eventsByClr = ImmutableDictionary.CreateBuilder<string, EventEntry>(StringComparer.Ordinal);
        foreach (var entry in events)
        {
            if (entry.Id.Length > 0 && !eventsById.ContainsKey(entry.Id))
            {
                eventsById.Add(entry.Id, entry);
            }

            if (entry.ClrType.Length > 0 && !eventsByClr.ContainsKey(entry.ClrType))
            {
                eventsByClr.Add(entry.ClrType, entry);
            }
        }

        EventsById = eventsById.ToImmutable();
        EventsByClrType = eventsByClr.ToImmutable();

        var reactionsById = ImmutableDictionary.CreateBuilder<string, ReactionEntry>(StringComparer.Ordinal);
        foreach (var entry in reactions)
        {
            if (entry.Id.Length > 0 && !reactionsById.ContainsKey(entry.Id))
            {
                reactionsById.Add(entry.Id, entry);
            }
        }

        ReactionsById = reactionsById.ToImmutable();

        var generatedByType = ImmutableDictionary.CreateBuilder<string, GeneratedTypeEntry>(StringComparer.Ordinal);
        foreach (var entry in generatedTypes)
        {
            if (entry.TypeName.Length > 0 && !generatedByType.ContainsKey(entry.TypeName))
            {
                generatedByType.Add(entry.TypeName, entry);
            }
        }

        GeneratedTypesByName = generatedByType.ToImmutable();

        var customByHandler = ImmutableDictionary.CreateBuilder<string, CustomHandlerEntry>(StringComparer.Ordinal);
        foreach (var entry in customHandlers)
        {
            if (entry.HandlerType.Length > 0 && !customByHandler.ContainsKey(entry.HandlerType))
            {
                customByHandler.Add(entry.HandlerType, entry);
            }
        }

        CustomHandlersByType = customByHandler.ToImmutable();

        var readersByInterface = ImmutableDictionary.CreateBuilder<string, CrossModuleReaderEntry>(StringComparer.Ordinal);
        foreach (var entry in crossModuleReaders)
        {
            if (entry.InterfaceType.Length > 0 && !readersByInterface.ContainsKey(entry.InterfaceType))
            {
                readersByInterface.Add(entry.InterfaceType, entry);
            }
        }

        CrossModuleReadersByInterface = readersByInterface.ToImmutable();
    }

    /// <summary>Gets a value indicating whether a readable <c>litespec-model.json</c> file was supplied.</summary>
    internal bool IsPresent { get; }

    /// <summary>Gets the model bridge schema version.</summary>
    internal int SchemaVersion { get; }

    /// <summary>Gets the LiteSpec tool version that wrote the bridge.</summary>
    internal string ToolVersion { get; }

    /// <summary>Gets the SHA-256 digest of consumer YAML records recorded when the bridge was written.</summary>
    internal string RecordsHash { get; }

    /// <summary>Gets the declared module slugs.</summary>
    internal ImmutableArray<string> Modules { get; }

    /// <summary>Gets all declared use-case entries.</summary>
    internal ImmutableArray<UseCaseEntry> UseCases { get; }

    /// <summary>Gets all declared event entries.</summary>
    internal ImmutableArray<EventEntry> Events { get; }

    /// <summary>Gets all declared reaction entries.</summary>
    internal ImmutableArray<ReactionEntry> Reactions { get; }

    /// <summary>Gets all declared generated type entries (Bridge v2).</summary>
    internal ImmutableArray<GeneratedTypeEntry> GeneratedTypes { get; }

    /// <summary>Gets all declared sanctioned partial slot entries (Bridge v2).</summary>
    internal ImmutableArray<SanctionedPartialEntry> SanctionedPartials { get; }

    /// <summary>Gets all declared custom-handler entries (Bridge v2).</summary>
    internal ImmutableArray<CustomHandlerEntry> CustomHandlers { get; }

    /// <summary>Gets all declared HTTP endpoint entries (Bridge v2).</summary>
    internal ImmutableArray<EndpointEntry> Endpoints { get; }

    /// <summary>Gets all owner-side cross-module reader entries (Bridge v2).</summary>
    internal ImmutableArray<CrossModuleReaderEntry> CrossModuleReaders { get; }

    /// <summary>Gets all required reader DI registration entries (Bridge v2).</summary>
    internal ImmutableArray<ReaderRegistrationEntry> ReaderRegistrations { get; }

    /// <summary>Gets use cases keyed by canonical identifier.</summary>
    internal ImmutableDictionary<string, UseCaseEntry> UseCasesById { get; }

    /// <summary>Gets use cases keyed by simple CLR message type name.</summary>
    internal ImmutableDictionary<string, UseCaseEntry> UseCasesByMessageType { get; }

    /// <summary>Gets events keyed by canonical identifier.</summary>
    internal ImmutableDictionary<string, EventEntry> EventsById { get; }

    /// <summary>Gets events keyed by simple CLR type name.</summary>
    internal ImmutableDictionary<string, EventEntry> EventsByClrType { get; }

    /// <summary>Gets reactions keyed by canonical identifier.</summary>
    internal ImmutableDictionary<string, ReactionEntry> ReactionsById { get; }

    /// <summary>Gets generated types keyed by simple CLR type name.</summary>
    internal ImmutableDictionary<string, GeneratedTypeEntry> GeneratedTypesByName { get; }

    /// <summary>Gets custom handlers keyed by simple CLR handler type name.</summary>
    internal ImmutableDictionary<string, CustomHandlerEntry> CustomHandlersByType { get; }

    /// <summary>Gets owner-side cross-module readers keyed by interface simple name.</summary>
    internal ImmutableDictionary<string, CrossModuleReaderEntry> CrossModuleReadersByInterface { get; }

    /// <summary>Loads the model index from compilation <see cref="AdditionalText" /> files once at compilation start.</summary>
    /// <param name="additionalFiles">The compilation additional files.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The parsed index, or <see cref="Empty" /> when no readable <c>litespec-model.json</c> file exists.</returns>
    internal static LiteSpecModelIndex Load(ImmutableArray<AdditionalText> additionalFiles, CancellationToken cancellationToken)
    {
        if (additionalFiles.IsDefaultOrEmpty)
        {
            return Empty;
        }

        foreach (var file in additionalFiles)
        {
            if (file is null || string.IsNullOrEmpty(file.Path))
            {
                continue;
            }

            if (!string.Equals(Path.GetFileName(file.Path), FileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var sourceText = file.GetText(cancellationToken);
            if (sourceText is null)
            {
                return Empty;
            }

            return SourceTextCache.GetValue(sourceText, static text =>
            {
                var content = text.ToString();
                return string.IsNullOrWhiteSpace(content) ? Empty : Parse(content);
            });
        }

        return Empty;
    }

    /// <summary>Computes the deterministic SHA-256 digest over YAML record <see cref="AdditionalText" /> files matching <c>ModelBridgeRenderer.ComputeRecordsHash</c>.</summary>
    /// <param name="records">The ordered (relativePath, content) pairs for <c>.litespec/**/*.yaml</c>.</param>
    /// <returns>Lowercase hex SHA-256 digest.</returns>
    internal static string ComputeRecordsHash(ImmutableArray<(string RelativePath, string Content)> records)
    {
        using var sha = SHA256.Create();
        using var stream = new MemoryStream();
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        foreach (var entry in records)
        {
            var rel = utf8.GetBytes(entry.RelativePath + "\n");
            stream.Write(rel, 0, rel.Length);
            var normalized = entry.Content.Replace("\r\n", "\n");
            var body = utf8.GetBytes(normalized);
            stream.Write(body, 0, body.Length);
            stream.WriteByte(0);
        }

        var digest = sha.ComputeHash(stream.ToArray());
        var sb = new StringBuilder(digest.Length * 2);
        for (var i = 0; i < digest.Length; i++)
        {
            sb.Append(digest[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    /// <summary>Parses a <c>litespec-model.json</c> payload into an immutable <see cref="LiteSpecModelIndex" />.</summary>
    /// <param name="json">The raw JSON content.</param>
    /// <returns>The parsed index, or <see cref="Empty" /> when the payload cannot be parsed as a JSON object.</returns>
    internal static LiteSpecModelIndex Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        JsonText root;
        try
        {
            root = JsonText.Parse(json);
        }
        catch (JsonTextException)
        {
            return Empty;
        }

        if (root.Kind != JsonKind.Object)
        {
            return Empty;
        }

        var schemaVersion = 1;
        if (root.TryGetProperty("schemaVersion", out var versionNode)
            && versionNode.GetNumber() is { } versionText
            && int.TryParse(versionText, out var parsedVersion))
        {
            schemaVersion = parsedVersion;
        }

        var toolVersion = ReadString(root, "toolVersion") ?? string.Empty;
        var recordsHash = ReadString(root, "recordsHash") ?? string.Empty;

        var modules = ImmutableArray.CreateBuilder<string>();
        if (root.TryGetProperty("modules", out var modulesNode) && modulesNode.Kind == JsonKind.Array)
        {
            foreach (var item in modulesNode.Items)
            {
                if (item.GetString() is { Length: > 0 } mod)
                {
                    modules.Add(mod);
                }
            }
        }

        var useCases = ImmutableArray.CreateBuilder<UseCaseEntry>();
        if (root.TryGetProperty("useCases", out var useCasesNode) && useCasesNode.Kind == JsonKind.Array)
        {
            foreach (var item in useCasesNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                var id = ReadString(item, "id") ?? string.Empty;
                var module = ReadString(item, "module") ?? string.Empty;
                var messageType = ReadString(item, "messageType") ?? string.Empty;
                var auditReasonSource = ReadString(item, "auditReasonSource");
                var dispatches = ImmutableArray.CreateBuilder<string>();
                if (item.TryGetProperty("crossModuleDispatches", out var dispatchNode) && dispatchNode.Kind == JsonKind.Array)
                {
                    foreach (var d in dispatchNode.Items)
                    {
                        if (d.GetString() is { Length: > 0 } target)
                        {
                            dispatches.Add(target);
                        }
                    }
                }

                useCases.Add(new UseCaseEntry(id, module, messageType, auditReasonSource, dispatches.ToImmutable()));
            }
        }

        var events = ImmutableArray.CreateBuilder<EventEntry>();
        if (root.TryGetProperty("events", out var eventsNode) && eventsNode.Kind == JsonKind.Array)
        {
            foreach (var item in eventsNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                events.Add(new EventEntry(
                    ReadString(item, "id") ?? string.Empty,
                    ReadString(item, "visibility") ?? string.Empty,
                    ReadString(item, "clrType") ?? string.Empty));
            }
        }

        var reactions = ImmutableArray.CreateBuilder<ReactionEntry>();
        if (root.TryGetProperty("reactions", out var reactionsNode) && reactionsNode.Kind == JsonKind.Array)
        {
            foreach (var item in reactionsNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                reactions.Add(new ReactionEntry(
                    ReadString(item, "id") ?? string.Empty,
                    ReadString(item, "triggerEventId") ?? string.Empty,
                    ReadString(item, "expectedVisibility") ?? string.Empty));
            }
        }

        var generatedTypes = ImmutableArray.CreateBuilder<GeneratedTypeEntry>();
        if (root.TryGetProperty("generatedTypes", out var genNode) && genNode.Kind == JsonKind.Array)
        {
            foreach (var item in genNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                generatedTypes.Add(new GeneratedTypeEntry(
                    ReadString(item, "typeName") ?? string.Empty,
                    ReadString(item, "kind") ?? string.Empty,
                    ReadString(item, "recordId") ?? string.Empty,
                    ReadString(item, "module") ?? string.Empty));
            }
        }

        var sanctionedPartials = ImmutableArray.CreateBuilder<SanctionedPartialEntry>();
        if (root.TryGetProperty("sanctionedPartials", out var partialNode) && partialNode.Kind == JsonKind.Array)
        {
            foreach (var item in partialNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                sanctionedPartials.Add(new SanctionedPartialEntry(
                    ReadString(item, "typeName") ?? string.Empty,
                    ReadString(item, "kind") ?? string.Empty,
                    ReadString(item, "recordId") ?? string.Empty));
            }
        }

        var customHandlers = ImmutableArray.CreateBuilder<CustomHandlerEntry>();
        if (root.TryGetProperty("customHandlers", out var customNode) && customNode.Kind == JsonKind.Array)
        {
            foreach (var item in customNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                customHandlers.Add(new CustomHandlerEntry(
                    ReadString(item, "useCaseId") ?? string.Empty,
                    ReadString(item, "module") ?? string.Empty,
                    ReadString(item, "handlerType") ?? string.Empty,
                    ReadString(item, "customHandlerReason")));
            }
        }

        var endpoints = ImmutableArray.CreateBuilder<EndpointEntry>();
        if (root.TryGetProperty("endpoints", out var endpointNode) && endpointNode.Kind == JsonKind.Array)
        {
            foreach (var item in endpointNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                endpoints.Add(new EndpointEntry(
                    ReadString(item, "useCaseId") ?? string.Empty,
                    ReadString(item, "module") ?? string.Empty,
                    ReadString(item, "method") ?? string.Empty,
                    ReadString(item, "route") ?? string.Empty,
                    ReadString(item, "endpointType") ?? string.Empty));
            }
        }

        var crossModuleReaders = ImmutableArray.CreateBuilder<CrossModuleReaderEntry>();
        if (root.TryGetProperty("crossModuleReaders", out var readerNode) && readerNode.Kind == JsonKind.Array)
        {
            foreach (var item in readerNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                crossModuleReaders.Add(new CrossModuleReaderEntry(
                    ReadString(item, "readModelId") ?? string.Empty,
                    ReadString(item, "ownerModule") ?? string.Empty,
                    ReadString(item, "interfaceType") ?? string.Empty,
                    ReadString(item, "implementationType") ?? string.Empty));
            }
        }

        var readerRegistrations = ImmutableArray.CreateBuilder<ReaderRegistrationEntry>();
        if (root.TryGetProperty("readerRegistrations", out var regNode) && regNode.Kind == JsonKind.Array)
        {
            foreach (var item in regNode.Items)
            {
                if (item.Kind != JsonKind.Object)
                {
                    continue;
                }

                readerRegistrations.Add(new ReaderRegistrationEntry(
                    ReadString(item, "module") ?? string.Empty,
                    ReadString(item, "interfaceType") ?? string.Empty,
                    ReadString(item, "implementationType") ?? string.Empty));
            }
        }

        return new LiteSpecModelIndex(
            isPresent: true,
            schemaVersion: schemaVersion,
            toolVersion: toolVersion,
            recordsHash: recordsHash,
            modules: modules.ToImmutable(),
            useCases: useCases.ToImmutable(),
            events: events.ToImmutable(),
            reactions: reactions.ToImmutable(),
            generatedTypes: generatedTypes.ToImmutable(),
            sanctionedPartials: sanctionedPartials.ToImmutable(),
            customHandlers: customHandlers.ToImmutable(),
            endpoints: endpoints.ToImmutable(),
            crossModuleReaders: crossModuleReaders.ToImmutable(),
            readerRegistrations: readerRegistrations.ToImmutable());
    }

    /// <summary>Returns true when the given message type declares <c>audit.reasonSource: runtime</c> in the model bridge.</summary>
    /// <param name="messageTypeName">The simple CLR message type name.</param>
    /// <returns>True when the use case declares runtime audit reason sourcing.</returns>
    internal bool IsRuntimeAuditReason(string? messageTypeName) =>
        messageTypeName is { Length: > 0 }
        && UseCasesByMessageType.TryGetValue(messageTypeName, out var entry)
        && string.Equals(entry.AuditReasonSource, "runtime", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads an optional string property from a JSON object.</summary>
    /// <param name="obj">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value when present and non-empty; otherwise null.</returns>
    private static string? ReadString(JsonText obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.GetString() is { Length: > 0 } text ? text : null;
}
