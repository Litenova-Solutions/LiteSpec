using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the contract events the records declare: one public sealed
///     non-partial record per module event or integration event under a
///     <c>[MessageContract]</c> attribute naming its stable contract, implementing
///     <c>IEvent</c> or, for an integration event, <c>IIntegrationEvent</c> with its
///     envelope members, carrying the typed fields its record states, the CloudEvents
///     constants of an integration event, a computed <c>SchemaFingerprint</c> constant
///     over its normalized fields and CloudEvents metadata, and a deterministic
///     <c>From</c> factory copying the translated domain event field by field when the
///     declared fields match the domain event it translates. An integration event never
///     carries the domain <c>Money</c> type: a money field renders as a primitive decimal
///     amount and string currency code pair. The sync plan claims every emitted wire name
///     across both module and integration events and refuses a collision with a second
///     record before any file is written. Each nested payload record an event field
///     carries renders as its own standalone record in a file beside the event record,
///     named for the event type and the nested type together, recursively through
///     deeper nested fields, so no generated file holds a nested type.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ContractEventsRenderer
{
    /// <summary>Per-model caches of normalized source-tree lookups and From-factory root indexes, built once per model so every contract event lookup reuses them.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, FromFactoryModelCache> FromFactoryCaches = new();

    /// <summary>Holds the per-model From-factory caches: the normalized source-tree snapshot and the root indexes built from it.</summary>
    private sealed class FromFactoryModelCache
    {
        /// <summary>Gets the gate guarding snapshot rebuilds and the per-tree candidate cache.</summary>
        public object Gate { get; } = new();

        /// <summary>Gets or sets the normalized source-tree snapshot, replaced when the model's source trees change.</summary>
        public FromFactorySnapshot? Snapshot { get; set; }

        /// <summary>Gets the From-factory index of each scanned root by its normalized full path.</summary>
        public ConcurrentDictionary<string, FromFactoryRootIndex> Roots { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the From-factory candidates extracted from each inspected syntax tree, by tree reference.</summary>
        public Dictionary<SyntaxTree, List<FromFactoryCandidate>> TreeCandidates { get; } = new(ReferenceEqualityComparer.Instance);
    }

    /// <summary>The normalized source-tree snapshot of one model: its lookup by normalized path and its entries in ordinal key order.</summary>
    /// <param name="SourceTrees">The source-tree set the snapshot was built from.</param>
    /// <param name="SourceTreeCount">The source-tree count when the snapshot was built.</param>
    /// <param name="TreeLookup">Every source tree by normalized file path, the first entry in ordinal key order winning a shared path.</param>
    /// <param name="SortedEntries">Every distinct normalized source path with its tree, in ordinal key order.</param>
    private sealed record FromFactorySnapshot(
        IReadOnlyDictionary<string, SyntaxTree> SourceTrees,
        int SourceTreeCount,
        Dictionary<string, SyntaxTree> TreeLookup,
        List<SourceTreeEntry> SortedEntries);

    /// <summary>One distinct normalized source path of a model, in ordinal key order.</summary>
    /// <param name="NormalizedPath">The file path normalized like the original lookup: the full path when fully qualified, else the separator-replaced key.</param>
    /// <param name="Tree">The parsed syntax tree of the file.</param>
    /// <param name="IsFullyQualified">Whether the original key was fully qualified, so the normalized path is a full path.</param>
    /// <param name="IsGenerated">Whether the normalized file name ends with <c>.generated.cs</c>.</param>
    /// <param name="GlobalIndex">The position of the entry in ordinal key order, ordering the merged source-tree phase.</param>
    private sealed record SourceTreeEntry(
        string NormalizedPath,
        SyntaxTree Tree,
        bool IsFullyQualified,
        bool IsGenerated,
        int GlobalIndex);

    /// <summary>The From-factory candidates found under one root, in the order the original scan inspected their trees.</summary>
    /// <param name="DiskTrees">The candidate-bearing trees found walking the root on disk, in walk order.</param>
    /// <param name="SourceTrees">The candidate-bearing source trees under the root that the disk walk did not inspect, in ordinal key order.</param>
    private sealed record FromFactoryRootIndex(
        List<FromFactoryTreeFacts> DiskTrees,
        List<FromFactorySourceTreeFacts> SourceTrees);

    /// <summary>The From-factory candidates of one inspected tree.</summary>
    /// <param name="FilePath">The normalized path of the inspected file.</param>
    /// <param name="Candidates">The direct candidates in declaration order, then the extension candidates in declaration order.</param>
    private sealed record FromFactoryTreeFacts(string FilePath, List<FromFactoryCandidate> Candidates);

    /// <summary>The From-factory candidates of one source tree under a root, with its ordinal key-order position.</summary>
    /// <param name="GlobalIndex">The position of the source entry in ordinal key order.</param>
    /// <param name="Facts">The candidate-bearing tree facts.</param>
    private sealed record FromFactorySourceTreeFacts(int GlobalIndex, FromFactoryTreeFacts Facts);

    /// <summary>One static <c>From</c> factory found in a tree, with the parameter facts its matching needs.</summary>
    /// <param name="IsExtension">Whether the factory is declared in a <c>ModuleEventMapping</c> extension block rather than on the type itself.</param>
    /// <param name="TypeName">The direct type name, or the extension receiver type name.</param>
    /// <param name="RequiredCount">The parameters without a default value and without the <c>params</c> modifier.</param>
    /// <param name="ParameterCount">The declared parameter count.</param>
    /// <param name="HasParams">Whether the last parameter carries the <c>params</c> modifier.</param>
    /// <param name="MappingNamespace">The enclosing namespace of an extension factory, or null for a direct factory.</param>
    private sealed record FromFactoryCandidate(
        bool IsExtension,
        string TypeName,
        int RequiredCount,
        int ParameterCount,
        bool HasParams,
        string? MappingNamespace);

    /// <summary>One contract event the records determine for a module-event or integration-event record.</summary>
    /// <param name="RecordId">The contract event identifier the record implements.</param>
    /// <param name="TypeName">The contract event type name, such as ExpenseSubmittedModuleEvent.</param>
    /// <param name="Summary">The meaning the contract event record states.</param>
    /// <param name="Fields">The typed fields the contract event carries, in record order.</param>
    /// <param name="EventType">The CloudEvents type an integration event declares, or null for a module event.</param>
    /// <param name="Source">The CloudEvents source an integration event declares, or null for a module event.</param>
    /// <param name="Subject">The CloudEvents subject an integration event declares, or null for a module event.</param>
    /// <param name="DomainEventType">The translated domain event type name, or null when the record translates none.</param>
    /// <param name="DomainEventNamespace">The namespace the translated domain event lives in, or null.</param>
    /// <param name="TranslatedFields">The raw field names the From factory copies from the translated domain event, in field order; empty renders no factory.</param>
    /// <param name="IsIntegrationEvent">Whether the contract event is an integration event leaving the bounded context, or a module event staying inside it.</param>
    /// <param name="TranslatedDomainFields">The typed fields of the translated domain event the From factory reads, or null when the caller states none; a text contract field translated from an identifier domain field reads as identifier text.</param>
    public sealed record ContractEvent(
        string RecordId,
        string TypeName,
        string Summary,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> Fields,
        string? EventType,
        string? Source,
        string? Subject,
        string? DomainEventType,
        string? DomainEventNamespace,
        IReadOnlyList<string> TranslatedFields,
        bool IsIntegrationEvent = false,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? TranslatedDomainFields = null);

    /// <summary>
    ///     Renders one contract event as C#: a public sealed non-partial record under its
    ///     message contract attribute, with one positional parameter per carried field
    ///     in record order, implementing <c>IEvent</c> or <c>IIntegrationEvent</c>, the
    ///     CloudEvents constants and schema fingerprint of an integration event, and
    ///     the <c>From</c> factory when the record translates a domain event its fields
    ///     match. On an integration event a money field renders as its primitive decimal
    ///     amount and string currency code pair instead of the domain <c>Money</c> type.
    ///     A field carrying a nested record renders with the standalone payload record
    ///     type name; the payload records themselves render in their own files beside
    ///     the event record, as <see cref="PayloadFilesOf" /> states.
    /// </summary>
    /// <param name="contractEvent">The contract event, its fields and its translation.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Contracts, plural and Events folders.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier Contracts usings; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(ContractEvent contractEvent, string @namespace, ProjectModel? model = null, SyncTarget? target = null)
    {
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };
        var usings = new SortedSet<string>(StringComparer.Ordinal);
        var contractName = ContractNameOf(contractEvent, @namespace);
        var effectiveEvent = contractEvent with { Fields = PrimitiveMoneyFieldsOf(contractEvent) };

        usings.UnionWith(model is not null
            ? SyncPlan.FieldUsingsOf(effectiveEvent.Fields, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(effectiveEvent.Fields, @namespace));
        usings.Add("LiteBus.Events.Abstractions");
        usings.Add("LiteBus.Messaging.Abstractions");

        if (contractEvent.IsIntegrationEvent)
        {
            usings.Add("System");
            var fallback = @namespace.Split('.')[0] + ".Kernel.Messaging";
            usings.Add(model is not null
                ? PlatformTypeLocator.ResolveNamespace(model, "IIntegrationEvent", fallback)
                : fallback);
        }

        if (contractEvent.TranslatedFields.Count > 0)
        {
            usings.Add("System");

            if (contractEvent.DomainEventNamespace is { Length: > 0 })
            {
                usings.Add(contractEvent.DomainEventNamespace);
            }
        }

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(contractEvent.Summary.Length > 0 ? contractEvent.Summary : contractEvent.RecordId, ""));
        lines.Add(SyncNaming.ImplementsLine(contractEvent.RecordId));
        lines.Add($"[MessageContract(\"{SyncNaming.EscapeLiteral(contractName)}\", 1)]");

        var bases = contractEvent.IsIntegrationEvent ? " : IEvent, IIntegrationEvent" : " : IEvent";
        var hoistedFields = HoistedFieldsOf(effectiveEvent.Fields, contractEvent.TypeName);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        if (effectiveEvent.Fields.Count == 0)
        {
            lines.Add($"public sealed record {contractEvent.TypeName}{bases}");
        }
        else
        {
            lines.Add($"public sealed record {contractEvent.TypeName}(");

            for (var index = 0; index < hoistedFields.Count; index++)
            {
                var field = hoistedFields[index];
                var parameter = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
                var suffix = index + 1 < hoistedFields.Count ? "," : $"){bases}";

                lines.Add($"    {field.CSharpType} {parameter}{suffix}");
            }
        }

        lines.Add("{");
        var positionalNames = new HashSet<string>(taken, StringComparer.Ordinal);
        var eventTypeMember = AddConstantsOf(lines, contractEvent, taken);
        AddFingerprintOf(lines, effectiveEvent, contractName);
        AddEnvelopeOf(lines, contractEvent, contractName, eventTypeMember, positionalNames);
        AddFromFactoryOf(lines, contractEvent);

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>One standalone payload record a contract event field carries: its type name, its meaning, and its fields.</summary>
    /// <param name="TypeName">The standalone payload record type name, such as LoanBorrowedIntegrationEventBorrower.</param>
    /// <param name="Meaning">The meaning the carrying field record states for the payload record.</param>
    /// <param name="Fields">The fields of the payload record, in record order, with any deeper nested field types rendered as their standalone payload names.</param>
    private sealed record PayloadPart(
        string TypeName,
        string Meaning,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> Fields);

    /// <summary>The standalone payload record files of one contract event: one top-level record per nested object or list row field, recursively through deeper nested fields, each named for the event type and the nested type path together and rendered in the event namespace with the usings its own fields need. An integration event expands its nested money fields to primitive pairs in the payload records, as it does on the event record.</summary>
    /// <param name="contractEvent">The contract event whose nested payload records are rendered.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Contracts, plural and Events folders.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier Contracts usings; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The payload record type names and file texts, in traversal order.</returns>
    internal static IReadOnlyList<(string TypeName, string Content)> PayloadFilesOf(
        ContractEvent contractEvent,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null)
    {
        var effectiveEvent = contractEvent with { Fields = PrimitiveMoneyFieldsOf(contractEvent) };
        var hoistedFields = HoistedFieldsOf(effectiveEvent.Fields, contractEvent.TypeName);
        var parts = new List<PayloadPart>();
        AddPayloadPartsOf(hoistedFields, contractEvent.TypeName, contractEvent.TypeName, "", parts);

        var files = new List<(string TypeName, string Content)>(parts.Count);

        foreach (var part in parts)
        {
            files.Add((part.TypeName, RenderPayloadDotnet(part.TypeName, part.Meaning, part.Fields, @namespace, model, target)));
        }

        return files;
    }

    /// <summary>Renders one standalone payload record as C#: a public sealed non-partial record in its own file, with one positional parameter per carried field in record order, or a parameterless record when it carries none.</summary>
    /// <param name="typeName">The standalone payload record type name, matching its file stem.</param>
    /// <param name="meaning">The meaning the payload record summary states.</param>
    /// <param name="fields">The fields the payload record carries, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Contracts, plural and Events folders.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier Contracts usings; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderPayloadDotnet(
        string typeName,
        string meaning,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string @namespace,
        ProjectModel? model,
        SyncTarget? target)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal);
        usings.UnionWith(model is not null
            ? SyncPlan.FieldUsingsOf(fields, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(fields, @namespace));

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(meaning.Length > 0 ? meaning : typeName, ""));

        if (fields.Count == 0)
        {
            lines.Add($"public sealed record {typeName};");
        }
        else
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);

            lines.Add($"public sealed record {typeName}(");

            for (var index = 0; index < fields.Count; index++)
            {
                var field = fields[index];
                var parameter = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
                var suffix = index + 1 < fields.Count ? "," : ");";

                lines.Add($"    {field.CSharpType} {parameter}{suffix}");
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The fields of one contract event with every nested field type rendered as its standalone payload record name, unqualified: an object field as the payload name, a list row field as a list of the payload name, recursively through deeper nested fields.</summary>
    /// <param name="fields">The typed fields the contract event carries, with their nested fields.</param>
    /// <param name="eventTypeName">The contract event type name, prefixing every standalone payload record name.</param>
    /// <returns>The typed fields with standalone payload type names, in record order.</returns>
    private static List<DomainEventsRenderer.DomainEventField> HoistedFieldsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string eventTypeName) =>
        HoistedFieldsOf(fields, eventTypeName, eventTypeName, "");

    /// <summary>The fields of one record with every nested field type rendered as its standalone payload record name, unqualified, where the owner name qualifies the nested reference as written and the path concatenates the nested type names above the fields.</summary>
    /// <param name="fields">The typed fields the holding record carries, with their nested fields.</param>
    /// <param name="eventTypeName">The contract event type name, prefixing every standalone payload record name.</param>
    /// <param name="ownerName">The record name qualifying a nested reference as written: the event type name at the top level, the carrying nested type name below it.</param>
    /// <param name="path">The nested type names above these fields, concatenated in traversal order.</param>
    /// <returns>The typed fields with standalone payload type names, in record order.</returns>
    private static List<DomainEventsRenderer.DomainEventField> HoistedFieldsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string eventTypeName,
        string ownerName,
        string path)
    {
        var result = new List<DomainEventsRenderer.DomainEventField>(fields.Count);

        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                result.Add(field);
                continue;
            }

            var standaloneName = PayloadTypeNameOf(eventTypeName, path, field.NestedTypeName);
            var qualifiedName = ownerName + "." + field.NestedTypeName;
            var typeText = field.CSharpType.Replace(qualifiedName, standaloneName, StringComparison.Ordinal);

            if (string.Equals(typeText, field.CSharpType, StringComparison.Ordinal))
            {
                typeText = Regex.Replace(
                    field.CSharpType,
                    $@"(?<![\w.]){Regex.Escape(field.NestedTypeName)}(?![\w])",
                    standaloneName);
            }

            var children = HoistedFieldsOf(
                field.NestedFields,
                eventTypeName,
                field.NestedTypeName,
                path + field.NestedTypeName);

            result.Add(field with { CSharpType = typeText, NestedFields = children });
        }

        return result;
    }

    /// <summary>Collects the standalone payload records the fields carry, in traversal order: one part per object or list row field, then the parts those parts carry.</summary>
    /// <param name="fields">The typed fields of the holding record, with standalone payload type names.</param>
    /// <param name="eventTypeName">The contract event type name, prefixing every standalone payload record name.</param>
    /// <param name="ownerName">The simple name of the record holding the fields, for the summary fallback.</param>
    /// <param name="path">The nested type names above these fields, concatenated in traversal order.</param>
    /// <param name="parts">The payload parts collected so far, appended in traversal order.</param>
    private static void AddPayloadPartsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string eventTypeName,
        string ownerName,
        string path,
        List<PayloadPart> parts)
    {
        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                continue;
            }

            var meaning = field.Meaning is { Length: > 0 } fieldMeaning
                ? fieldMeaning
                : $"{field.NestedTypeName} of {ownerName}.";

            parts.Add(new PayloadPart(
                PayloadTypeNameOf(eventTypeName, path, field.NestedTypeName),
                meaning,
                field.NestedFields));
            AddPayloadPartsOf(
                field.NestedFields,
                eventTypeName,
                field.NestedTypeName,
                path + field.NestedTypeName,
                parts);
        }
    }

    /// <summary>The standalone type name of one nested payload record: the event type name and the nested type path together, such as LoanBorrowedIntegrationEventLineRowCondition for a condition inside a line row of a loan borrowed integration event.</summary>
    /// <param name="eventTypeName">The contract event type name.</param>
    /// <param name="path">The nested type names above the payload record, concatenated in traversal order.</param>
    /// <param name="nestedTypeName">The simple name of the nested record the field carries.</param>
    /// <returns>The standalone payload record type name.</returns>
    private static string PayloadTypeNameOf(string eventTypeName, string path, string nestedTypeName) =>
        eventTypeName + path + nestedTypeName;

    /// <summary>The fields an integration event renders: every money field expanded to its primitive decimal amount and string currency code pair, recursively through nested object and list row fields, and every field unchanged on a module event.</summary>
    /// <param name="contractEvent">The contract event whose declared fields are read.</param>
    /// <returns>The rendered fields, in declaration order with each money pair in the money field's place.</returns>
    /// <exception cref="InvalidOperationException">An integration field holds the domain Money type inside a composite type, such as a list of money values, which no scalar pair can carry.</exception>
    internal static IReadOnlyList<DomainEventsRenderer.DomainEventField> PrimitiveMoneyFieldsOf(ContractEvent contractEvent)
    {
        if (!contractEvent.IsIntegrationEvent)
        {
            return contractEvent.Fields;
        }

        var fields = new List<DomainEventsRenderer.DomainEventField>();

        foreach (var field in contractEvent.Fields)
        {
            fields.AddRange(ExpandMoneyFieldOf(field, contractEvent));
        }

        return fields;
    }

    /// <summary>The rendered form of one integration event field: a scalar money field as its amount and currency code pair, a field holding money inside a composite type refused loudly, and any other field with its nested fields expanded the same way.</summary>
    /// <param name="field">The declared field to expand.</param>
    /// <param name="contractEvent">The owning contract event, for the refusal message.</param>
    /// <returns>The rendered field or pair in declaration order.</returns>
    /// <exception cref="InvalidOperationException">The field holds the domain Money type inside a composite type.</exception>
    private static List<DomainEventsRenderer.DomainEventField> ExpandMoneyFieldOf(
        DomainEventsRenderer.DomainEventField field,
        ContractEvent contractEvent)
    {
        var nested = field.NestedFields is null
            ? null
            : field.NestedFields.SelectMany(child => ExpandMoneyFieldOf(child, contractEvent)).ToList();
        var typeText = field.CSharpType.Trim();

        if (string.Equals(typeText, "Money", StringComparison.Ordinal)
            || string.Equals(typeText, "Money?", StringComparison.Ordinal))
        {
            var nullable = typeText.EndsWith('?');

            return
            [
                new DomainEventsRenderer.DomainEventField(
                    field.Name + "Amount",
                    nullable ? "decimal?" : "decimal",
                    Meaning: field.Meaning),
                new DomainEventsRenderer.DomainEventField(
                    field.Name + "CurrencyCode",
                    nullable ? "string?" : "string"),
            ];
        }

        if (SyncPlan.HoldsFieldType(typeText, "Money"))
        {
            throw new InvalidOperationException(
                $"Integration event '{contractEvent.RecordId}' field '{field.Name}' carries type '{field.CSharpType}', which holds the domain Money type inside a composite type. "
                + "Declare primitive decimal amount and string currency code fields instead of a money field on an integration event.");
        }

        return [nested is null ? field : field with { NestedFields = nested }];
    }

    /// <summary>Claims one message contract wire name for one record in the names already emitted across module and integration events.</summary>
    /// <param name="emittedWireNames">The wire names already claimed, by the record identifier that claimed each.</param>
    /// <param name="wireName">The stable wire name the record publishes.</param>
    /// <param name="recordId">The identifier of the record claiming the wire name.</param>
    /// <returns>True when the record claimed a new wire name and its file must be emitted; false when the same record already claimed the same wire name and the duplicate emission is skipped.</returns>
    /// <exception cref="InvalidOperationException">A different record already claimed the wire name.</exception>
    internal static bool RegisterWireName(IDictionary<string, string> emittedWireNames, string wireName, string recordId)
    {
        if (emittedWireNames.TryGetValue(wireName, out var existingRecordId))
        {
            if (string.Equals(existingRecordId, recordId, StringComparison.Ordinal))
            {
                return false;
            }

            throw new InvalidOperationException(
                $"Duplicate message contract wire name '{wireName}': records '{existingRecordId}' and '{recordId}' both claim it. "
                + "Each MessageContract wire name must be unique across module and integration events; rename one record or move it to another module.");
        }

        emittedWireNames.Add(wireName, recordId);

        return true;
    }

    /// <summary>The stable message contract name of one contract event: its module and kebab-case name, with a module suffix on a module event.</summary>
    /// <param name="contractEvent">The contract event being rendered.</param>
    /// <param name="namespace">The C# namespace of the synced record, for the module fallback.</param>
    /// <returns>The contract name, such as lending.loan-borrowed.module.</returns>
    internal static string ContractNameOf(ContractEvent contractEvent, string @namespace) =>
        ContractNameOf(contractEvent.RecordId, contractEvent.TypeName, contractEvent.IsIntegrationEvent, @namespace);

    /// <summary>The stable message contract name of one contract event: its module and kebab-case name, with a module suffix on a module event.</summary>
    /// <param name="recordId">The contract event identifier.</param>
    /// <param name="typeName">The default contract event type name fallback.</param>
    /// <param name="isIntegrationEvent">Whether the contract event is an integration event.</param>
    /// <param name="namespace">The C# namespace of the synced record, for the module fallback.</param>
    /// <returns>The contract name, such as lending.loan-borrowed.module.</returns>
    internal static string ContractNameOf(string recordId, string typeName, bool isIntegrationEvent, string @namespace)
    {
        Identifiers.TrySplit(recordId, out _, out var home, out var name);
        var module = home is { Length: > 0 } ? home : ModuleOfNamespace(@namespace);
        var kebab = name.Length > 0 ? name : Naming.Kebab(typeName);

        return isIntegrationEvent ? $"{module}.{kebab}" : $"{module}.{kebab}.module";
    }

    /// <summary>The module segment of a Contracts namespace: its second segment in kebab-case, or the first segment when it holds no second.</summary>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The module name in kebab-case.</returns>
    private static string ModuleOfNamespace(string @namespace)
    {
        var segments = @namespace.Split('.');

        return Naming.Kebab(segments.Length > 1 ? segments[1] : segments[0]);
    }

    /// <summary>The computed schema fingerprint of one contract event: the SHA-256 hex of its contract name and version, its normalized fields and its CloudEvents metadata.</summary>
    /// <param name="contractEvent">The contract event being rendered.</param>
    /// <param name="contractName">The stable message contract name of the event.</param>
    /// <returns>The lowercase hex fingerprint.</returns>
    internal static string SchemaFingerprintOf(ContractEvent contractEvent, string contractName)
    {
        var fields = string.Join(";", contractEvent.Fields.Select(FieldMaterialOf));
        var material = string.Join(
            "|",
            contractName,
            "1",
            fields,
            contractEvent.EventType ?? "",
            contractEvent.Source ?? "",
            contractEvent.Subject ?? "");

        return Convert.ToHexString(Sha256.Hash(Encoding.UTF8.GetBytes(material))).ToLowerInvariant();
    }

    /// <summary>The deterministic fingerprint material of one field, including any nested object or row fields recursively.</summary>
    /// <param name="field">The field to serialize into fingerprint material.</param>
    /// <returns>The normalized field signature.</returns>
    private static string FieldMaterialOf(DomainEventsRenderer.DomainEventField field)
    {
        var head = SyncNaming.SanitizeConstName(field.Name)
            + ":"
            + field.CSharpType.Replace(" ", "", StringComparison.Ordinal);

        if (field.NestedFields is not { } nested)
        {
            return head;
        }

        return $"{head}{{{string.Join(";", nested.Select(FieldMaterialOf))}}}";
    }

    /// <summary>Adds the computed schema fingerprint constant of one contract event, separated from the member before it by one blank line.</summary>
    /// <param name="lines">The output lines to append the constant to.</param>
    /// <param name="contractEvent">The contract event being rendered.</param>
    /// <param name="contractName">The stable message contract name of the event.</param>
    private static void AddFingerprintOf(List<string> lines, ContractEvent contractEvent, string contractName)
    {
        AddBlankBefore(lines);
        lines.Add("    /// <summary>The schema fingerprint computed over the normalized fields and CloudEvents metadata of the contract event.</summary>");
        lines.Add($"    public const string SchemaFingerprint = \"{SchemaFingerprintOf(contractEvent, contractName)}\";");
    }

    /// <summary>Adds the envelope members of an integration event: its message identity, its occurrence moment, and the name it publishes, leaving out a member the payload already declares as a positional parameter.</summary>
    /// <param name="lines">The output lines to append the members to.</param>
    /// <param name="contractEvent">The contract event being rendered.</param>
    /// <param name="contractName">The stable message contract name of the event.</param>
    /// <param name="eventTypeMember">The constant member name holding the CloudEvents event type, if emitted.</param>
    /// <param name="positionalNames">The rendered positional parameter names already declared on the record.</param>
    private static void AddEnvelopeOf(List<string> lines, ContractEvent contractEvent, string contractName, string? eventTypeMember, HashSet<string> positionalNames)
    {
        if (!contractEvent.IsIntegrationEvent)
        {
            return;
        }

        var published = contractEvent.EventType is { Length: > 0 } && eventTypeMember is { Length: > 0 }
            ? eventTypeMember
            : $"\"{SyncNaming.EscapeLiteral(contractName)}\"";

        if (!positionalNames.Contains("MessageId"))
        {
            AddBlankBefore(lines);
            lines.Add("    /// <summary>The message identity the integration event carries across the boundary.</summary>");
            lines.Add("    public Guid MessageId { get; init; } = Guid.CreateVersion7();");
        }

        if (!positionalNames.Contains("OccurredAt"))
        {
            AddBlankBefore(lines);
            lines.Add("    /// <summary>The moment the integration event occurred.</summary>");
            lines.Add("    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;");
        }

        AddBlankBefore(lines);
        lines.Add("    /// <summary>The name the integration event publishes.</summary>");
        lines.Add($"    public string PublishedName => {published};");
    }

    /// <summary>Adds one blank separator line when the member about to render follows another member; the opening brace and an existing blank line take none.</summary>
    /// <param name="lines">The output lines to append the separator to.</param>
    private static void AddBlankBefore(List<string> lines)
    {
        if (lines.Count > 0 && lines[^1] is not ("{" or ""))
        {
            lines.Add("");
        }
    }

    /// <summary>Adds the CloudEvents constants of an integration event: its type, source and subject, each as one public const string, avoiding collisions with positional payload parameters.</summary>
    /// <param name="lines">The output lines to append the constants to.</param>
    /// <param name="contractEvent">The contract event being rendered.</param>
    /// <param name="taken">The positional parameter names already declared on the record.</param>
    /// <returns>The emitted constant member name for <c>EventType</c>, or null when no event type constant was emitted.</returns>
    private static string? AddConstantsOf(List<string> lines, ContractEvent contractEvent, HashSet<string> taken)
    {
        var first = true;
        string? eventTypeMember = null;

        foreach (var constant in ConstantsOf(contractEvent))
        {
            if (!first)
            {
                lines.Add("");
            }

            first = false;
            var memberName = taken.Contains(constant.Name)
                ? SyncNaming.UniqueName("Event" + constant.Name, taken)
                : constant.Name;
            taken.Add(memberName);

            if (string.Equals(constant.Name, "EventType", StringComparison.Ordinal))
            {
                eventTypeMember = memberName;
            }

            lines.Add($"    /// <summary>The {SyncNaming.EscapeXml(Naming.Kebab(constant.Name))} the integration event declares.</summary>");
            lines.Add($"    public const string {memberName} = \"{SyncNaming.EscapeLiteral(constant.Value)}\";");
        }

        if (!first)
        {
            lines.Add("");
        }

        return eventTypeMember;
    }

    /// <summary>The CloudEvents constants one integration event declares, in type, source and subject order.</summary>
    /// <param name="contractEvent">The contract event being rendered.</param>
    /// <returns>The stated constants with their member names.</returns>
    private static List<(string Name, string Value)> ConstantsOf(ContractEvent contractEvent)
    {
        var constants = new List<(string Name, string Value)>();

        if (contractEvent.EventType is { Length: > 0 } eventType)
        {
            constants.Add(("EventType", eventType));
        }

        if (contractEvent.Source is { Length: > 0 } source)
        {
            constants.Add(("Source", source));
        }

        if (contractEvent.Subject is { Length: > 0 } subject)
        {
            constants.Add(("Subject", subject));
        }

        return constants;
    }

    /// <summary>Adds the deterministic From factory of a translated contract event: it turns away a null domain event and copies every translated field by name, reading a translated money field of an integration event as its amount and currency pair and a translated identifier field of a text contract field as its identifier text.</summary>
    /// <param name="lines">The output lines to append the factory to.</param>
    /// <param name="contractEvent">The contract event being rendered, with its declared fields.</param>
    private static void AddFromFactoryOf(List<string> lines, ContractEvent contractEvent)
    {
        if (contractEvent.TranslatedFields.Count == 0 || contractEvent.DomainEventType is null)
        {
            return;
        }

        AddBlankBefore(lines);
        lines.Add($"    /// <summary>Translates a {SyncNaming.EscapeXml(contractEvent.DomainEventType)} into a {SyncNaming.EscapeXml(contractEvent.TypeName)}.</summary>");
        lines.Add("    /// <param name=\"domainEvent\">The domain event to translate.</param>");
        lines.Add($"    /// <returns>The {SyncNaming.EscapeXml(contractEvent.TypeName)} carrying the translated fields.</returns>");
        lines.Add($"    internal static {contractEvent.TypeName} From({contractEvent.DomainEventType} domainEvent)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(domainEvent);");
        lines.Add("");

        var arguments = new List<string>();

        foreach (var field in contractEvent.TranslatedFields)
        {
            var member = SyncNaming.SanitizeConstName(field);
            var declared = contractEvent.Fields.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, field, StringComparison.Ordinal)
                || string.Equals(Naming.Pascal(candidate.Name), Naming.Pascal(field), StringComparison.Ordinal));
            var typeText = declared?.CSharpType.Trim() ?? "";

            if (contractEvent.IsIntegrationEvent
                && (string.Equals(typeText, "Money", StringComparison.Ordinal)
                    || string.Equals(typeText, "Money?", StringComparison.Ordinal)))
            {
                var access = typeText.EndsWith('?') ? "?." : ".";
                arguments.Add($"domainEvent.{member}{access}Amount");
                arguments.Add($"domainEvent.{member}{access}Currency");
            }
            else if (IdentifierToTextArgumentOf(contractEvent, field, member, typeText) is { } identifierText)
            {
                arguments.Add(identifierText);
            }
            else
            {
                arguments.Add($"domainEvent.{member}");
            }
        }

        if (arguments.Count == 1)
        {
            lines.Add($"        return new {contractEvent.TypeName}({arguments[0]});");
        }
        else
        {
            lines.Add($"        return new {contractEvent.TypeName}(");

            for (var index = 0; index < arguments.Count; index++)
            {
                var comma = index + 1 < arguments.Count ? "," : ");";

                lines.Add($"            {arguments[index]}{comma}");
            }
        }

        lines.Add("    }");
    }

    /// <summary>The From-factory argument reading one translated field whose contract field type is text: a plain identifier source field reads through its text conversion, a typed identifier source field through its value text, and a nullable source field through conditional access; every other field copies plainly and reads no argument here. When the caller states no translated domain fields, an identifier-named text field reads through its text conversion with conditional access when the contract field is nullable.</summary>
    /// <param name="contractEvent">The contract event being rendered, with its translated domain fields when stated.</param>
    /// <param name="field">The translated field name as written.</param>
    /// <param name="member">The member name read on the domain event.</param>
    /// <param name="targetTypeText">The declared contract field type as written, or an empty string when no contract field declares it.</param>
    /// <returns>The identifier-text argument, or null when the field copies plainly.</returns>
    private static string? IdentifierToTextArgumentOf(
        ContractEvent contractEvent,
        string field,
        string member,
        string targetTypeText)
    {
        if (!IsTextType(targetTypeText))
        {
            return null;
        }

        if (contractEvent.TranslatedDomainFields is { } domainFields)
        {
            var source = domainFields.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, field, StringComparison.Ordinal)
                || string.Equals(Naming.Pascal(candidate.Name), Naming.Pascal(field), StringComparison.Ordinal));

            if (source is null)
            {
                return null;
            }

            var sourceType = source.CSharpType.Trim();
            var access = sourceType.EndsWith('?') ? "?." : ".";
            var simpleName = BaseTypeNameOf(sourceType);

            if (string.Equals(simpleName, "Guid", StringComparison.Ordinal))
            {
                return $"domainEvent.{member}{access}ToString()";
            }

            if (IsTypedIdentifierTypeName(simpleName))
            {
                return $"domainEvent.{member}{access}Value.ToString()";
            }

            return null;
        }

        if (member.EndsWith("Id", StringComparison.Ordinal))
        {
            var access = targetTypeText.EndsWith('?') ? "?." : ".";

            return $"domainEvent.{member}{access}ToString()";
        }

        return null;
    }

    /// <summary>Whether one declared type text names the text type, nullable or qualified or not.</summary>
    /// <param name="typeText">The declared type as written.</param>
    /// <returns>True when the type is the text type.</returns>
    private static bool IsTextType(string typeText)
    {
        var simpleName = BaseTypeNameOf(typeText);

        return string.Equals(simpleName, "string", StringComparison.Ordinal)
            || string.Equals(simpleName, "String", StringComparison.Ordinal);
    }

    /// <summary>Whether one simple type name names a typed identifier: a name ending in Id, never a collection or generic type. The plain identifier type never qualifies because it names no typed identifier.</summary>
    /// <param name="simpleName">The simple type name under test.</param>
    /// <returns>True when the type names a typed identifier carrying a value.</returns>
    private static bool IsTypedIdentifierTypeName(string simpleName) =>
        simpleName.EndsWith("Id", StringComparison.Ordinal)
        && !string.Equals(simpleName, "Guid", StringComparison.Ordinal)
        && !simpleName.Contains('<')
        && !simpleName.Contains('[');

    /// <summary>The simple name of one declared type text: its nullable marker and namespace dropped.</summary>
    /// <param name="typeText">The declared type as written.</param>
    /// <returns>The simple type name.</returns>
    private static string BaseTypeNameOf(string typeText)
    {
        var trimmed = typeText.Trim().TrimEnd('?').Trim();
        var dot = trimmed.LastIndexOf('.');

        return dot >= 0 ? trimmed[(dot + 1)..] : trimmed;
    }

    /// <summary>
    ///     Inspects non-generated C# files under the module and contracts directories via Roslyn
    ///     to verify whether a hand-written <paramref name="targetEventType" /> declares a matching
    ///     static <c>From</c> factory method directly or inside a <c>ModuleEventMapping</c> extension block.
    /// </summary>
    /// <param name="model">The built project model whose source trees may be reused.</param>
    /// <param name="moduleFolder">The owning module directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="extraModuleFolder">An optional second module directory (for example, the domain-event module).</param>
    /// <param name="targetEventType">The simple C# name of the contract event type.</param>
    /// <param name="argumentCount">The number of arguments the translator passes to <c>From(...)</c>.</param>
    /// <param name="mappingNamespace">The enclosing namespace when <c>From</c> is declared in a <c>ModuleEventMapping</c> extension block; otherwise null.</param>
    /// <returns>True when a matching static <c>From</c> method exists; otherwise false.</returns>
    internal static bool HasMatchingFromFactory(
        ProjectModel model,
        string moduleFolder,
        string? contractsFolder,
        string? extraModuleFolder,
        string targetEventType,
        int argumentCount,
        out string? mappingNamespace)
    {
        mappingNamespace = null;

        if (string.IsNullOrWhiteSpace(targetEventType))
        {
            return false;
        }

        var roots = new List<string>();
        var seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddRoot(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seenRoots.Add(full))
            {
                roots.Add(full);
            }
        }

        AddRoot(moduleFolder);
        AddRoot(contractsFolder);
        AddRoot(extraModuleFolder);

        var useCache = SyncPlan.CurrentOptions.DeletedPaths is not { Count: > 0 }
            && !SyncPlan.CurrentOptions.BypassSuppression;
        var (cache, snapshot) = GetFromFactoryCache(model, useCache);
        var rootIndexes = new List<FromFactoryRootIndex>(roots.Count);

        foreach (var root in roots)
        {
            rootIndexes.Add(cache.Roots.GetOrAdd(root, candidate => BuildFromFactoryRootIndex(cache, snapshot, candidate)));
        }

        var inspectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rootIndex in rootIndexes)
        {
            foreach (var facts in rootIndex.DiskTrees)
            {
                if (!inspectedFiles.Add(facts.FilePath))
                {
                    continue;
                }

                if (TryMatchFactory(facts.Candidates, targetEventType, argumentCount, out mappingNamespace))
                {
                    return true;
                }
            }
        }

        var sourceTrees = new List<FromFactorySourceTreeFacts>();

        foreach (var rootIndex in rootIndexes)
        {
            sourceTrees.AddRange(rootIndex.SourceTrees);
        }

        sourceTrees.Sort(static (left, right) => left.GlobalIndex.CompareTo(right.GlobalIndex));

        foreach (var sourceTree in sourceTrees)
        {
            if (!inspectedFiles.Add(sourceTree.Facts.FilePath))
            {
                continue;
            }

            if (TryMatchFactory(sourceTree.Facts.Candidates, targetEventType, argumentCount, out mappingNamespace))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The per-model From-factory cache and its normalized source-tree snapshot, held across calls unless the active build deleted paths or bypassed suppression.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="useCache">Whether the cache held on the model may be reused.</param>
    /// <returns>The cache and the snapshot built from the model's current source trees.</returns>
    private static (FromFactoryModelCache Cache, FromFactorySnapshot Snapshot) GetFromFactoryCache(ProjectModel model, bool useCache)
    {
        if (!useCache)
        {
            var fresh = new FromFactoryModelCache();

            return (fresh, EnsureFromFactorySnapshot(model, fresh));
        }

        var cache = FromFactoryCaches.GetOrCreateValue(model);

        return (cache, EnsureFromFactorySnapshot(model, cache));
    }

    /// <summary>The normalized source-tree snapshot of one model, rebuilt only when the model takes a new source-tree set or a new count.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="cache">The per-model cache holding the snapshot.</param>
    /// <returns>The snapshot of the model's source trees.</returns>
    private static FromFactorySnapshot EnsureFromFactorySnapshot(ProjectModel model, FromFactoryModelCache cache)
    {
        lock (cache.Gate)
        {
            if (cache.Snapshot is { } held
                && ReferenceEquals(held.SourceTrees, model.SourceTrees)
                && held.SourceTreeCount == model.SourceTrees.Count)
            {
                return held;
            }

            var treeLookup = new Dictionary<string, SyntaxTree>(StringComparer.OrdinalIgnoreCase);
            var sortedEntries = new List<SourceTreeEntry>(model.SourceTrees.Count);

            foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                var isFullyQualified = Path.IsPathFullyQualified(file);
                var normalized = isFullyQualified
                    ? Path.GetFullPath(file)
                    : file.Replace('/', Path.DirectorySeparatorChar);

                if (treeLookup.TryAdd(normalized, tree))
                {
                    var isGenerated = Path.GetFileName(normalized).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);
                    sortedEntries.Add(new SourceTreeEntry(normalized, tree, isFullyQualified, isGenerated, sortedEntries.Count));
                }
            }

            var snapshot = new FromFactorySnapshot(model.SourceTrees, model.SourceTrees.Count, treeLookup, sortedEntries);
            cache.Snapshot = snapshot;
            cache.Roots.Clear();
            cache.TreeCandidates.Clear();

            return snapshot;
        }
    }

    /// <summary>Scans one root once: the trees its disk walk inspects, then the model's source trees under the root that walk did not inspect.</summary>
    /// <param name="cache">The per-model cache holding the per-tree candidates.</param>
    /// <param name="snapshot">The normalized source-tree snapshot of the model.</param>
    /// <param name="root">The normalized full root path.</param>
    /// <returns>The candidate-bearing trees of the two phases, each in inspection order.</returns>
    private static FromFactoryRootIndex BuildFromFactoryRootIndex(FromFactoryModelCache cache, FromFactorySnapshot snapshot, string root)
    {
        var diskTrees = new List<FromFactoryTreeFacts>();
        var inspectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(root))
        {
            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                var full = Path.GetFullPath(file);

                if (Path.GetFileName(full).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || IsBuildOutputPath(root, full)
                    || !inspectedFiles.Add(full))
                {
                    continue;
                }

                SyntaxTree tree;

                if (snapshot.TreeLookup.TryGetValue(full, out var cachedTree))
                {
                    tree = cachedTree;
                }
                else
                {
                    string text;

                    try
                    {
                        text = File.ReadAllText(full);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        continue;
                    }

                    if (!text.Contains("From", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    tree = CSharpSyntaxTree.ParseText(text);
                }

                var candidates = CandidatesOfCached(cache, tree);

                if (candidates.Count > 0)
                {
                    diskTrees.Add(new FromFactoryTreeFacts(full, candidates));
                }
            }
        }

        var sourceTrees = new List<FromFactorySourceTreeFacts>();

        foreach (var entry in snapshot.SortedEntries)
        {
            if (entry.IsGenerated
                || !IsUnderNormalizedRoot(root, entry)
                || inspectedFiles.Contains(entry.NormalizedPath))
            {
                continue;
            }

            var candidates = CandidatesOfCached(cache, entry.Tree);

            if (candidates.Count > 0)
            {
                sourceTrees.Add(new FromFactorySourceTreeFacts(entry.GlobalIndex, new FromFactoryTreeFacts(entry.NormalizedPath, candidates)));
            }
        }

        return new FromFactoryRootIndex(diskTrees, sourceTrees);
    }

    /// <summary>The From-factory candidates of one tree, extracted once per tree per model snapshot.</summary>
    /// <param name="cache">The per-model cache holding the extracted candidates.</param>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <returns>The candidates of the tree in direct-then-extension declaration order.</returns>
    private static List<FromFactoryCandidate> CandidatesOfCached(FromFactoryModelCache cache, SyntaxTree tree)
    {
        lock (cache.Gate)
        {
            if (cache.TreeCandidates.TryGetValue(tree, out var candidates))
            {
                return candidates;
            }

            var built = CandidatesOf(tree);
            cache.TreeCandidates[tree] = built;

            return built;
        }
    }

    /// <summary>Extracts every accessible static <c>From</c> factory of one tree: direct factories in declaration order, then extension factories in declaration order.</summary>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <returns>The factory candidates the tree declares.</returns>
    private static List<FromFactoryCandidate> CandidatesOf(SyntaxTree tree)
    {
        var candidates = new List<FromFactoryCandidate>();
        var root = tree.GetRoot();

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || declaration.Identifier.ValueText.Length == 0)
            {
                continue;
            }

            foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
            {
                if (TryFromFactoryFacts(method, out var requiredCount, out var parameterCount, out var hasParams))
                {
                    candidates.Add(new FromFactoryCandidate(false, declaration.Identifier.ValueText, requiredCount, parameterCount, hasParams, MappingNamespace: null));
                }
            }
        }

        foreach (var extensionBlock in root.DescendantNodes().OfType<ExtensionBlockDeclarationSyntax>())
        {
            if (extensionBlock.Parent is not TypeDeclarationSyntax owner
                || (!string.Equals(owner.Identifier.ValueText, "ModuleEventMapping", StringComparison.Ordinal)
                    && !owner.Identifier.ValueText.EndsWith("ModuleEventMapping", StringComparison.Ordinal)))
            {
                continue;
            }

            var receiverParam = extensionBlock.ParameterList?.Parameters.FirstOrDefault();

            if (receiverParam is null)
            {
                continue;
            }

            var receiverName = receiverParam.Type is not null
                ? SimpleTypeNameOf(receiverParam.Type)
                : receiverParam.Identifier.ValueText;

            if (receiverName.Length == 0)
            {
                continue;
            }

            string? mappingNamespace = null;
            var namespaceRead = false;

            foreach (var method in extensionBlock.Members.OfType<MethodDeclarationSyntax>())
            {
                if (!TryFromFactoryFacts(method, out var requiredCount, out var parameterCount, out var hasParams))
                {
                    continue;
                }

                if (!namespaceRead)
                {
                    mappingNamespace = EnclosingNamespaceOf(extensionBlock);
                    namespaceRead = true;
                }

                candidates.Add(new FromFactoryCandidate(true, receiverName, requiredCount, parameterCount, hasParams, mappingNamespace));
            }
        }

        return candidates;
    }

    /// <summary>Whether one method is an accessible static <c>From</c> factory, with the parameter facts its matching needs.</summary>
    /// <param name="method">The method declaration to inspect.</param>
    /// <param name="requiredCount">The parameters without a default value and without the <c>params</c> modifier.</param>
    /// <param name="parameterCount">The declared parameter count.</param>
    /// <param name="hasParams">Whether the last parameter carries the <c>params</c> modifier.</param>
    /// <returns>True when the method is an accessible static <c>From</c> method; otherwise false.</returns>
    private static bool TryFromFactoryFacts(MethodDeclarationSyntax method, out int requiredCount, out int parameterCount, out bool hasParams)
    {
        requiredCount = 0;
        parameterCount = 0;
        hasParams = false;

        if (!string.Equals(method.Identifier.ValueText, "From", StringComparison.Ordinal)
            || !method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
            || method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PrivateKeyword)))
        {
            return false;
        }

        var parameters = method.ParameterList.Parameters;
        parameterCount = parameters.Count;
        hasParams = parameters.Count > 0
            && parameters[^1].Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.ParamsKeyword));

        foreach (var parameter in parameters)
        {
            if (parameter.Default is null
                && !parameter.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.ParamsKeyword)))
            {
                requiredCount++;
            }
        }

        return true;
    }

    /// <summary>Whether any candidate of one tree is a <c>From</c> factory for the target type accepting the argument count, reporting its extension namespace when it matches in an extension block.</summary>
    /// <param name="candidates">The candidates of one tree in direct-then-extension declaration order.</param>
    /// <param name="targetEventType">The simple C# name of the contract event type.</param>
    /// <param name="argumentCount">The number of arguments the translator passes to <c>From(...)</c>.</param>
    /// <param name="mappingNamespace">The enclosing namespace when the matching <c>From</c> is declared in an extension block; otherwise null.</param>
    /// <returns>True when a candidate matches; otherwise false.</returns>
    private static bool TryMatchFactory(IReadOnlyList<FromFactoryCandidate> candidates, string targetEventType, int argumentCount, out string? mappingNamespace)
    {
        mappingNamespace = null;

        foreach (var candidate in candidates)
        {
            if (!string.Equals(candidate.TypeName, targetEventType, StringComparison.Ordinal))
            {
                continue;
            }

            if (argumentCount >= candidate.RequiredCount && (candidate.HasParams || argumentCount <= candidate.ParameterCount))
            {
                mappingNamespace = candidate.IsExtension ? candidate.MappingNamespace : null;

                return true;
            }
        }

        return false;
    }

    /// <summary>Extracts the simple type name from a syntax type node, stripping namespaces and generic arguments.</summary>
    /// <param name="type">The syntax type node.</param>
    /// <returns>The simple type identifier, or an empty string.</returns>
    private static string SimpleTypeNameOf(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleTypeNameOf(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleTypeNameOf(alias.Name),
        _ => "",
    };

    /// <summary>Returns the dotted namespace enclosing <paramref name="node" />, or null when none wraps it.</summary>
    /// <param name="node">The syntax node to inspect.</param>
    /// <returns>The enclosing namespace text, or null.</returns>
    private static string? EnclosingNamespaceOf(SyntaxNode node)
    {
        var parts = node.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .Select(space => space.Name.ToString())
            .Reverse()
            .Where(part => part.Length > 0)
            .ToList();

        return parts.Count > 0 ? string.Join('.', parts) : null;
    }

    /// <summary>Whether <paramref name="file" /> lies under a <c>bin</c> or <c>obj</c> directory beneath <paramref name="root" />.</summary>
    /// <param name="root">The root directory path.</param>
    /// <param name="file">The full file path.</param>
    /// <returns>True when inside <c>bin</c> or <c>obj</c>; otherwise false.</returns>
    private static bool IsBuildOutputPath(string root, string file) =>
        Path.GetRelativePath(root, file)
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a normalized source entry sits under a normalized root directory.</summary>
    /// <param name="root">The normalized root directory path.</param>
    /// <param name="entry">The normalized source entry to test.</param>
    /// <returns>True when <paramref name="entry" /> is inside <paramref name="root" />; otherwise false.</returns>
    private static bool IsUnderNormalizedRoot(string root, SourceTreeEntry entry)
    {
        if (!entry.IsFullyQualified)
        {
            return false;
        }

        var normalizedRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return entry.NormalizedPath.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>The contract event part of the sync plan: collects one generated contract event file per module-event and integration-event record.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated module and integration contract event files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectContractEvents(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        var emittedWireNames = new Dictionary<string, string>(StringComparer.Ordinal);
        CollectModuleEvents(model, target, files, emittedWireNames);
        CollectIntegrationEvents(model, target, files, emittedWireNames);
    }

    /// <summary>Adds the standalone payload record files of one contract event beside its event file, in traversal order, skipping a payload record a hand-written file in the same folder already defines, by file name of its type or by a top-level type declaration of its name in any non-generated file there, unless suppression is bypassed or that file was deleted in the active adoption pass.</summary>
    /// <param name="contractEvent">The contract event whose nested payload records are added.</param>
    /// <param name="folder">The Contracts Events folder holding the event file and its payload files.</param>
    /// <param name="eventNamespace">The C# namespace of the event record and its payload records.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    private static void AddPayloadFiles(
        ContractEventsRenderer.ContractEvent contractEvent,
        string folder,
        string eventNamespace,
        ProjectModel model,
        SyncTarget target,
        List<SyncedFile> files)
    {
        var payloads = ContractEventsRenderer.PayloadFilesOf(contractEvent, eventNamespace, model, target);
        var suppressedPayloads = CurrentOptions.BypassSuppression
            ? new HashSet<string>(StringComparer.Ordinal)
            : HandWrittenContractPayloadSuppressorsOf(folder, payloads.Select(payload => payload.TypeName));

        foreach (var payload in payloads)
        {
            var handWrittenPath = Path.Combine(folder, payload.TypeName + ".cs");

            if (!CurrentOptions.BypassSuppression
                && ((File.Exists(handWrittenPath) && !IsDeletedPath(handWrittenPath))
                    || suppressedPayloads.Contains(payload.TypeName)))
            {
                continue;
            }

            files.Add(new SyncedFile(
                Path.Combine(folder, payload.TypeName + ".generated.cs"),
                payload.Content));
        }
    }

    /// <summary>The standalone payload type names a hand-written non-generated file in the folder declares, keyed by type name: generated files from an earlier sync are the standard itself, not an override, and files deleted in the active adoption pass never suppress.</summary>
    /// <param name="folder">The Contracts Events folder holding the event file and its payload files.</param>
    /// <param name="payloadTypeNames">The standalone payload type names the generated files declare.</param>
    /// <returns>The payload type names a hand-written file in the folder declares; empty when no hand-written file declares a watched payload type.</returns>
    private static HashSet<string> HandWrittenContractPayloadSuppressorsOf(string folder, IEnumerable<string> payloadTypeNames)
    {
        var suppressed = new HashSet<string>(StringComparer.Ordinal);

        if (!Directory.Exists(folder))
        {
            return suppressed;
        }

        var watched = new HashSet<string>(payloadTypeNames, StringComparer.Ordinal);

        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.TopDirectoryOnly)
                         .OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                    || IsDeletedPath(file))
                {
                    continue;
                }

                suppressed.UnionWith(DeclaredContractPayloadTypesOf(file, watched));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        return suppressed;
    }

    /// <summary>Every watched top-level payload type one hand-written file declares, or an empty set when the file declares no watched payload type or cannot be read.</summary>
    /// <param name="file">The hand-written file to read.</param>
    /// <param name="watched">The standalone payload type names the generated files declare.</param>
    /// <returns>The watched payload type names the file declares at its top level.</returns>
    private static HashSet<string> DeclaredContractPayloadTypesOf(string file, HashSet<string> watched)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return declared;
        }

        foreach (var declaration in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || !watched.Contains(declaration.Identifier.ValueText))
            {
                continue;
            }

            declared.Add(declaration.Identifier.ValueText);
        }

        return declared;
    }

    /// <summary>Collects the generated module event files of the target module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedWireNames">The wire names already claimed across module and integration events, by claiming record identifier.</param>
    private static void CollectModuleEvents(ProjectModel model, SyncTarget target, List<SyncedFile> files, Dictionary<string, string> emittedWireNames)
    {
        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.ModuleEvent && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home ?? name;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var translates = record.Field(RecordFields.Translates);
            DomainEventsRenderer.DomainEventField[] domainFields = [];
            string? aggregate = null;
            string? defaultDomainEventType = null;
            string? domainEventType = null;
            string? domainEventNamespace = null;
            Record? domainEvent = null;

            if (translates is not null
                && model.ById.TryGetValue(translates, out domainEvent)
                && Identifiers.TrySplit(translates, out _, out var eventHome, out var eventName)
                && eventHome is { Length: > 0 }
                && eventName.Length > 0)
            {
                aggregate = eventHome;
                defaultDomainEventType = DomainEventsRenderer.TypeNameOf(eventHome, eventName);
                (domainEventType, domainEventNamespace, domainFields) = ResolveTranslatedDomainEvent(
                    model,
                    target,
                    module,
                    moduleNamespace,
                    domainEvent,
                    translates,
                    eventHome,
                    eventName);
            }

            var typeName = aggregate is not null && defaultDomainEventType is not null
                ? SyncNaming.ModulePascal(aggregate) + SyncNaming.ModulePascal(NameSegmentOf(defaultDomainEventType, aggregate)) + "ModuleEvent"
                : SyncNaming.ModulePascal(name) + "ModuleEvent";
            var (listed, fields) = ModuleFieldsOf(record, domainFields, typeName);
            var translated = domainEvent is not null && listed.Count > 0
                && listed.All(fieldName => domainFields.Any(field => SameField(field.Name, fieldName)))
                ? listed
                : [];
            var plural = Naming.PluralPascal(aggregate ?? name);
            var moduleFolder = ResolveDotnetFolder(model.Config.Root, target, module);
            var separateContracts = HasSeparateContractsProject(moduleFolder);
            var contractsFolder = ResolveContractsFolder(moduleFolder);
            fields = ResolveCrossModuleContractFields(model, target, module, contractsFolder, fields);
            var eventNamespace = moduleNamespace + ".Contracts." + plural + ".Events";
            var folder = Path.Combine(
                contractsFolder,
                plural,
                "Events");

            var contractEvent = new ContractEventsRenderer.ContractEvent(
                record.Id,
                typeName,
                record.Field(RecordFields.Summary) ?? record.Title,
                fields,
                null,
                null,
                null,
                !separateContracts && translated.Count > 0 ? domainEventType : null,
                !separateContracts && translated.Count > 0 ? domainEventNamespace : null,
                separateContracts ? [] : translated,
                IsIntegrationEvent: false,
                TranslatedDomainFields: domainFields);

            var wireName = ContractEventsRenderer.ContractNameOf(contractEvent, eventNamespace);

            if (!ContractEventsRenderer.RegisterWireName(
                    emittedWireNames,
                    wireName,
                    record.Id))
            {
                continue;
            }

            if (!CurrentOptions.BypassSuppression
                && FindDeclaredContractEvent(model, moduleFolder, contractsFolder, record.Id) is not null)
            {
                continue;
            }

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{typeName}.generated.cs"),
                ContractEventsRenderer.RenderDotnet(contractEvent, eventNamespace, model, target)));
            AddPayloadFiles(contractEvent, folder, eventNamespace, model, target, files);
        }
    }

    /// <summary>Collects the generated integration event files of the target module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="emittedWireNames">The wire names already claimed across module and integration events, by claiming record identifier.</param>
    private static void CollectIntegrationEvents(ProjectModel model, SyncTarget target, List<SyncedFile> files, Dictionary<string, string> emittedWireNames)
    {
        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.IntegrationEvent && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var translates = record.Field(RecordFields.Translates);
            Record? domainEvent = null;
            string? aggregate = null;
            string? eventName = null;
            string? domainEventType = null;
            string? domainEventNamespace = null;
            DomainEventsRenderer.DomainEventField[] domainFields = [];

            if (translates is not null
                && model.ById.TryGetValue(translates, out domainEvent)
                && Identifiers.TrySplit(translates, out _, out var eventHome, out var parsedEventName)
                && eventHome is { Length: > 0 }
                && parsedEventName.Length > 0)
            {
                aggregate = eventHome;
                eventName = parsedEventName;
            }

            var module = record.Module ?? domainEvent?.Module ?? home ?? name;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);

            if (domainEvent is not null && aggregate is not null && eventName is not null)
            {
                (domainEventType, domainEventNamespace, domainFields) = ResolveTranslatedDomainEvent(
                    model,
                    target,
                    module,
                    moduleNamespace,
                    domainEvent,
                    translates!,
                    aggregate,
                    eventName);
            }

            var typeName = SyncNaming.ModulePascal(name) + "IntegrationEvent";
            var fields = NullableFieldsOf(record.Objects(RecordFields.Fields), DomainEventsRenderer.FieldsOf(record.Objects(RecordFields.Fields), typeName));
            var translated = domainEvent is not null && fields.Count > 0
                && fields.All(field => domainFields.Any(domain => SameField(domain.Name, field.Name)))
                ? fields.Select(field => field.Name).ToList()
                : [];
            var plural = Naming.PluralPascal(aggregate ?? name);
            var moduleFolder = ResolveDotnetFolder(model.Config.Root, target, module);
            var separateContracts = HasSeparateContractsProject(moduleFolder);
            var contractsFolder = ResolveContractsFolder(moduleFolder);
            fields = ResolveCrossModuleContractFields(model, target, module, contractsFolder, fields);
            var eventNamespace = moduleNamespace + ".Contracts." + plural + ".Events";
            var folder = Path.Combine(
                contractsFolder,
                plural,
                "Events");

            var contractEvent = new ContractEventsRenderer.ContractEvent(
                record.Id,
                typeName,
                record.Field(RecordFields.Summary) ?? record.Title,
                fields,
                record.Field(RecordFields.EventType),
                record.Field(RecordFields.Source),
                record.Field(RecordFields.Subject),
                !separateContracts && translated.Count > 0 ? domainEventType : null,
                !separateContracts && translated.Count > 0 ? domainEventNamespace : null,
                separateContracts ? [] : translated,
                IsIntegrationEvent: true,
                TranslatedDomainFields: domainFields);

            var wireName = ContractEventsRenderer.ContractNameOf(contractEvent, eventNamespace);

            if (!ContractEventsRenderer.RegisterWireName(
                    emittedWireNames,
                    wireName,
                    record.Id))
            {
                continue;
            }

            if (!CurrentOptions.BypassSuppression
                && FindDeclaredContractEvent(model, moduleFolder, contractsFolder, record.Id) is not null)
            {
                continue;
            }

            files.Add(new SyncedFile(
                Path.Combine(folder, $"{typeName}.generated.cs"),
                ContractEventsRenderer.RenderDotnet(contractEvent, eventNamespace, model, target)));
            AddPayloadFiles(contractEvent, folder, eventNamespace, model, target, files);
        }
    }

    /// <summary>Resolves the C# type, namespace, and fields of a translated domain event.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="contractTarget">The contract-events sync target.</param>
    /// <param name="contractModule">The contract event's owning module.</param>
    /// <param name="contractModuleNamespace">The contract event's module namespace.</param>
    /// <param name="domainEvent">The translated domain-event record.</param>
    /// <param name="domainEventId">The domain-event record identifier.</param>
    /// <param name="aggregate">The aggregate name segment in kebab-case.</param>
    /// <param name="eventName">The event name segment in kebab-case.</param>
    /// <returns>The resolved domain-event C# type name, namespace, and typed fields.</returns>
    private static (string TypeName, string Namespace, DomainEventsRenderer.DomainEventField[] Fields) ResolveTranslatedDomainEvent(
        ProjectModel model,
        SyncTarget contractTarget,
        string contractModule,
        string contractModuleNamespace,
        Record domainEvent,
        string domainEventId,
        string aggregate,
        string eventName)
    {
        var domainModule = domainEvent.Module ?? contractModule;
        var domainTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "domain-events" && item.Stack == "dotnet");
        var domainModuleFolder = ResolveDotnetFolder(model.Config.Root, domainTarget ?? contractTarget, domainModule);
        var fallbackDomainNs = (domainTarget is not null
            ? SyncNaming.ResolveModule(domainTarget.Namespace, domainModule)
            : contractModuleNamespace.Split('.')[0] + "." + SyncNaming.ModulePascal(domainModule))
            + ".Domain." + Naming.PluralPascal(aggregate) + ".Events";
        var (domainEventType, domainEventNamespace) = ResolveDomainEventType(
            model,
            domainModuleFolder,
            domainEventId,
            aggregate,
            eventName,
            fallbackDomainNs);
        var domainFields = DomainEventsRenderer.FieldsOf(domainEvent.Objects(RecordFields.Fields), domainEventType).ToArray();

        return (domainEventType, domainEventNamespace, domainFields);
    }

    /// <summary>Returns the event name segment of one domain event type name: the type name without its aggregate prefix and DomainEvent suffix.</summary>
    /// <param name="domainEventType">The domain event type name.</param>
    /// <param name="aggregate">The aggregate name in kebab-case.</param>
    /// <returns>The event name segment in kebab-case.</returns>
    private static string NameSegmentOf(string domainEventType, string aggregate)
    {
        var prefix = SyncNaming.ModulePascal(aggregate);
        var tail = domainEventType.StartsWith(prefix, StringComparison.Ordinal) ? domainEventType[prefix.Length..] : domainEventType;

        return tail.EndsWith("DomainEvent", StringComparison.Ordinal) ? tail[..^"DomainEvent".Length] : tail;
    }

    /// <summary>Whether two field names name the same field, by exact text or by PascalCase form.</summary>
    /// <param name="left">The first field name.</param>
    /// <param name="right">The second field name.</param>
    /// <returns>True when the names match.</returns>
    private static bool SameField(string left, string right) =>
        string.Equals(left, right, StringComparison.Ordinal)
        || string.Equals(Naming.Pascal(left), Naming.Pascal(right), StringComparison.Ordinal);

    /// <summary>The carried fields of one module event record, in declaration order: a name entry takes the typed field of the domain event it names, or a string field when none matches, and a typed entry takes its declared type.</summary>
    /// <param name="record">The module event record.</param>
    /// <param name="domainFields">The typed fields of the domain event the record translates.</param>
    /// <param name="typeName">The module event type name, qualifying its nested field records.</param>
    /// <returns>The carried field names and their typed fields, in declaration order.</returns>
    private static (List<string> Listed, List<DomainEventsRenderer.DomainEventField> Fields) ModuleFieldsOf(
        Record record,
        DomainEventsRenderer.DomainEventField[] domainFields,
        string typeName)
    {
        var listed = new List<string>();
        var fields = new List<DomainEventsRenderer.DomainEventField>();

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Fields, out var entries)
            || entries.ValueKind != JsonValueKind.Array)
        {
            return (listed, fields);
        }

        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } fieldName)
            {
                listed.Add(fieldName);
                fields.Add(domainFields.FirstOrDefault(field => SameField(field.Name, fieldName))
                    ?? new DomainEventsRenderer.DomainEventField(fieldName, "string"));
            }
            else if (entry.ValueKind == JsonValueKind.Object)
            {
                foreach (var typed in DomainEventsRenderer.FieldsOf([entry], typeName))
                {
                    listed.Add(typed.Name);
                    fields.Add(NullableFieldOf(entry, typed));
                }
            }
        }

        return (listed, fields);
    }

    /// <summary>The typed fields with a nullable marker on every field and nested child field its node marks not required and its rendered type does not already carry one.</summary>
    /// <param name="nodes">The field nodes as written, in record order.</param>
    /// <param name="fields">The typed fields the nodes rendered as, in record order.</param>
    /// <returns>The typed fields, with optional fields and optional nested fields nullable.</returns>
    private static List<DomainEventsRenderer.DomainEventField> NullableFieldsOf(
        IReadOnlyList<JsonElement> nodes,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields)
    {
        var byName = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (EntryText(node, RecordFields.Name) is { Length: > 0 } name)
            {
                byName.TryAdd(name, node);
            }
        }

        var result = new List<DomainEventsRenderer.DomainEventField>(fields.Count);

        foreach (var field in fields)
        {
            result.Add(byName.TryGetValue(field.Name, out var node)
                ? NullableFieldOf(node, field)
                : field);
        }

        return result;
    }

    /// <summary>One typed field with a nullable marker when its node marks it not required and its rendered type carries none, recursing into any nested object or list-row fields.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="field">The typed field the node rendered as.</param>
    /// <returns>The typed field, nullable when the node marks it optional.</returns>
    private static DomainEventsRenderer.DomainEventField NullableFieldOf(JsonElement node, DomainEventsRenderer.DomainEventField field)
    {
        var nested = field.NestedFields is not null
            ? NullableFieldsOf(NestedNodesOf(node), field.NestedFields)
            : null;
        var csharpType = node.TryGetProperty(RecordFields.Required, out var required)
            && required.ValueKind == JsonValueKind.False
            && !field.CSharpType.EndsWith('?')
                ? field.CSharpType + "?"
                : field.CSharpType;

        return field with
        {
            CSharpType = csharpType,
            NestedFields = nested,
        };
    }

    /// <summary>The nested field nodes of an object node or a list item node, or an empty list when none are declared.</summary>
    /// <param name="node">The parent field node.</param>
    /// <returns>The child field nodes in declaration order.</returns>
    private static List<JsonElement> NestedNodesOf(JsonElement node)
    {
        var type = EntryText(node, RecordFields.Type);

        if (type == "object")
        {
            return ChildFieldNodesOf(node);
        }

        if (type == "list"
            && node.TryGetProperty(RecordFields.Items, out var items)
            && items.ValueKind == JsonValueKind.Object)
        {
            return ChildFieldNodesOf(items);
        }

        return [];
    }

    /// <summary>The object entries in the <c>fields</c> array of one node, or an empty list when absent.</summary>
    /// <param name="node">The JSON object carrying a <c>fields</c> array.</param>
    /// <returns>The child object elements.</returns>
    private static List<JsonElement> ChildFieldNodesOf(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var children = new List<JsonElement>();

        foreach (var entry in fields.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Object)
            {
                children.Add(entry);
            }
        }

        return children;
    }

    /// <summary>
    ///     When a separate <c>{Module}.Contracts</c> project file exists on disk, downgrades
    ///     any cross-module typed ID whose target <c>.Contracts</c> project is not referenced
    ///     by <c>&lt;ProjectReference&gt;</c> to its underlying scalar type (<c>Guid</c> or
    ///     <c>string</c>) so generated contracts compile without circular project references.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="contractsFolder">The resolved Contracts folder of the owning module.</param>
    /// <param name="fields">The contract event fields to resolve.</param>
    /// <returns>The resolved fields, recursively including nested object and list row fields.</returns>
    private static List<DomainEventsRenderer.DomainEventField> ResolveCrossModuleContractFields(
        ProjectModel model,
        SyncTarget target,
        string module,
        string contractsFolder,
        List<DomainEventsRenderer.DomainEventField> fields)
    {
        var contractsRefs = ReferencedProjectsOf(contractsFolder);

        if (contractsRefs is null)
        {
            return fields;
        }

        DomainEventsRenderer.DomainEventField ResolveField(DomainEventsRenderer.DomainEventField field)
        {
            var nested = field.NestedFields is not null
                ? field.NestedFields.Select(ResolveField).ToList()
                : null;

            if (!SyncNaming.TrySplitAggregateIdentifies(field.Identifies, out var targetModule, out var aggName))
            {
                return nested is not null ? field with { NestedFields = nested } : field;
            }

            if (targetModule is null)
            {
                var bare = SyncNaming.StripFragment(field.Identifies!);
                targetModule = model.Records
                    .FirstOrDefault(record => record.Type == RecordTypes.Aggregate
                        && string.Equals(record.Id, bare, StringComparison.Ordinal))
                    ?.Module;
            }

            if (targetModule is not { Length: > 0 }
                || string.Equals(targetModule, module, StringComparison.Ordinal))
            {
                return nested is not null ? field with { NestedFields = nested } : field;
            }

            var idTypeName = SyncNaming.ModulePascal(aggName) + "Id";

            if (!HoldsFieldType(field.CSharpType, idTypeName))
            {
                return nested is not null ? field with { NestedFields = nested } : field;
            }

            var targetModuleFolder = ResolveDotnetFolder(model.Config.Root, target, targetModule);
            var targetContractsFolder = ResolveContractsFolder(targetModuleFolder);

            if (IsCrossModuleContractsReferenced(contractsRefs.Value, targetModule, targetModuleFolder, targetContractsFolder))
            {
                return nested is not null ? field with { NestedFields = nested } : field;
            }

            var scalarType = UnderlyingIdScalarType(model, targetModuleFolder, targetContractsFolder, idTypeName);
            var replacedType = Regex.Replace(field.CSharpType, $@"\b{Regex.Escape(idTypeName)}\b", scalarType);

            return field with
            {
                CSharpType = replacedType,
                Identifies = null,
                NestedFields = nested,
            };
        }

        return fields.Select(ResolveField).ToList();
    }

    /// <summary>Whether <paramref name="contractsRefs" /> references the target module's Contracts project.</summary>
    /// <param name="contractsRefs">The resolved project references of the owning module's Contracts project.</param>
    /// <param name="targetModule">The target module name in kebab-case.</param>
    /// <param name="targetModuleFolder">The resolved module folder of the target module.</param>
    /// <param name="targetContractsFolder">The resolved Contracts folder of the target module.</param>
    /// <returns>True when the target module's Contracts project is referenced; otherwise false.</returns>
    private static bool IsCrossModuleContractsReferenced(
        (HashSet<string> Directories, HashSet<string> ProjectNames) contractsRefs,
        string targetModule,
        string targetModuleFolder,
        string targetContractsFolder)
    {
        var normalizedContracts = targetContractsFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedModule = targetModuleFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (contractsRefs.Directories.Contains(normalizedContracts)
            || contractsRefs.Directories.Contains(normalizedModule))
        {
            return true;
        }

        var targetModulePascal = SyncNaming.ModulePascal(targetModule);

        return contractsRefs.ProjectNames.Any(projectName =>
            projectName.Equals($"{targetModulePascal}.Contracts", StringComparison.OrdinalIgnoreCase)
            || projectName.EndsWith($".{targetModulePascal}.Contracts", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Inspects any declared <c>{Aggregate}Id</c> type in the target module to determine whether it wraps <c>string</c> or <c>Guid</c>.</summary>
    /// <param name="model">The built project model holding source syntax trees.</param>
    /// <param name="targetModuleFolder">The target module directory.</param>
    /// <param name="targetContractsFolder">The target module's Contracts directory.</param>
    /// <param name="idTypeName">The typed identifier C# name to inspect.</param>
    /// <returns><c>string</c> when the typed identifier wraps a string value; otherwise <c>Guid</c>.</returns>
    private static string UnderlyingIdScalarType(
        ProjectModel model,
        string targetModuleFolder,
        string targetContractsFolder,
        string idTypeName)
    {
        string? ScalarFromTree(SyntaxTree tree)
        {
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax
                    || !string.Equals(declaration.Identifier.ValueText, idTypeName, StringComparison.Ordinal))
                {
                    continue;
                }

                var paramType = declaration.ParameterList?.Parameters.FirstOrDefault()?.Type?.ToString().Trim();

                if (paramType is "string" or "String" or "System.String")
                {
                    return "string";
                }

                var valueProperty = declaration.Members
                    .OfType<PropertyDeclarationSyntax>()
                    .FirstOrDefault(prop => string.Equals(prop.Identifier.ValueText, "Value", StringComparison.Ordinal));
                var propType = valueProperty?.Type.ToString().Trim();

                if (propType is "string" or "String" or "System.String")
                {
                    return "string";
                }
            }

            return null;
        }

        foreach (var tree in model.SourceTrees.Values)
        {
            if (ScalarFromTree(tree) is { } scalar)
            {
                return scalar;
            }
        }

        foreach (var root in new[] { targetContractsFolder, targetModuleFolder })
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                var relative = Path.GetRelativePath(root, file);

                if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (!text.Contains(idTypeName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (ScalarFromTree(CSharpSyntaxTree.ParseText(text)) is { } scalar)
                {
                    return scalar;
                }
            }
        }

        return "Guid";
    }
}
#pragma warning restore SA1402
