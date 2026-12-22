using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the domain event of every domain event the records declare: one sealed
///     non-partial class per event, carrying the typed fields its record states and
///     the <c>implements</c> mark of its record identifier beside it. Every object
///     field and every multi-field list row renders as its own standalone top-level
///     sealed class in the same Events folder and namespace, named from the event
///     type and its field path, so no generated file declares a nested type.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class DomainEventsRenderer
{
    /// <summary>One typed field a domain event record declares: its name as written, the C# type it renders as, the record it identifies when it identifies one, and the nested record it carries when it is an object or a list of rows.</summary>
    /// <param name="Name">The field name as the record writes it, such as expenseId.</param>
    /// <param name="CSharpType">The C# type the field renders as, such as ExpenseId or Guid.</param>
    /// <param name="Identifies">The identifies value behind a typed identifier field, or null when the field identifies nothing.</param>
    /// <param name="NestedFields">The fields of the nested record an object field or a multi-field list row carries, or null when the field carries no nested record.</param>
    /// <param name="NestedTypeName">The name of the record the field carries: its simple nested name, such as Address or LineRow, in nested mode, or its standalone top-level name in standalone mode, or null.</param>
    /// <param name="Meaning">The meaning the field record states for the nested record, or null.</param>
    public sealed record DomainEventField(
        string Name,
        string CSharpType,
        string? Identifies = null,
        IReadOnlyList<DomainEventField>? NestedFields = null,
        string? NestedTypeName = null,
        string? Meaning = null);

    /// <summary>The C# type name of one domain event: the aggregate name and the event name in PascalCase with the DomainEvent suffix, such as ExpenseSubmittedDomainEvent.</summary>
    /// <param name="aggregate">The aggregate name in kebab-case, the home segment of the event identifier.</param>
    /// <param name="eventName">The event name in kebab-case, the name segment of the event identifier.</param>
    /// <returns>The domain event type name.</returns>
    public static string TypeNameOf(string aggregate, string eventName) =>
        SyncNaming.AppendSuffixOnce(
            SyncNaming.JoinPascalNames(SyncNaming.ModulePascal(aggregate), SyncNaming.ModulePascal(eventName)),
            "DomainEvent");

    /// <summary>
    ///     Renders one domain event as C#: an internal sealed class implementing
    ///     <c>IDomainEvent</c>, with an explicit constructor holding one documented
    ///     parameter per declared field in record order and one documented
    ///     <c>{ get; init; }</c> property per field. An object field or a list of
    ///     multi-field rows renders with the standalone top-level payload class type
    ///     its field path names, such as <c>LoanBorrowedDomainEventBorrower</c>; the
    ///     payload class itself is rendered in its own generated file by
    ///     <see cref="RenderStandalonePayloadDotnet" />.
    /// </summary>
    /// <param name="eventId">The domain event identifier, such as domain-event/expense.submitted.</param>
    /// <param name="aggregate">The aggregate name in kebab-case, the home segment of the event identifier.</param>
    /// <param name="eventName">The event name in kebab-case, the name segment of the event identifier.</param>
    /// <param name="meaning">The event meaning the record states.</param>
    /// <param name="fields">The typed fields the event record declares, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Domain and Events folders.</param>
    /// <param name="model">The built project model holding sync targets and aggregate records, or null to use Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(
        string eventId,
        string aggregate,
        string eventName,
        string meaning,
        IReadOnlyList<DomainEventField> fields,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null)
    {
        var typeName = TypeNameOf(aggregate, eventName);
        var summary = meaning.Length > 0 ? meaning : $"The {Humanized(eventName)} domain event.";
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            typeName,
            summary,
            [SyncNaming.ImplementsLine(eventId)],
            PropertiesOf(fields),
            BaseTypes: ["IDomainEvent"]));

        var root = @namespace.Split('.')[0];
        var candidates = new List<string> { root + ".Kernel.Domain" };
        candidates.AddRange(DirectFieldUsingsOf(fields, @namespace, model, target));
        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', classLines), @namespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());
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
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>
    ///     Renders one standalone payload class of a domain event as C#: an internal
    ///     sealed class with an explicit constructor holding one documented parameter
    ///     per payload field in record order and one documented
    ///     <c>{ get; init; }</c> property per payload field, in the event namespace
    ///     and in its own generated file, carrying the <c>#payload</c> trace mark of
    ///     the parent domain event record when that record is stated. A payload
    ///     field that itself carries a payload renders with the standalone class
    ///     its field path names; this file declares no nested type.
    /// </summary>
    /// <param name="field">The field carrying the payload class: its standalone type name, its meaning, and its payload fields.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Domain and Events folders.</param>
    /// <param name="model">The built project model holding sync targets and aggregate records, or null to use Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <param name="recordId">The parent domain event identifier, such as domain-event/banking.bank-statement-imported, or null when unstated.</param>
    /// <param name="eventTypeName">The parent domain event type name used in a composed payload summary, or null to derive it from the record identifier or the payload type name.</param>
    /// <returns>The file text with LF line endings.</returns>
    /// <exception cref="ArgumentException">The field carries no payload record.</exception>
    public static string RenderStandalonePayloadDotnet(
        DomainEventField field,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null,
        string? recordId = null,
        string? eventTypeName = null)
    {
        if (field.NestedFields is null || field.NestedTypeName is not { Length: > 0 })
        {
            throw new ArgumentException("The field carries no payload record.", nameof(field));
        }

        var typeName = field.NestedTypeName;
        var children = field.NestedFields;
        var summary = PayloadSummaryOf(field, typeName, recordId, eventTypeName);
        IReadOnlyList<string> traceMarks = recordId is { Length: > 0 }
            ? [SyncNaming.ImplementsLine(recordId, "payload")]
            : [];
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            typeName,
            summary,
            traceMarks,
            PropertiesOf(children)));

        var candidates = DirectFieldUsingsOf(children, @namespace, model, target);
        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', classLines), @namespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());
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
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>The documented properties of one generated data class: one property per field in field order, each property name deduped among its siblings, each constructor parameter in camelCase, and each meaning taken from the field or composed from its humanized name when the field states none.</summary>
    /// <param name="fields">The typed fields the class carries, in record order.</param>
    /// <returns>The data class properties, in field order.</returns>
    private static List<SyncNaming.DataClassProperty> PropertiesOf(IReadOnlyList<DomainEventField> fields)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var properties = new List<SyncNaming.DataClassProperty>(fields.Count);

        foreach (var field in fields)
        {
            var propertyName = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
            var parameterName = SyncNaming.Camel(propertyName);
            if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
            {
                parameterName = "_" + parameterName;
            }

            parameterName = SyncNaming.EscapeIdentifier(parameterName);
            var meaning = field.Meaning is { Length: > 0 } fieldMeaning
                ? fieldMeaning
                : $"The {Humanized(field.Name)}.";
            properties.Add(new SyncNaming.DataClassProperty(
                propertyName,
                parameterName,
                field.CSharpType,
                meaning));
        }

        return properties;
    }

    /// <summary>The summary of one standalone payload class: the meaning its field states, or a composed sentence naming its singular field entry and the domain event carrying it when the field states no meaning.</summary>
    /// <param name="field">The field carrying the payload class.</param>
    /// <param name="payloadTypeName">The standalone payload type name.</param>
    /// <param name="recordId">The parent domain event identifier, or null when unstated.</param>
    /// <param name="eventTypeName">The parent domain event type name, or null to derive it.</param>
    /// <returns>The payload summary text.</returns>
    private static string PayloadSummaryOf(
        DomainEventField field,
        string payloadTypeName,
        string? recordId,
        string? eventTypeName)
    {
        if (field.Meaning is { Length: > 0 } meaning)
        {
            return meaning;
        }

        var carriedBy = eventTypeName is { Length: > 0 } stated
            ? stated
            : EventTypeNameOfRecord(recordId) ?? EventTypeNameOfPayload(payloadTypeName);
        return $"One {HumanizedSingular(field.Name)} entry carried by {carriedBy}.";
    }

    /// <summary>The domain event type name of a domain event record identifier, or null when the identifier names no event.</summary>
    /// <param name="recordId">The domain event record identifier, or null.</param>
    /// <returns>The domain event type name, or null.</returns>
    private static string? EventTypeNameOfRecord(string? recordId)
    {
        if (recordId is not { Length: > 0 }
            || !Identifiers.TrySplit(recordId, out _, out var aggregate, out var eventName)
            || aggregate is null
            || eventName.Length == 0)
        {
            return null;
        }

        return TypeNameOf(aggregate, eventName);
    }

    /// <summary>The domain event type name a standalone payload type name extends, as the text up to and including its DomainEvent segment, or the whole payload type name when it holds none.</summary>
    /// <param name="payloadTypeName">The standalone payload type name.</param>
    /// <returns>The domain event type name text.</returns>
    private static string EventTypeNameOfPayload(string payloadTypeName)
    {
        var index = payloadTypeName.IndexOf("DomainEvent", StringComparison.Ordinal);
        return index >= 0 ? payloadTypeName[..(index + "DomainEvent".Length)] : payloadTypeName;
    }

    /// <summary>The field name as spaced lowercase words, such as kept line for keptLines, or value when no word survives.</summary>
    /// <param name="name">The field or event name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string Humanized(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>The singular field name as spaced lowercase words, such as kept line for keptLines, or value when no word survives.</summary>
    /// <param name="name">The list field name as written.</param>
    /// <returns>The humanized singular name text.</returns>
    private static string HumanizedSingular(string name) => Humanized(SyncNaming.Singular(name));

    /// <summary>The payload-carrying fields of a set of standalone domain event fields, in depth-first field order: each payload field before the payload fields it carries.</summary>
    /// <param name="fields">The standalone typed fields of one domain event.</param>
    /// <returns>The payload fields, each naming the standalone record its own generated file declares.</returns>
    internal static List<DomainEventField> StandalonePayloadsOf(IReadOnlyList<DomainEventField> fields)
    {
        var payloads = new List<DomainEventField>();

        foreach (var field in fields)
        {
            if (field.NestedFields is null)
            {
                continue;
            }

            payloads.Add(field);
            payloads.AddRange(StandalonePayloadsOf(field.NestedFields));
        }

        return payloads;
    }

    /// <summary>The using namespaces the direct field types of one record need, in sorted order: a nested payload field contributes only its own rendered type, so the usings of the payload fields it carries stay in the payload files that use them.</summary>
    /// <param name="fields">The typed fields one generated record carries directly.</param>
    /// <param name="namespace">The C# namespace of the synced record, whose root segment names the Kernel.</param>
    /// <param name="model">The built project model holding sync targets and aggregate records, or null to use Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static List<string> DirectFieldUsingsOf(
        IReadOnlyList<DomainEventField> fields,
        string @namespace,
        ProjectModel? model,
        SyncTarget? target)
    {
        var direct = fields
            .Select(field => field.NestedFields is null ? field : field with { NestedFields = null })
            .ToList();

        return model is not null
            ? SyncPlan.FieldUsingsOf(direct, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(direct, @namespace);
    }

    /// <summary>The typed fields of the domain event field nodes, qualified by the record holding them: a scalar field as <see cref="FieldTypeOf" /> states it, an object field as its nested record under the holding record, and a list of multi-field rows as a list of its row record under the holding record.</summary>
    /// <param name="nodes">The field nodes as written, in record order.</param>
    /// <param name="ownerTypeName">The type name the nested records of these fields are referenced through, such as the domain event type name.</param>
    /// <returns>The typed fields, in record order, with fields that state no name left out.</returns>
    internal static List<DomainEventField> FieldsOf(IEnumerable<JsonElement> nodes, string ownerTypeName) =>
        FieldsCoreOf(nodes, ownerTypeName, standalone: false, reserved: null);

    /// <summary>The typed fields of the domain event field nodes for standalone payload records: a scalar field as <see cref="FieldTypeOf" /> states it, an object field as the standalone top-level record named from the event type and its field path, and a list of multi-field rows as a list of its standalone row record. Every standalone name is unique in the event namespace and differs from the event type name and from every positional property name the event and its payload records declare.</summary>
    /// <param name="nodes">The field nodes as written, in record order.</param>
    /// <param name="eventTypeName">The domain event type name prefixing every standalone payload record name.</param>
    /// <returns>The typed fields, in record order, with fields that state no name left out.</returns>
    internal static List<DomainEventField> StandaloneFieldsOf(IEnumerable<JsonElement> nodes, string eventTypeName)
    {
        var materialized = nodes.ToList();
        var reserved = new HashSet<string>(StringComparer.Ordinal) { eventTypeName };
        ReservePropertyNamesOf(materialized, reserved);

        return FieldsCoreOf(materialized, eventTypeName, standalone: true, reserved);
    }

    /// <summary>The typed fields of a set of field nodes under one holding record, in record order, with nested payload fields resolved through the holding record or as standalone records.</summary>
    /// <param name="nodes">The field nodes as written, in record order.</param>
    /// <param name="ownerName">The name the nested records of these fields are referenced through: the holding record name in nested mode, or the standalone prefix in standalone mode.</param>
    /// <param name="standalone">Whether payload fields resolve to standalone top-level record names.</param>
    /// <param name="reserved">The standalone names already taken in the event namespace, or null in nested mode.</param>
    /// <returns>The typed fields, in record order, with fields that state no name left out.</returns>
    private static List<DomainEventField> FieldsCoreOf(
        IEnumerable<JsonElement> nodes,
        string ownerName,
        bool standalone,
        HashSet<string>? reserved)
    {
        var fields = new List<DomainEventField>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (TextOf(node, RecordFields.Name) is not { Length: > 0 })
            {
                continue;
            }

            fields.Add(FieldOf(node, ownerName, taken, standalone, reserved));
        }

        return fields;
    }

    /// <summary>Reserves the positional property name of every field node and of every field inside a payload it carries, each rendered record deduping its own sibling names as the renderers do.</summary>
    /// <param name="nodes">The field nodes of one holding record, in record order.</param>
    /// <param name="reserved">The reserved name set receiving every positional property name.</param>
    private static void ReservePropertyNamesOf(IEnumerable<JsonElement> nodes, HashSet<string> reserved)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            var name = TextOf(node, RecordFields.Name);

            if (name.Length == 0)
            {
                continue;
            }

            reserved.Add(SyncNaming.UniqueName(SyncNaming.SanitizeConstName(name), taken));

            var type = TextOf(node, RecordFields.Type);

            if (type == "object")
            {
                ReservePropertyNamesOf(RowFieldsOf(node) ?? [], reserved);
            }
            else if (type == "list"
                && ItemNodeOf(node) is { } item
                && RowFieldsOf(item) is { } rows
                && rows.Count != 1)
            {
                ReservePropertyNamesOf(rows, reserved);
            }
        }
    }

    /// <summary>One typed field of an object, list row or scalar node: the nested record named from the field when the node carries rows or a group, else the scalar type of the node.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="ownerName">The name the nested record of this field is referenced through: the holding record name in nested mode, or the standalone prefix in standalone mode.</param>
    /// <param name="taken">The nested record names already taken among the sibling fields.</param>
    /// <param name="standalone">Whether the payload record resolves to a standalone top-level record name.</param>
    /// <param name="reserved">The standalone names already taken in the event namespace, or null in nested mode.</param>
    /// <returns>The typed field.</returns>
    private static DomainEventField FieldOf(
        JsonElement node,
        string ownerName,
        HashSet<string> taken,
        bool standalone,
        HashSet<string>? reserved)
    {
        var name = TextOf(node, RecordFields.Name);
        var type = TextOf(node, RecordFields.Type);
        var meaning = TextOf(node, RecordFields.Meaning);
        var meaningOrNull = meaning.Length > 0 ? meaning : null;

        if (type == "object")
        {
            var nestedName = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(name), taken);

            if (standalone)
            {
                var standaloneName = SyncNaming.UniqueName(ownerName + nestedName, reserved!);
                var children = FieldsCoreOf(RowFieldsOf(node) ?? [], standaloneName, standalone: true, reserved);

                return new DomainEventField(
                    name,
                    WithOptionalNullable(node, standaloneName),
                    null,
                    children,
                    standaloneName,
                    meaningOrNull);
            }

            var nestedChildren = FieldsCoreOf(RowFieldsOf(node) ?? [], nestedName, standalone: false, reserved: null);

            return new DomainEventField(
                name,
                WithOptionalNullable(node, $"{ownerName}.{nestedName}"),
                null,
                nestedChildren,
                nestedName,
                meaningOrNull);
        }

        if (type == "list"
            && ItemNodeOf(node) is { } item
            && RowFieldsOf(item) is { } rows
            && rows.Count != 1)
        {
            var nestedName = SyncNaming.UniqueName(RowNameOf(name), taken);

            if (standalone)
            {
                var standaloneName = SyncNaming.UniqueName(ownerName + nestedName, reserved!);
                var children = FieldsCoreOf(rows, standaloneName, standalone: true, reserved);

                return new DomainEventField(
                    name,
                    WithOptionalNullable(node, $"IReadOnlyList<{standaloneName}>"),
                    null,
                    children,
                    standaloneName,
                    meaningOrNull);
            }

            var nestedChildren = FieldsCoreOf(rows, nestedName, standalone: false, reserved: null);

            return new DomainEventField(
                name,
                WithOptionalNullable(node, $"IReadOnlyList<{ownerName}.{nestedName}>"),
                null,
                nestedChildren,
                nestedName,
                meaningOrNull);
        }

        return new DomainEventField(
            name,
            WithOptionalNullable(node, FieldTypeOf(node)),
            IdentifiesOf(node),
            Meaning: meaningOrNull);
    }

    /// <summary>The row type name of a list field, such as LineRow for lines, named as the scaffold row types are named, with the Row suffix stated once.</summary>
    /// <param name="fieldName">The list field name as written.</param>
    /// <returns>The row type name.</returns>
    private static string RowNameOf(string fieldName) =>
        SyncNaming.AppendSuffixOnce(SyncNaming.SanitizeConstName(SyncNaming.Singular(fieldName)), "Row");

    /// <summary>The C# type of one domain event field node: the typed identifier of the aggregate it identifies, one fixed type per remaining scalar record type, the nested record name of an object, and a list of its item type. The nested record a field carries is qualified by its holding record in <see cref="FieldsOf" />.</summary>
    /// <param name="field">The field node as written.</param>
    /// <returns>The C# type text.</returns>
    internal static string FieldTypeOf(JsonElement field)
    {
        var type = TextOf(field, RecordFields.Type);

        return type switch
        {
            "text" or "email" or "choice" => "string",
            "integer" => "int",
            "decimal" => "decimal",
            "money" => "Money",
            "boolean" => "bool",
            "date" => "DateOnly",
            "date-time" => "DateTimeOffset",
            "duration" => "TimeSpan",
            "file" => "byte[]",
            "id" => IdTypeOf(TextOf(field, RecordFields.Identifies)),
            "object" => SyncNaming.SanitizeConstName(TextOf(field, RecordFields.Name)),
            "list" => $"IReadOnlyList<{ItemTypeOf(field)}>",
            _ => "string",
        };
    }

    /// <summary>The identifies value behind the type of one field node: its own, or for a list the one its item names.</summary>
    /// <param name="field">The field node as written.</param>
    /// <returns>The identifies value, or null when the field identifies nothing.</returns>
    internal static string? IdentifiesOf(JsonElement field)
    {
        if (TextOf(field, RecordFields.Identifies) is { Length: > 0 } identifies)
        {
            return identifies;
        }

        if (TextOf(field, RecordFields.Type) == "list"
            && ItemNodeOf(field) is { } item
            && ItemFieldOf(item) is { } single)
        {
            return IdentifiesOf(single);
        }

        return TextOf(field, RecordFields.Type) == "list" && ItemNodeOf(field) is { } node
            ? IdentifiesOf(node)
            : null;
    }

    /// <summary>The C# type of a list field item: the type its item node states, the type of its one row field when it states one, the row record name when it states several row fields, or string.</summary>
    /// <param name="field">The list field node as written.</param>
    /// <returns>The C# item type text.</returns>
    private static string ItemTypeOf(JsonElement field)
    {
        if (ItemNodeOf(field) is not { } item)
        {
            return "string";
        }

        if (ItemFieldOf(item) is { } single)
        {
            return WithOptionalNullable(single, FieldTypeOf(single));
        }

        if (RowFieldsOf(item) is not null)
        {
            return RowNameOf(TextOf(field, RecordFields.Name));
        }

        return item.TryGetProperty(RecordFields.Type, out _)
            ? WithOptionalNullable(item, FieldTypeOf(item))
            : "string";
    }

    /// <summary>Appends a nullable suffix when the node marks the field optional with <c>optional: true</c> or <c>required: false</c> and the type text does not already end with one.</summary>
    /// <param name="node">The field or item node as written.</param>
    /// <param name="csharpType">The rendered C# type text.</param>
    /// <returns>The rendered type text, nullable when marked optional.</returns>
    private static string WithOptionalNullable(JsonElement node, string csharpType) =>
        !csharpType.EndsWith('?')
        && ((node.TryGetProperty(RecordFields.Optional, out var optional) && optional.ValueKind == JsonValueKind.True)
            || (node.TryGetProperty(RecordFields.Required, out var required) && required.ValueKind == JsonValueKind.False))
            ? csharpType + "?"
            : csharpType;

    /// <summary>The item node of a list field, or null when the field states none.</summary>
    /// <param name="field">The field node as written.</param>
    /// <returns>The item node, or null.</returns>
    private static JsonElement? ItemNodeOf(JsonElement field) =>
        field.ValueKind == JsonValueKind.Object
        && field.TryGetProperty(RecordFields.Items, out var items)
        && items.ValueKind == JsonValueKind.Object
            ? items
            : null;

    /// <summary>The one row field of a list item node, or null when the item states none or more than one.</summary>
    /// <param name="item">The list item node as written.</param>
    /// <returns>The single row field, or null.</returns>
    private static JsonElement? ItemFieldOf(JsonElement item)
    {
        var rows = RowFieldsOf(item);

        return rows is { Count: 1 } ? rows[0] : null;
    }

    /// <summary>The row fields a list item node or an object node states, or null when it states no fields array.</summary>
    /// <param name="node">The list item node or object node as written.</param>
    /// <returns>The row field nodes in record order, or null.</returns>
    private static List<JsonElement>? RowFieldsOf(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return fields.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
    }

    /// <summary>The C# type of an identity field: the typed identifier of an aggregate, Guid for every other identity.</summary>
    /// <param name="identifies">The identifies value the field states, or null.</param>
    /// <returns>The C# type name.</returns>
    private static string IdTypeOf(string? identifies)
    {
        if (identifies is not null && identifies.StartsWith("aggregate/", StringComparison.Ordinal))
        {
            var name = AggregateNameOf(identifies);

            if (name.Length > 0 && name.All(character => char.IsLetterOrDigit(character) || character is '-' or '_'))
            {
                return SyncNaming.ModulePascal(name) + "Id";
            }
        }

        return "Guid";
    }

    /// <summary>The aggregate name segment of an identifies value, without its entry fragment.</summary>
    /// <param name="identifies">The identifies value, such as aggregate/spending.expense or aggregate/spending.expense#line-item.</param>
    /// <returns>The aggregate name in kebab-case, or an empty string when it names none.</returns>
    private static string AggregateNameOf(string identifies)
    {
        var slash = identifies.LastIndexOf('/');
        var tail = slash >= 0 ? identifies[(slash + 1)..] : identifies;
        var fragment = tail.IndexOf('#');

        if (fragment >= 0)
        {
            tail = tail[..fragment];
        }

        var dot = tail.LastIndexOf('.');

        return dot >= 0 ? tail[(dot + 1)..] : tail;
    }

    /// <summary>Reads one string member of a JSON object, or an empty string when it is missing or not a string.</summary>
    /// <param name="node">The JSON object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or an empty string.</returns>
    private static string TextOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
}

