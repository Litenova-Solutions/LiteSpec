using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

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

    /// <summary>Computes the deterministic SHA-256 hash over all consumer YAML record files under <c>.litespec/</c>.</summary>
    /// <param name="root">The consumer repository root path.</param>
    /// <returns>Lowercase hex SHA-256 digest of all sorted YAML record files, or empty string when <c>.litespec/</c> does not exist.</returns>
    internal static string ComputeRecordsHash(string root)
    {
        var litespecDir = Path.Combine(root, ".litespec");
        if (!Directory.Exists(litespecDir))
        {
            return string.Empty;
        }

        var files = Directory.EnumerateFiles(litespecDir, "*.yaml", SearchOption.AllDirectories)
            .Select(path => (Full: path, Relative: Path.GetRelativePath(root, path).Replace('\\', '/')))
            .Where(entry => !entry.Relative.StartsWith(".litespec/generated/", StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => entry.Relative, StringComparer.Ordinal)
            .ToList();

        var hash = new Sha256();
        foreach (var (full, relative) in files)
        {
            var relBytes = Utf8NoBom.GetBytes(relative + "\n");
            hash.Append(relBytes);
            var text = File.ReadAllText(full, Utf8NoBom).Replace("\r\n", "\n", StringComparison.Ordinal);
            hash.Append(Utf8NoBom.GetBytes(text));
            hash.Append(Utf8NoBom.GetBytes("\0"));
        }

        return Convert.ToHexString(hash.Finish()).ToLowerInvariant();
    }

    /// <summary>Renders the deterministic sorted JSON content for <c>litespec-model.json</c> (Bridge v2).</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The UTF-8 JSON document with sorted collections and trailing newline.</returns>
    internal static string RenderJson(ProjectModel model)
    {
        var recordsHash = ComputeRecordsHash(model.Config.Root);
        var toolVersion = typeof(ModelBridgeRenderer).Assembly.GetName().Version?.ToString(3) ?? "7.0.0";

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
            .Select(record => BuildEventEntry(record, model))
            .ToList();

        var reactions = model.Records
            .Where(record => record.Type == RecordTypes.Reaction && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .SelectMany(record => BuildReactionEntries(record, model))
            .ToList();

        var generatedTypes = BuildGeneratedTypeEntries(model);
        var sanctionedPartials = BuildSanctionedPartialEntries(model);
        var customHandlers = BuildCustomHandlerEntries(model);
        var endpoints = BuildEndpointEntries(model);
        var crossModuleReaders = BuildCrossModuleReaderEntries(model);
        var readerRegistrations = BuildReaderRegistrationEntries(model, crossModuleReaders);

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 2);
            writer.WriteString("toolVersion", toolVersion);
            writer.WriteString("recordsHash", recordsHash);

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

            writer.WritePropertyName("generatedTypes");
            writer.WriteStartArray();
            foreach (var entry in generatedTypes)
            {
                writer.WriteStartObject();
                writer.WriteString("typeName", entry.TypeName);
                writer.WriteString("kind", entry.Kind);
                writer.WriteString("recordId", entry.RecordId);
                writer.WriteString("module", entry.Module);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("sanctionedPartials");
            writer.WriteStartArray();
            foreach (var entry in sanctionedPartials)
            {
                writer.WriteStartObject();
                writer.WriteString("typeName", entry.TypeName);
                writer.WriteString("kind", entry.Kind);
                writer.WriteString("recordId", entry.RecordId);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("customHandlers");
            writer.WriteStartArray();
            foreach (var entry in customHandlers)
            {
                writer.WriteStartObject();
                writer.WriteString("useCaseId", entry.UseCaseId);
                writer.WriteString("module", entry.Module);
                writer.WriteString("handlerType", entry.HandlerType);
                if (entry.Reason is { Length: > 0 })
                {
                    writer.WriteString("customHandlerReason", entry.Reason);
                }
                else
                {
                    writer.WriteNull("customHandlerReason");
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("endpoints");
            writer.WriteStartArray();
            foreach (var entry in endpoints)
            {
                writer.WriteStartObject();
                writer.WriteString("useCaseId", entry.UseCaseId);
                writer.WriteString("module", entry.Module);
                writer.WriteString("method", entry.Method);
                writer.WriteString("route", entry.Route);
                writer.WriteString("endpointType", entry.EndpointType);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("crossModuleReaders");
            writer.WriteStartArray();
            foreach (var entry in crossModuleReaders)
            {
                writer.WriteStartObject();
                writer.WriteString("readModelId", entry.ReadModelId);
                writer.WriteString("ownerModule", entry.OwnerModule);
                writer.WriteString("interfaceType", entry.InterfaceType);
                writer.WriteString("implementationType", entry.ImplementationType);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("readerRegistrations");
            writer.WriteStartArray();
            foreach (var entry in readerRegistrations)
            {
                writer.WriteStartObject();
                writer.WriteString("module", entry.Module);
                writer.WriteString("interfaceType", entry.InterfaceType);
                writer.WriteString("implementationType", entry.ImplementationType);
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
        var targetIds = new SortedSet<string>(StringComparer.Ordinal);

        // Every edge verb that can name a dispatched use case, from effects entries and from
        // top-level fields alike: runs, queries, calls, sends, and dispatches.
        foreach (var verb in new[] { RecordFields.Runs, RecordFields.Queries, RecordFields.Calls, RecordFields.Sends, "dispatches" })
        {
            foreach (var targetId in record.EdgeIds(verb))
            {
                targetIds.Add(Identifiers.BaseId(targetId));
            }
        }

        // A steps entry can name the use case it reaches directly or through one of the verbs.
        foreach (var targetId in record.Ids(RecordFields.Steps))
        {
            targetIds.Add(Identifiers.BaseId(targetId));
        }

        foreach (var step in record.Objects(RecordFields.Steps))
        {
            foreach (var key in new[] { RecordFields.Runs, RecordFields.Queries, RecordFields.Calls, RecordFields.Sends, "dispatches", RecordFields.UseCase })
            {
                if (step.TryGetProperty(key, out var targetNode)
                    && targetNode.ValueKind == JsonValueKind.String
                    && targetNode.GetString() is { Length: > 0 } targetId)
                {
                    targetIds.Add(Identifiers.BaseId(targetId));
                }
            }
        }

        foreach (var targetId in targetIds)
        {
            if (model.ById.TryGetValue(targetId, out var targetRecord)
                && targetRecord.Type == RecordTypes.UseCase
                && !string.Equals(ModuleOf(targetRecord), module, StringComparison.Ordinal)
                && MessageTypeOf(targetRecord) is { Length: > 0 } targetMessageType)
            {
                dispatches.Add(targetMessageType);
            }
        }

        // Cross-module reach is commonly declared on the target command itself: a command whose
        // via lists this module or this use case is dispatchable from here.
        foreach (var candidate in model.Records.Where(item => item.Type == RecordTypes.UseCase && !item.Derived && item.Id != record.Id))
        {
            if (!string.Equals(ModuleOf(candidate), module, StringComparison.Ordinal)
                && ViaNames(candidate, module, record.Id)
                && MessageTypeOf(candidate) is { Length: > 0 } candidateMessageType)
            {
                dispatches.Add(candidateMessageType);
            }
        }

        return new UseCaseBridgeEntry(record.Id, module, messageType, auditReasonSource, [.. dispatches]);
    }

    /// <summary>Builds one event bridge entry from a domain, module, or integration event record.</summary>
    /// <param name="record">The event record.</param>
    /// <param name="model">The built project model.</param>
    /// <returns>The projected event bridge entry.</returns>
    private static EventBridgeEntry BuildEventEntry(Record record, ProjectModel model) =>
        new(record.Id, VisibilityOf(record), ResolveEventClrType(record, model));

    /// <summary>The declared visibility of an event record, or the visibility its type implies.</summary>
    /// <param name="record">The event record.</param>
    /// <returns>The event visibility: domain, module, or integration.</returns>
    private static string VisibilityOf(Record record)
    {
        if (record.Field(RecordFields.Visibility) is { Length: > 0 } declared)
        {
            return declared;
        }

        return record.Type switch
        {
            RecordTypes.ModuleEvent => "module",
            RecordTypes.IntegrationEvent => "integration",
            _ => "domain",
        };
    }

    /// <summary>
    ///     Computes the simple CLR type name consumer code declares for an event record: a
    ///     hand-written type claiming the record (an implements mark, or the message contract
    ///     wire name) wins over the default synthesized name, because a handler subscribes to
    ///     the type that exists.
    /// </summary>
    /// <param name="record">The event record.</param>
    /// <param name="model">The built project model.</param>
    /// <returns>The simple CLR event type name.</returns>
    private static string ResolveEventClrType(Record record, ProjectModel model)
    {
        if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
        {
            return SyncNaming.Pascal(record.Title);
        }

        if (record.Type == RecordTypes.DomainEvent)
        {
            var domainTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "domain-events" && item.Stack == "dotnet");
            if (domainTarget is null)
            {
                return SyncConventions.DomainEventTypeNameOf(home ?? string.Empty, name);
            }

            var domainModule = record.Module ?? home ?? name;
            var domainFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, domainTarget, domainModule);
            var fallbackNamespace = SyncNaming.ResolveModule(domainTarget.Namespace, domainModule)
                + ".Domain." + Naming.PluralPascal(home ?? string.Empty) + ".Events";

            return SyncPlan.ResolveDomainEventType(model, domainFolder, record.Id, home ?? string.Empty, name, fallbackNamespace).TypeName;
        }

        var isIntegration = record.Type == RecordTypes.IntegrationEvent;
        var defaultTypeName = DefaultContractEventTypeName(record, model, out var aggregate);
        var contractTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "contract-events" && item.Stack == "dotnet");
        if (contractTarget is null)
        {
            return defaultTypeName;
        }

        var module = record.Module ?? home ?? name;
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, contractTarget, module);
        var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);

        if (SyncPlan.FindDeclaredContractEvent(model, moduleFolder, contractsFolder, record.Id) is { } declaredEvent)
        {
            return declaredEvent.TypeName;
        }

        var defaultNamespace = SyncNaming.ResolveModule(contractTarget.Namespace, module)
            + ".Contracts." + Naming.PluralPascal(aggregate ?? name) + ".Events";
        var wireContractName = SyncConventions.ContractEventWireNameOf(record.Id, defaultTypeName, isIntegration, defaultNamespace);
        var declaredContract = SyncPlan.FindDeclaredMessageContract(model, moduleFolder, contractsFolder, wireContractName);

        return declaredContract?.TypeName ?? defaultTypeName;
    }

    /// <summary>
    ///     The default synthesized CLR type name of a module or integration event record, as the
    ///     contract events renderer names the generated type: a module event translating a domain
    ///     event carries the translated aggregate and event name.
    /// </summary>
    /// <param name="record">The module or integration event record.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="aggregate">The aggregate segment of the translated domain event, or null when none resolves.</param>
    /// <returns>The default CLR contract event type name.</returns>
    private static string DefaultContractEventTypeName(Record record, ProjectModel model, out string? aggregate)
    {
        Identifiers.TrySplit(record.Id, out _, out _, out var name);
        aggregate = null;
        var isIntegration = record.Type == RecordTypes.IntegrationEvent;

        if (record.Field(RecordFields.Translates) is not { Length: > 0 } translates)
        {
            return SyncConventions.ContractEventTypeNameOf(name, null, isIntegration);
        }

        var translatedName = name;
        if (model.ById.TryGetValue(Identifiers.BaseId(translates), out var domainEvent)
            && domainEvent.Type == RecordTypes.DomainEvent
            && Identifiers.TrySplit(domainEvent.Id, out _, out var eventHome, out var eventName)
            && eventHome is { Length: > 0 }
            && eventName.Length > 0)
        {
            aggregate = eventHome;
            translatedName = eventName;
        }

        return SyncConventions.ResolveContractEventTypeName(model, record, aggregate, aggregate is null ? null : translatedName, name, isIntegration);
    }

    /// <summary>The module slug a record belongs to: its declared module, else the home segment of its identifier.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The module slug, or empty when neither resolves.</returns>
    private static string ModuleOf(Record record) =>
        record.Module ?? (Identifiers.TrySplit(record.Id, out _, out var home, out _) ? home ?? string.Empty : string.Empty);

    /// <summary>The synthesized simple CLR message type name of a use-case record.</summary>
    /// <param name="record">The use-case record.</param>
    /// <returns>The message type name, or empty when the identifier names none.</returns>
    private static string MessageTypeOf(Record record)
    {
        var suffix = string.Equals(record.Field(RecordFields.Kind), "query", StringComparison.Ordinal) ? "Query" : "Command";
        if (Identifiers.TrySplit(record.Id, out _, out _, out var name) && name.Length > 0)
        {
            return SyncNaming.Pascal(name) + suffix;
        }

        return SyncNaming.Pascal(record.Title) + suffix;
    }

    /// <summary>Whether a use case's via list names the calling module or the calling use case.</summary>
    /// <param name="candidate">The candidate use-case record whose via list is read.</param>
    /// <param name="callingModule">The calling use case's module slug.</param>
    /// <param name="callingUseCaseId">The calling use case's identifier.</param>
    /// <returns>True when via names module/&lt;callingModule&gt; or the calling use case.</returns>
    private static bool ViaNames(Record candidate, string callingModule, string callingUseCaseId)
    {
        foreach (var via in candidate.Ids(RecordFields.Via))
        {
            var viaId = Identifiers.BaseId(via);
            if (string.Equals(viaId, callingUseCaseId, StringComparison.Ordinal)
                || (callingModule.Length > 0 && string.Equals(viaId, "module/" + callingModule, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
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

        // A handler in another module subscribes to the contract event translating the declared
        // trigger, not to the domain event itself, so every module or integration event that
        // translates a declared trigger is also a valid trigger entry for this reaction.
        var declaredTriggers = triggers.Select(Identifiers.BaseId).ToHashSet(StringComparer.Ordinal);
        var emitted = new HashSet<string>(declaredTriggers, StringComparer.Ordinal);
        foreach (var translated in model.Records
            .Where(candidate => !candidate.Derived
                && candidate.Type is RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent
                && candidate.Ids(RecordFields.Translates).Select(Identifiers.BaseId).Any(declaredTriggers.Contains))
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (emitted.Add(translated.Id))
            {
                yield return new ReactionBridgeEntry(record.Id, translated.Id, VisibilityOf(translated));
            }
        }
    }

    /// <summary>Builds the generated-types inventory for Bridge v2 compile-time parity enforcement.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The ordered list of generated-type bridge entries.</returns>
    private static List<GeneratedTypeBridgeEntry> BuildGeneratedTypeEntries(ProjectModel model)
    {
        var entries = new List<GeneratedTypeBridgeEntry>();
        var isEfCore = string.Equals(model.Config.DotnetPersistenceOrm, "efcore", StringComparison.OrdinalIgnoreCase);
        var repoPrefix = isEfCore ? "EfCore" : "Marten";

        foreach (var record in model.Records.Where(item => !item.Derived).OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var rawName) || rawName.Length == 0)
            {
                continue;
            }

            var module = ModuleOf(record);
            var pascal = SyncNaming.Pascal(rawName);
            switch (record.Type)
            {
                case RecordTypes.Aggregate:
                    entries.Add(new(repoPrefix + pascal + "Repository", isEfCore ? "efcore-repositories" : "marten-repositories", record.Id, module));
                    entries.Add(new(pascal + (isEfCore ? "Configuration" : "StoreConfiguration"), isEfCore ? "efcore-configurations" : "marten-configurations", record.Id, module));
                    break;
                case RecordTypes.UseCase:
                {
                    var message = MessageTypeOf(record);
                    entries.Add(new(message, "use-case-messages", record.Id, module));
                    if (record.Flag(RecordFields.CustomHandler) != true)
                    {
                        var kind = string.Equals(record.Field(RecordFields.Kind), "query", StringComparison.Ordinal) ? "query-handlers" : "command-handlers";
                        entries.Add(new(message + "Handler", kind, record.Id, module));
                    }

                    break;
                }
                case RecordTypes.ReadModel when ReadModelHasKey(record):
                    entries.Add(new("I" + pascal + "Reader", "cross-module-readers", record.Id, module));
                    entries.Add(new(repoPrefix + pascal + "Reader", "cross-module-readers", record.Id, module));
                    break;
            }
        }

        return entries;
    }

    /// <summary>Builds the sanctioned partial companion slots (aggregates and module entries) for Bridge v2.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The ordered list of sanctioned partial bridge entries.</returns>
    private static List<SanctionedPartialBridgeEntry> BuildSanctionedPartialEntries(ProjectModel model)
    {
        var entries = new List<SanctionedPartialBridgeEntry>();
        var isEfCore = false;
        try
        {
            isEfCore = PersistenceResolution.Resolve(model.Config).IsEfCore;
        }
        catch (InvalidOperationException)
        {
            isEfCore = false;
        }

        foreach (var record in model.Records.Where(item => !item.Derived).OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var rawName) || rawName.Length == 0)
            {
                continue;
            }

            if (record.Type == RecordTypes.Aggregate)
            {
                var pascal = SyncNaming.Pascal(rawName);
                entries.Add(new(pascal, "aggregate", record.Id));
                if (isEfCore)
                {
                    entries.Add(new("EfCore" + pascal + "Repository", "efcore-repository", record.Id));
                }
            }
            else if (record.Type == RecordTypes.Module)
            {
                entries.Add(new(SyncNaming.ModulePascal(rawName) + "Module", "module-entry", record.Id));
            }
        }

        return entries;
    }

    /// <summary>Builds the declared custom-handler entries for Bridge v2.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The ordered list of custom-handler bridge entries.</returns>
    private static List<CustomHandlerBridgeEntry> BuildCustomHandlerEntries(ProjectModel model) =>
        model.Records
            .Where(record => record.Type == RecordTypes.UseCase && !record.Derived && record.Flag(RecordFields.CustomHandler) == true)
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .Select(record => new CustomHandlerBridgeEntry(
                record.Id,
                ModuleOf(record),
                MessageTypeOf(record) + "Handler",
                record.Field(RecordFields.CustomHandlerReason)))
            .ToList();

    /// <summary>Builds the declared HTTP endpoint entries for Bridge v2.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The ordered list of HTTP endpoint bridge entries.</returns>
    private static List<EndpointBridgeEntry> BuildEndpointEntries(ProjectModel model)
    {
        var entries = new List<EndpointBridgeEntry>();
        foreach (var record in model.Records.Where(item => item.Type == RecordTypes.UseCase && !item.Derived).OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            if (record.Raw.ValueKind != JsonValueKind.Object
                || !record.Raw.TryGetProperty(RecordFields.Http, out var http)
                || http.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var method = http.TryGetProperty("method", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() ?? "" : "";
            var route = http.TryGetProperty("route", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? "" : "";
            if (method.Length == 0 || route.Length == 0)
            {
                continue;
            }

            var stem = Identifiers.TrySplit(record.Id, out _, out _, out var rawName) && rawName.Length > 0
                ? SyncNaming.Pascal(rawName)
                : SyncNaming.Pascal(record.Title);
            entries.Add(new(record.Id, ModuleOf(record), method.ToUpperInvariant(), route, stem + "Endpoint"));
        }

        return entries;
    }

    /// <summary>Builds the owner-side generated cross-module reader inventory for Bridge v2.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The ordered list of cross-module reader bridge entries.</returns>
    private static List<CrossModuleReaderBridgeEntry> BuildCrossModuleReaderEntries(ProjectModel model)
    {
        var isEfCore = string.Equals(model.Config.DotnetPersistenceOrm, "efcore", StringComparison.OrdinalIgnoreCase);
        var prefix = isEfCore ? "EfCore" : "Marten";
        var entries = new List<CrossModuleReaderBridgeEntry>();

        foreach (var record in model.Records.Where(item => item.Type == RecordTypes.ReadModel && !item.Derived).OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            if (!ReadModelHasKey(record) || !Identifiers.TrySplit(record.Id, out _, out _, out var rawName) || rawName.Length == 0)
            {
                continue;
            }

            var pascal = SyncNaming.Pascal(rawName);
            entries.Add(new(record.Id, ModuleOf(record), "I" + pascal + "Reader", prefix + pascal + "Reader"));
        }

        return entries;
    }

    /// <summary>Builds the required DI reader registrations from the cross-module reader inventory.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="readers">The cross-module reader entries.</param>
    /// <returns>The ordered list of reader DI registration bridge entries.</returns>
    private static List<ReaderRegistrationBridgeEntry> BuildReaderRegistrationEntries(ProjectModel model, List<CrossModuleReaderBridgeEntry> readers)
    {
        _ = model;
        return readers
            .Select(reader => new ReaderRegistrationBridgeEntry(reader.OwnerModule, reader.InterfaceType, reader.ImplementationType))
            .ToList();
    }

    /// <summary>Whether a read-model record declares a non-empty <c>keyedBy</c> value.</summary>
    /// <param name="record">The read-model record.</param>
    /// <returns>True when the record declares <c>keyedBy</c>; otherwise false.</returns>
    private static bool ReadModelHasKey(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.KeyedBy, out var key)
        && key.ValueKind is JsonValueKind.String or JsonValueKind.Object or JsonValueKind.Array;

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

    /// <summary>One serialized generated type entry.</summary>
    private sealed record GeneratedTypeBridgeEntry(string TypeName, string Kind, string RecordId, string Module);

    /// <summary>One serialized sanctioned partial slot entry.</summary>
    private sealed record SanctionedPartialBridgeEntry(string TypeName, string Kind, string RecordId);

    /// <summary>One serialized custom-handler entry.</summary>
    private sealed record CustomHandlerBridgeEntry(string UseCaseId, string Module, string HandlerType, string? Reason);

    /// <summary>One serialized endpoint entry.</summary>
    private sealed record EndpointBridgeEntry(string UseCaseId, string Module, string Method, string Route, string EndpointType);

    /// <summary>One serialized cross-module reader entry.</summary>
    private sealed record CrossModuleReaderBridgeEntry(string ReadModelId, string OwnerModule, string InterfaceType, string ImplementationType);

    /// <summary>One serialized reader DI registration entry.</summary>
    private sealed record ReaderRegistrationBridgeEntry(string Module, string InterfaceType, string ImplementationType);
}
