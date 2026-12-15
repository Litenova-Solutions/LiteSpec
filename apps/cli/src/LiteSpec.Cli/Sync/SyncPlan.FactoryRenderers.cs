using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The factory part of the sync plan: the shared helpers the five factory renderers
///     read records through, namely the declared index entries of an aggregate or a read
///     model, the string, flag and string-list readers of one record entry, the using
///     namespaces a set of typed fields needs, and the nested records a field carries.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
#pragma warning disable SA1649 // The partial sync plan hook lives in its own file by the wave contract.
static partial class SyncPlan
{
    /// <summary>The field name holding the index entries an aggregate or read-model record declares.</summary>
    private const string IndexesField = "indexes";

    /// <summary>One index an aggregate or read-model record declares: its name, its ordered fields, its uniqueness, its tenant scope, its stated order and the refusal a repeated write answers.</summary>
    /// <param name="Name">The index name as the record writes it.</param>
    /// <param name="Fields">The field names the index orders by, in declaration order.</param>
    /// <param name="Unique">Whether no two rows may share the indexed fields.</param>
    /// <param name="TenantScoped">Whether the index includes the tenant, so rows of different tenants never collide on it.</param>
    /// <param name="Order">How the indexed fields order the rows, or an empty string when the record states none.</param>
    /// <param name="Refusal">The refusal identifier a unique index answers when a write repeats its fields, or an empty string when the record states none.</param>
    internal sealed record IndexEntry(
        string Name,
        IReadOnlyList<string> Fields,
        bool Unique,
        bool TenantScoped,
        string Order,
        string Refusal);

    /// <summary>The index entries an aggregate or read-model record declares, in declaration order, with nameless or fieldless entries left out.</summary>
    /// <param name="record">The aggregate or read-model record.</param>
    /// <returns>The declared index entries.</returns>
    internal static List<IndexEntry> IndexesOf(Record record)
    {
        var indexes = new List<IndexEntry>();

        foreach (var entry in record.Objects(IndexesField))
        {
            var name = EntryText(entry, RecordFields.Name);
            var fields = EntryStrings(entry, RecordFields.Fields);

            if (name.Length == 0 || fields.Count == 0)
            {
                continue;
            }

            indexes.Add(new IndexEntry(
                name,
                fields,
                EntryFlag(entry, RecordFields.Unique),
                EntryFlag(entry, "tenantScoped"),
                EntryText(entry, RecordFields.Order),
                EntryText(entry, RecordFields.Refusal)));
        }

        return indexes;
    }

    /// <summary>Reads one string member of a record entry, or an empty string when it is missing or not a string.</summary>
    /// <param name="entry">The record entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>The member text, or an empty string.</returns>
    internal static string EntryText(JsonElement entry, string field) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(field, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>Reads one boolean member of a record entry.</summary>
    /// <param name="entry">The record entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>True when the member holds the boolean true; otherwise false.</returns>
    internal static bool EntryFlag(JsonElement entry, string field) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(field, out var value)
        && value.ValueKind == JsonValueKind.True;

    /// <summary>Reads one string array member of a record entry, in declaration order.</summary>
    /// <param name="entry">The record entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>The string entries of the array, or an empty list.</returns>
    internal static List<string> EntryStrings(JsonElement entry, string field)
    {
        var values = new List<string>();

        if (entry.ValueKind == JsonValueKind.Object
            && entry.TryGetProperty(field, out var array)
            && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in array.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text)
                {
                    values.Add(text);
                }
            }
        }

