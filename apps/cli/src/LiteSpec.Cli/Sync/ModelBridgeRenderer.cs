using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the deterministic <c>.litespec/generated/litespec-model.json</c> Roslyn
///     <c>AdditionalFiles</c> bridge consumed by <c>LiteSpec.Analyzers</c> during
///     <c>dotnet build</c> and <c>fuse check</c>.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
internal static class ModelBridgeRenderer
{
    /// <summary>The consumer-relative path where the model bridge JSON file is written.</summary>
    internal const string RelativePath = ".litespec/generated/litespec-model.json";

    /// <summary>UTF-8 encoding without byte order mark.</summary>
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Builds the <see cref="SyncPlan.SyncedFile" /> for <c>.litespec/generated/litespec-model.json</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered model bridge synced file.</returns>
    internal static SyncPlan.SyncedFile BuildFile(ProjectModel model)
    {
        var path = Path.Combine(model.Config.Root, ".litespec", "generated", "litespec-model.json");
        return new SyncPlan.SyncedFile(path, RenderJson(model));
    }

    /// <summary>Writes <c>.litespec/generated/litespec-model.json</c> when its content changed and <c>.litespec/</c> exists.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>True when the file was written or updated; otherwise false.</returns>
    internal static bool WriteIfChanged(ProjectModel model)
    {
        if (!Directory.Exists(Path.Combine(model.Config.Root, ".litespec")))
        {
            return false;
        }

        var file = BuildFile(model);
        if (File.Exists(file.AbsolutePath) && File.ReadAllText(file.AbsolutePath, Utf8NoBom) == file.Content)
        {
            return false;
        }

        if (Path.GetDirectoryName(file.AbsolutePath) is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(file.AbsolutePath, file.Content, Utf8NoBom);
        return true;
    }

    /// <summary>Renders the deterministic sorted JSON content for <c>litespec-model.json</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The UTF-8 JSON document with sorted collections and trailing newline.</returns>
    internal static string RenderJson(ProjectModel model)
    {
        var modules = model.Records
            .Where(record => record.Type == RecordTypes.Module && !record.Derived)
            .Select(record => Identifiers.TrySplit(record.Id, out _, out _, out var name) && name.Length > 0 ? name : record.Module ?? record.Id)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        var useCases = model.Records
            .Where(record => record.Type == RecordTypes.UseCase && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .Select(record => BuildUseCaseEntry(record, model))
            .ToList();

        var events = model.Records
            .Where(record => !record.Derived && record.Type is RecordTypes.DomainEvent or RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .Select(BuildEventEntry)
            .ToList();

        var reactions = model.Records
            .Where(record => record.Type == RecordTypes.Reaction && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .SelectMany(record => BuildReactionEntries(record, model))
            .ToList();

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 1);

            writer.WritePropertyName("modules");
            writer.WriteStartArray();
            foreach (var module in modules)
            {
                writer.WriteStringValue(module);
            }

            writer.WriteEndArray();

            writer.WritePropertyName("useCases");
            writer.WriteStartArray();
            foreach (var uc in useCases)
            {
                writer.WriteStartObject();
                writer.WriteString("id", uc.Id);
                writer.WriteString("module", uc.Module);
                writer.WriteString("messageType", uc.MessageType);
                if (uc.AuditReasonSource is { Length: > 0 })
                {
                    writer.WriteString("auditReasonSource", uc.AuditReasonSource);
                }
                else
                {
                    writer.WriteNull("auditReasonSource");
                }

                writer.WritePropertyName("crossModuleDispatches");
                writer.WriteStartArray();
                foreach (var dispatch in uc.CrossModuleDispatches)
                {
                    writer.WriteStringValue(dispatch);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("events");
            writer.WriteStartArray();
            foreach (var ev in events)
            {
                writer.WriteStartObject();
                writer.WriteString("id", ev.Id);
                writer.WriteString("visibility", ev.Visibility);
                writer.WriteString("clrType", ev.ClrType);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("reactions");
            writer.WriteStartArray();
            foreach (var reaction in reactions)
            {
                writer.WriteStartObject();
                writer.WriteString("id", reaction.Id);
                writer.WriteString("triggerEventId", reaction.TriggerEventId);
                writer.WriteString("expectedVisibility", reaction.ExpectedVisibility);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Utf8NoBom.GetString(buffer.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
    }

    /// <summary>Builds one use-case bridge entry from a use-case record.</summary>
    /// <param name="record">The use-case record.</param>
    /// <param name="model">The built project model.</param>
    /// <returns>The projected use-case bridge entry.</returns>
    private static UseCaseBridgeEntry BuildUseCaseEntry(Record record, ProjectModel model)
    {
        var module = record.Module ?? (Identifiers.TrySplit(record.Id, out _, out var home, out _) ? home ?? string.Empty : string.Empty);
        var kind = record.Field(RecordFields.Kind) ?? "command";
        var suffix = string.Equals(kind, "query", StringComparison.Ordinal) ? "Query" : "Command";
        var stem = Identifiers.TrySplit(record.Id, out _, out _, out var rawName) && rawName.Length > 0
            ? SyncNaming.Pascal(rawName)
            : SyncNaming.Pascal(record.Title);
        var messageType = stem + suffix;

        string? auditReasonSource = null;
        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Audit, out var audit)
            && audit.ValueKind == JsonValueKind.Object
            && audit.TryGetProperty(RecordFields.ReasonSource, out var reasonSourceNode)
            && reasonSourceNode.ValueKind == JsonValueKind.String
            && reasonSourceNode.GetString() is { Length: > 0 } declaredReasonSource)
        {
            auditReasonSource = declaredReasonSource;
        }

        var dispatches = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var effect in record.Objects(RecordFields.Effects))
        {
            foreach (var key in new[] { RecordFields.Runs, RecordFields.Queries })
            {
                if (effect.TryGetProperty(key, out var targetNode)
                    && targetNode.ValueKind == JsonValueKind.String
                    && targetNode.GetString() is { Length: > 0 } targetId
                    && model.ById.TryGetValue(Identifiers.BaseId(targetId), out var targetRecord)
                    && targetRecord.Type == RecordTypes.UseCase
                    && !string.Equals(targetRecord.Module, module, StringComparison.Ordinal))
                {
                    var targetKind = targetRecord.Field(RecordFields.Kind) ?? "command";
                    var targetSuffix = string.Equals(targetKind, "query", StringComparison.Ordinal) ? "Query" : "Command";
                    if (Identifiers.TrySplit(targetRecord.Id, out _, out _, out var targetName) && targetName.Length > 0)
                    {
                        dispatches.Add(SyncNaming.Pascal(targetName) + targetSuffix);
                    }
                }
            }
        }

        return new UseCaseBridgeEntry(record.Id, module, messageType, auditReasonSource, [.. dispatches]);
    }

    /// <summary>Builds one event bridge entry from a domain, module, or integration event record.</summary>
    /// <param name="record">The event record.</param>
    /// <returns>The projected event bridge entry.</returns>
    private static EventBridgeEntry BuildEventEntry(Record record)
    {
        var defaultVisibility = record.Type switch
        {
            RecordTypes.DomainEvent => "domain",
            RecordTypes.ModuleEvent => "module",
            RecordTypes.IntegrationEvent => "integration",
            _ => "domain",
        };
        var visibility = record.Field(RecordFields.Visibility) is { Length: > 0 } declared
            ? declared
            : defaultVisibility;

        var clrType = EventClrTypeOf(record);
        return new EventBridgeEntry(record.Id, visibility, clrType);
    }

    /// <summary>Computes the canonical simple CLR type name of an event record.</summary>
    /// <param name="record">The event record.</param>
    /// <returns>The simple CLR event type name.</returns>
    private static string EventClrTypeOf(Record record)
    {
        if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
        {
            return SyncNaming.Pascal(record.Title);
        }

        return record.Type switch
        {
            RecordTypes.DomainEvent => DomainEventsRenderer.TypeNameOf(home ?? string.Empty, name),
            RecordTypes.ModuleEvent => SyncNaming.Pascal(name) + "ModuleEvent",
            RecordTypes.IntegrationEvent => SyncNaming.Pascal(name) + "IntegrationEvent",
            _ => SyncNaming.Pascal(name) + "Event",
        };
    }

    /// <summary>Builds one reaction bridge entry per triggering event of a reaction record.</summary>
    /// <param name="record">The reaction record.</param>
    /// <param name="model">The built project model.</param>
    /// <returns>The projected reaction bridge entries.</returns>
    private static IEnumerable<ReactionBridgeEntry> BuildReactionEntries(Record record, ProjectModel model)
    {
        var triggers = new List<string>();
        if (record.Raw.ValueKind == JsonValueKind.Object && record.Raw.TryGetProperty(RecordFields.TriggeredBy, out var triggeredBy))
        {
            if (triggeredBy.ValueKind == JsonValueKind.String && triggeredBy.GetString() is { Length: > 0 } single)
            {
                triggers.Add(single);
            }
            else if (triggeredBy.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in triggeredBy.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text)
                    {
                        triggers.Add(text);
                    }
                }
            }
        }

        foreach (var trigger in triggers.Distinct(StringComparer.Ordinal).OrderBy(item => item, StringComparer.Ordinal))
        {
            var baseId = Identifiers.BaseId(trigger);
            var expectedVisibility = baseId.StartsWith(RecordTypes.IntegrationEvent + "/", StringComparison.Ordinal)
                ? "integration"
                : baseId.StartsWith(RecordTypes.ModuleEvent + "/", StringComparison.Ordinal)
                    ? "module"
                    : "domain";
            if (model.ById.TryGetValue(baseId, out var eventRecord)
                && eventRecord.Field(RecordFields.Visibility) is { Length: > 0 } explicitVisibility)
            {
                expectedVisibility = explicitVisibility;
            }

            yield return new ReactionBridgeEntry(record.Id, baseId, expectedVisibility);
        }
    }

    /// <summary>One serialized use-case entry.</summary>
    private sealed record UseCaseBridgeEntry(
        string Id,
        string Module,
        string MessageType,
        string? AuditReasonSource,
        IReadOnlyList<string> CrossModuleDispatches);

    /// <summary>One serialized event entry.</summary>
    private sealed record EventBridgeEntry(string Id, string Visibility, string ClrType);

    /// <summary>One serialized reaction entry.</summary>
    private sealed record ReactionBridgeEntry(string Id, string TriggerEventId, string ExpectedVisibility);
}