/// <summary>The domain event part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated domain event shell files when linked: one sealed generated class per event, then one sealed generated class per standalone payload the event carries, each in its own file. The event file is skipped when its hand-written class already stands in the Events folder, and each payload file is skipped when a hand-written non-generated file in that folder declares its payload type, unless suppression is bypassed or the suppressing file was deleted in the active adoption pass.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectDomainEvents(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.DomainEvent && !record.Derived && record.Module is not null)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var aggregate, out var eventName)
                || aggregate is null
                || eventName.Length == 0)
            {
                continue;
            }

            var module = record.Module!;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleFolder = ResolveDotnetFolder(model.Config.Root, target, module);
            var plural = Naming.PluralPascal(aggregate);
            var folder = Path.Combine(
                moduleFolder,
                "Domain",
                plural,
                "Events");
            var eventNamespace =
                SyncNaming.ResolveModule(target.Namespace, module) + ".Domain." + plural + ".Events";
            var typeName = DomainEventsRenderer.TypeNameOf(aggregate, eventName);
            var handWrittenPath = Path.Combine(folder, $"{typeName}.cs");
            var fields = DomainEventsRenderer.StandaloneFieldsOf(record.Objects(RecordFields.Fields), typeName);
            var payloads = DomainEventsRenderer.StandalonePayloadsOf(fields);

            var eventTargetPath = Path.Combine(folder, $"{typeName}.generated.cs");

            if (!CurrentOptions.BypassSuppression
                && File.Exists(handWrittenPath)
                && !IsDeletedPath(handWrittenPath))
            {
                RecordAudit(new SyncAuditEntry(
                    target.Kind,
                    module,
                    record.Id,
                    RelativeTo(model.Config.Root, eventTargetPath),
                    "suppressed",
                    RelativeTo(model.Config.Root, handWrittenPath),
                    "file-name",
                    $"Hand-written domain event '{typeName}' suppresses the generated domain event file."));
            }
            else
            {
                files.Add(new SyncedFile(
                    eventTargetPath,
                    DomainEventsRenderer.RenderDotnet(
                        record.Id,
                        aggregate,
                        eventName,
                        record.Field(RecordFields.Meaning) ?? record.Title,
                        fields,
                        eventNamespace,
                        model,
                        target)));
            }

            var suppressedPayloads = CurrentOptions.BypassSuppression
                ? new Dictionary<string, (string Path, string Trigger)>(StringComparer.Ordinal)
                : HandWrittenPayloadSuppressorsOf(folder, payloads.Select(payload => payload.NestedTypeName!));

            foreach (var payload in payloads)
            {
                var payloadTypeName = payload.NestedTypeName!;
                var payloadTargetPath = Path.Combine(folder, $"{payloadTypeName}.generated.cs");

                if (suppressedPayloads.TryGetValue(payloadTypeName, out var payloadSuppressor))
                {
                    RecordAudit(new SyncAuditEntry(
                        target.Kind,
                        module,
                        record.Id,
                        RelativeTo(model.Config.Root, payloadTargetPath),
                        "suppressed",
                        RelativeTo(model.Config.Root, payloadSuppressor.Path),
                        payloadSuppressor.Trigger,
                        $"Hand-written payload '{payloadTypeName}' suppresses the generated payload file."));
                    continue;
                }

                files.Add(new SyncedFile(
                    payloadTargetPath,
                    DomainEventsRenderer.RenderStandalonePayloadDotnet(
                        payload,
                        eventNamespace,
                        model,
                        target,
                        recordId: record.Id,
                        eventTypeName: typeName)));
            }
        }
    }

    /// <summary>The hand-written suppressor of each standalone payload type a non-generated file in the Events folder declares, keyed by type name: generated files from an earlier sync are the standard itself, not an override, and files deleted in the active adoption pass never suppress.</summary>
    /// <param name="folder">The folder the generated domain event files land in.</param>
    /// <param name="payloadTypeNames">The standalone payload type names the generated files declare.</param>
    /// <returns>The suppressing file path and trigger per suppressed payload type name; empty when no hand-written file declares a watched payload type.</returns>
    private static Dictionary<string, (string Path, string Trigger)> HandWrittenPayloadSuppressorsOf(string folder, IEnumerable<string> payloadTypeNames)
    {
        var suppressed = new Dictionary<string, (string Path, string Trigger)>(StringComparer.Ordinal);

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

                foreach (var declared in DeclaredPayloadTypesOf(file, watched))
                {
                    var stem = Path.GetFileNameWithoutExtension(file);
                    var trigger = string.Equals(stem, declared, StringComparison.OrdinalIgnoreCase) ? "file-name" : "non-partial-type";
                    suppressed.TryAdd(declared, (file, trigger));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new Dictionary<string, (string Path, string Trigger)>(StringComparer.Ordinal);
        }

        return suppressed;
    }

    /// <summary>Every watched top-level payload type one hand-written file declares, or an empty set when the file declares no watched payload type or cannot be read.</summary>
    /// <param name="file">The hand-written file to read.</param>
    /// <param name="watched">The standalone payload type names the generated files declare.</param>
    /// <returns>The watched payload type names the file declares at its top level.</returns>
    private static HashSet<string> DeclaredPayloadTypesOf(string file, HashSet<string> watched)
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
}
#pragma warning restore SA1402
