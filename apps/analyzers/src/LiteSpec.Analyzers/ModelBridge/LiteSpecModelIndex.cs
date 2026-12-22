using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.ModelBridge;

/// <summary>
///     Per-compilation immutable index parsed once from an optional <c>litespec-model.json</c>
///     Roslyn <see cref="AdditionalText" />, providing zero-I/O lookups for use cases, audit reason
///     sources, cross-module dispatches, events, and reactions during symbol and operation callbacks.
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
        modules: ImmutableArray<string>.Empty,
        useCases: ImmutableArray<UseCaseEntry>.Empty,
        events: ImmutableArray<EventEntry>.Empty,
        reactions: ImmutableArray<ReactionEntry>.Empty);

    /// <summary>One use case entry from <c>litespec-model.json</c>.</summary>
    internal sealed class UseCaseEntry
    {
        /// <summary>Initializes a new instance of the <see cref="UseCaseEntry" /> class.</summary>
        /// <param name="id">The canonical use-case identifier.</param>
        /// <param name="module">The owning module slug.</param>
        /// <param name="messageType">The simple CLR command or query message type name.</param>
        /// <param name="auditReasonSource">The declared <c>audit.reasonSource</c> (<c>runtime</c> or <c>message.&lt;Property&gt;</c>), or null.</param>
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
        /// <param name="visibility">The declared event visibility (<c>domain</c>, <c>module</c>, or <c>integration</c>).</param>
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

    /// <summary>Initializes a new instance of the <see cref="LiteSpecModelIndex" /> class.</summary>
    /// <param name="isPresent">Whether a readable <c>litespec-model.json</c> file was loaded.</param>
    /// <param name="schemaVersion">The parsed schema version.</param>
    /// <param name="modules">The declared module slugs.</param>
    /// <param name="useCases">The declared use-case entries.</param>
    /// <param name="events">The declared event entries.</param>
    /// <param name="reactions">The declared reaction entries.</param>
    private LiteSpecModelIndex(
        bool isPresent,
        int schemaVersion,
        ImmutableArray<string> modules,
        ImmutableArray<UseCaseEntry> useCases,
        ImmutableArray<EventEntry> events,
        ImmutableArray<ReactionEntry> reactions)
    {
        IsPresent = isPresent;
        SchemaVersion = schemaVersion;
        Modules = modules;
        UseCases = useCases;
        Events = events;
        Reactions = reactions;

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
    }

    /// <summary>Gets a value indicating whether a readable <c>litespec-model.json</c> file was supplied.</summary>
    internal bool IsPresent { get; }

    /// <summary>Gets the model bridge schema version.</summary>
    internal int SchemaVersion { get; }

    /// <summary>Gets the declared module slugs.</summary>
    internal ImmutableArray<string> Modules { get; }

    /// <summary>Gets all declared use-case entries.</summary>
    internal ImmutableArray<UseCaseEntry> UseCases { get; }

    /// <summary>Gets all declared event entries.</summary>
    internal ImmutableArray<EventEntry> Events { get; }

    /// <summary>Gets all declared reaction entries.</summary>
    internal ImmutableArray<ReactionEntry> Reactions { get; }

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

                var id = ReadString(item, "id") ?? string.Empty;
                var visibility = ReadString(item, "visibility") ?? string.Empty;
                var clrType = ReadString(item, "clrType") ?? string.Empty;
                events.Add(new EventEntry(id, visibility, clrType));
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

                var id = ReadString(item, "id") ?? string.Empty;
                var triggerEventId = ReadString(item, "triggerEventId") ?? string.Empty;
                var expectedVisibility = ReadString(item, "expectedVisibility") ?? string.Empty;
                reactions.Add(new ReactionEntry(id, triggerEventId, expectedVisibility));
            }
        }

        return new LiteSpecModelIndex(
            isPresent: true,
            schemaVersion: schemaVersion,
            modules: modules.ToImmutable(),
            useCases: useCases.ToImmutable(),
            events: events.ToImmutable(),
            reactions: reactions.ToImmutable());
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