        return values;
    }

    /// <summary>The using namespaces a set of typed fields needs, in sorted order: the framework namespaces their types write, the Kernel Values namespace for a Money field, and the identifier folder of each aggregate a typed identifier field identifies.</summary>
    /// <param name="fields">The typed fields a generated record carries, with their nested fields.</param>
    /// <param name="moduleNamespace">The namespace of the module the generated record belongs to, whose root segment names the Kernel.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    internal static List<string> FieldUsingsOf(IReadOnlyList<DomainEventsRenderer.DomainEventField> fields, string moduleNamespace)
    {
        var root = moduleNamespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var field in AllFieldsOf(fields))
        {
            if (HoldsFieldType(field.CSharpType, "Guid")
                || HoldsFieldType(field.CSharpType, "DateTimeOffset")
                || HoldsFieldType(field.CSharpType, "DateOnly")
                || HoldsFieldType(field.CSharpType, "TimeSpan"))
            {
                usings.Add("System");
            }

            if (field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal))
            {
                usings.Add("System.Collections.Generic");
            }

            if (HoldsFieldType(field.CSharpType, "Money"))
            {
                usings.Add(root + ".Kernel.Values");
            }

            if (field.Identifies is { } identifies
                && identifies.StartsWith("aggregate/", StringComparison.Ordinal)
                && Identifiers.TrySplit(identifies, out _, out var home, out var name)
                && home is { Length: > 0 }
                && name.Length > 0
                && HoldsFieldType(field.CSharpType, SyncNaming.ModulePascal(name) + "Id"))
            {
                usings.Add(root + "." + SyncNaming.ModulePascal(home) + ".Domain." + Naming.PluralPascal(name) + ".Identifiers");
            }
        }

        return [.. usings];
    }

    /// <summary>Adds the nested record definition of every field that carries one, in field order, separated by one blank line.</summary>
    /// <param name="lines">The output lines to append the nested records to.</param>
    /// <param name="fields">The fields of the record holding the nested records.</param>
    /// <param name="indent">The indentation of the nested record declarations.</param>
    /// <param name="ownerName">The simple name of the record holding the nested records, for the summary fallback.</param>
    /// <param name="visibility">The visibility the nested records carry, matching the holding record.</param>
    internal static void AddNestedFieldRecords(
        List<string> lines,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string indent,
        string ownerName,
        string visibility)
    {
        var emitted = 0;

        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                continue;
            }

            if (emitted++ > 0)
            {
                lines.Add("");
            }

            AddNestedFieldRecord(lines, field, indent, ownerName, visibility);
        }
    }

    /// <summary>Adds one nested record definition: its summary and one positional parameter per nested field, with its own nested records inside it when a field carries one.</summary>
    /// <param name="lines">The output lines to append the nested record to.</param>
    /// <param name="field">The field carrying the nested record.</param>
    /// <param name="indent">The indentation of the nested record declaration.</param>
    /// <param name="ownerName">The simple name of the record holding the nested record, for the summary fallback.</param>
    /// <param name="visibility">The visibility the nested record carries, matching the holding record.</param>
    private static void AddNestedFieldRecord(
        List<string> lines,
        DomainEventsRenderer.DomainEventField field,
        string indent,
        string ownerName,
        string visibility)
    {
        var summary = field.Meaning is { Length: > 0 } meaning
            ? meaning
            : $"{field.NestedTypeName} of {ownerName}.";
        var children = field.NestedFields ?? [];

        lines.AddRange(SyncNaming.XmlDocLines(summary, indent));

        if (children.Count == 0)
        {
            lines.Add($"{indent}{visibility} sealed partial record {field.NestedTypeName};");
            return;
        }

        var hasNested = children.Any(child => child.NestedFields is not null);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        lines.Add($"{indent}{visibility} sealed partial record {field.NestedTypeName}(");

        for (var index = 0; index < children.Count; index++)
        {
            var child = children[index];
            var parameter = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(child.Name), taken);
            var comma = index + 1 < children.Count
                ? ","
                : hasNested ? ")" : ");";

            lines.Add($"{indent}    {child.CSharpType} {parameter}{comma}");
        }

        if (hasNested)
        {
            lines.Add($"{indent}{{");
            AddNestedFieldRecords(lines, children, indent + "    ", field.NestedTypeName ?? ownerName, visibility);
            lines.Add($"{indent}}}");
        }
    }

    /// <summary>Every field of a record, with the nested fields of each object or list row field following the field that carries them.</summary>
    /// <param name="fields">The typed fields the record declares.</param>
    /// <returns>The fields and their nested fields, in record order.</returns>
    private static IEnumerable<DomainEventsRenderer.DomainEventField> AllFieldsOf(IReadOnlyList<DomainEventsRenderer.DomainEventField> fields)
    {
        foreach (var field in fields)
        {
            yield return field;

            if (field.NestedFields is not null)
            {
                foreach (var nested in AllFieldsOf(field.NestedFields))
                {
                    yield return nested;
                }
            }
        }
    }

    /// <summary>Whether a rendered field type writes the given simple type name.</summary>
    /// <param name="typeText">The rendered C# type text.</param>
    /// <param name="simpleName">The simple type name to find.</param>
    /// <returns>True when the type text holds the name as one word.</returns>
    private static bool HoldsFieldType(string typeText, string simpleName)
    {
        foreach (var part in typeText.Split(['<', '>', '[', ']', ' ', '.'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == simpleName)
            {
                return true;
            }
        }

        return false;
    }
}
#pragma warning restore SA1649
