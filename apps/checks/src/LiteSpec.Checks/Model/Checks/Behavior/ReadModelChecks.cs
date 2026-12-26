using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>
///     The read model checks: each read model field is taken from a published field of a module event, an outbound
///     integration event or a domain event of its own module, each personal or sensitive field names the event that
///     erases it, each read model is read by a use case, and each read model is keyed by an aggregate or a composite key.
/// </summary>
/// <follows>litespec/core/automation#declare-each-read-model-field-from-a-published-field</follows>
/// <follows>litespec/core/automation#erase-a-read-model-personal-field-with-its-owner</follows>
/// <follows>litespec/core/backend-application#read-another-modules-state-through-a-read-model</follows>
internal static class ReadModelChecks
{
    /// <summary>Runs the read model checks on every read model record.</summary>
    /// <param name="model">The loaded project model that holds every read model, use case, module event and integration event.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var read = ReadReadModels(model);

        foreach (var readModel in model.Records.Where(record => record.Type == RecordTypes.ReadModel))
        {
            CheckSources(model, readModel, findings);
            CheckErasure(readModel, findings);
            CheckKeyShape(readModel, findings);

            if (!read.Contains(readModel.Id))
            {
                findings.Add(new Finding(
                    "read-model-unused",
                    $"ReadModel '{readModel.Id}' is read by no use case.",
                    readModel.File,
                    readModel.Line,
                    SubjectOf(readModel)));
            }
        }
    }

    /// <summary>The read models a use case names in its reads.</summary>
    /// <param name="model">The loaded project model that holds every use case.</param>
    /// <returns>The identifiers of the read models that at least one use case reads.</returns>
    private static HashSet<string> ReadReadModels(ProjectModel model)
    {
        var read = new HashSet<string>(StringComparer.Ordinal);

        foreach (var useCase in model.Records.Where(record => record.Type == RecordTypes.UseCase))
        {
            foreach (var id in useCase.Ids(RecordFields.Reads))
            {
                if (id.StartsWith(RecordTypes.ReadModel + "/", StringComparison.Ordinal))
                {
                    read.Add(id);
                }
            }
        }

        return read;
    }

    /// <summary>
    ///     Reports each field whose source is not a published field of a module event, an outbound integration event
    ///     or a domain event of the read model's own module, and each erasedBy or removedBy entry that names no such event.
    /// </summary>
    /// <param name="model">The loaded project model that resolves each module event and integration event.</param>
    /// <param name="readModel">The read model record whose fields and removal events are judged.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSources(ProjectModel model, Record readModel, List<Finding> findings)
    {
        foreach (var field in ReadModelFields(readModel))
        {
            var name = Str(field, RecordFields.Name) ?? "";

            if (Str(field, RecordFields.From) is { Length: > 0 } from)
            {
                var hash = from.IndexOf('#');
                var eventId = hash < 0 ? from : from[..hash];
                var publishedField = hash < 0 ? "" : from[(hash + 1)..];

                if (!IsReadableSource(model, readModel, eventId, out var source))
                {
                    findings.Add(SourceOrForeignFinding(
                        model,
                        readModel,
                        eventId,
                        $"ReadModel '{readModel.Id}' field '{name}' takes from '{from}', which is no module event, domain event of its module or outbound integration event.",
                        $"ReadModel '{readModel.Id}' field '{name}' takes from '{from}', which is a domain event of another module."));
                }
                else if (publishedField.Length == 0 || !PublishedNames(source!).Contains(publishedField, StringComparer.Ordinal))
                {
                    findings.Add(SourceFinding(readModel, $"ReadModel '{readModel.Id}' field '{name}' takes from '{from}', which names a field '{publishedField}' the event does not publish."));
                }
            }

            if (Str(field, RecordFields.ErasedBy) is { Length: > 0 } erasedBy && !IsReadableSource(model, readModel, erasedBy, out _))
            {
                findings.Add(SourceOrForeignFinding(
                    model,
                    readModel,
                    erasedBy,
                    $"ReadModel '{readModel.Id}' field '{name}' is erased by '{erasedBy}', which is no module event, domain event of its module or outbound integration event.",
                    $"ReadModel '{readModel.Id}' field '{name}' is erased by '{erasedBy}', which is a domain event of another module."));
            }
        }

        if (readModel.Raw.ValueKind != JsonValueKind.Object || !readModel.Raw.TryGetProperty(RecordFields.RemovedBy, out var removed) || removed.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var entry in removed.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String
                && entry.GetString() is { Length: > 0 } removedBy
                && !IsReadableSource(model, readModel, removedBy, out _))
            {
                findings.Add(SourceOrForeignFinding(
                    model,
                    readModel,
                    removedBy,
                    $"ReadModel '{readModel.Id}' is removed by '{removedBy}', which is no module event, domain event of its module or outbound integration event.",
                    $"ReadModel '{readModel.Id}' is removed by '{removedBy}', which is a domain event of another module."));
            }
        }
    }

    /// <summary>Reports each personal or sensitive field that names no erasedBy module event, domain event or integration event.</summary>
    /// <param name="readModel">The read model record whose fields are judged.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckErasure(Record readModel, List<Finding> findings)
    {
        foreach (var field in ReadModelFields(readModel))
        {
            var classification = Str(field, RecordFields.Classification);

            if (classification is not ("personal" or "sensitive") || Str(field, RecordFields.ErasedBy) is { Length: > 0 })
            {
                continue;
            }

            findings.Add(new Finding(
                "read-model-erasure-missing",
                $"ReadModel '{readModel.Id}' field '{Str(field, RecordFields.Name)}' is {classification} and names no erasedBy module event, domain event or integration event.",
                readModel.File,
                readModel.Line,
                SubjectOf(readModel)));
        }
    }

    /// <summary>Reports a read model keyed by neither an aggregate nor a composite key of two or more field names.</summary>
    /// <param name="readModel">The read model record whose keyedBy names an aggregate or a composite key.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckKeyShape(Record readModel, List<Finding> findings)
    {
        if (readModel.Field(RecordFields.KeyedBy) is not { Length: > 0 } keyedBy)
        {
            return;
        }

        if (keyedBy.StartsWith('(') ? IsCompositeKey(keyedBy) : IsAggregateKey(keyedBy))
        {
            return;
        }

        findings.Add(new Finding(
            "read-model-key-invalid",
            $"ReadModel '{readModel.Id}' is keyed by '{keyedBy}', which is neither an aggregate nor a composite key of two or more field names.",
            readModel.File,
            readModel.Line,
            SubjectOf(readModel)));
    }

    /// <summary>Whether the key names an aggregate: an aggregate identifier with a module and a name.</summary>
    /// <param name="keyedBy">The keyedBy value of the read model.</param>
    /// <returns>True when the key is an aggregate identifier; otherwise false.</returns>
    private static bool IsAggregateKey(string keyedBy) =>
        Identifiers.TrySplit(keyedBy, out var prefix, out var home, out var name)
        && prefix == RecordTypes.Aggregate
        && home is { Length: > 0 }
        && name.Length > 0;

    /// <summary>Whether the key is a composite key: two or more field names in parentheses, such as (EntryId, LineIndex).</summary>
    /// <param name="keyedBy">The keyedBy value of the read model.</param>
    /// <returns>True when the key names two or more field names in parentheses; otherwise false.</returns>
    private static bool IsCompositeKey(string keyedBy)
    {
        if (!keyedBy.StartsWith('(') || !keyedBy.EndsWith(')'))
        {
            return false;
        }

        var parts = keyedBy[1..^1].Split(',');

        return parts.Length >= 2 && parts.All(part => IsKeyField(part.Trim()));
    }

    /// <summary>Whether the name is a key field: letters, digits and underscores, opening with a letter or underscore.</summary>
    /// <param name="field">The trimmed key field name.</param>
    /// <returns>True when the name is a key field; otherwise false.</returns>
    private static bool IsKeyField(string field) =>
        field.Length > 0
        && (char.IsLetter(field[0]) || field[0] == '_')
        && field.All(character => char.IsLetterOrDigit(character) || character == '_');

    /// <summary>The field entries of a read model, each as its JSON object.</summary>
    /// <param name="readModel">The read model record whose fields array is read.</param>
    /// <returns>Each object entry of the fields array, or an empty list when the read model holds none.</returns>
    private static List<JsonElement> ReadModelFields(Record readModel)
    {
        var fields = new List<JsonElement>();

        if (readModel.Raw.ValueKind == JsonValueKind.Object
            && readModel.Raw.TryGetProperty(RecordFields.Fields, out var list)
            && list.ValueKind == JsonValueKind.Array)
        {
            fields.AddRange(list.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object));
        }

        return fields;
    }

    /// <summary>The published field names of a module event, integration event or domain event: the selected fields of a module event, the payload field names of an integration event or domain event.</summary>
    /// <param name="published">The module event, integration event or domain event record whose published fields are read.</param>
    /// <returns>Each published field name in declared order.</returns>
    private static List<string> PublishedNames(Record published)
    {
        var names = new List<string>();

        if (published.Raw.ValueKind != JsonValueKind.Object)
        {
            return names;
        }

        if (published.Type == RecordTypes.ModuleEvent
            && published.Raw.TryGetProperty(RecordFields.Fields, out var fields)
            && fields.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in fields.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
                {
                    names.Add(name);
                }
            }

            return names;
        }

        if (published.Raw.TryGetProperty(RecordFields.Fields, out var payload)
            && payload.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in payload.EnumerateArray())
            {
                if (Str(entry, RecordFields.Name) is { Length: > 0 } name)
                {
                    names.Add(name);
                }
            }
        }

        return names;
    }

    /// <summary>Whether an identifier names a module event, an outbound integration event or a domain event of the read model's own module, and the record it names.</summary>
    /// <param name="model">The loaded project model that resolves the identifier.</param>
    /// <param name="readModel">The read model record whose module a domain event must sit in to be readable.</param>
    /// <param name="id">The identifier, with an optional fragment, that the reference names.</param>
    /// <param name="source">The module event, integration event or domain event record when the identifier names one that is readable; otherwise null.</param>
    /// <returns>True when the identifier names a readable event; otherwise false.</returns>
    private static bool IsReadableSource(ProjectModel model, Record readModel, string id, out Record? source)
    {
        if (model.ById.TryGetValue(Identifiers.BaseId(id), out var record)
            && (record.Type == RecordTypes.ModuleEvent
                || (record.Type == RecordTypes.IntegrationEvent
                    && record.Field(RecordFields.Direction) == "send")
                || (record.Type == RecordTypes.DomainEvent
                    && record.Module is { Length: > 0 } owner
                    && owner == readModel.Module)))
        {
            source = record;
            return true;
        }

        source = null;
        return false;
    }

    /// <summary>A reference-unknown finding on one read model.</summary>
    /// <param name="readModel">The read model record the finding is raised on.</param>
    /// <param name="message">The finding's message.</param>
    /// <returns>The finding, at the read model's file and line.</returns>
    private static Finding SourceFinding(Record readModel, string message) =>
        new("reference-unknown", message, readModel.File, readModel.Line, SubjectOf(readModel));

    /// <summary>A source finding on one read model: a read-model-source-foreign finding when the identifier names a domain event of another module, otherwise a reference-unknown finding.</summary>
    /// <param name="model">The loaded project model that resolves the identifier.</param>
    /// <param name="readModel">The read model record the finding is raised on.</param>
    /// <param name="id">The identifier, with an optional fragment, that the reference names.</param>
    /// <param name="message">The reference-unknown finding's message.</param>
    /// <param name="foreignMessage">The read-model-source-foreign finding's message.</param>
    /// <returns>The finding, at the read model's file and line.</returns>
    private static Finding SourceOrForeignFinding(ProjectModel model, Record readModel, string id, string message, string foreignMessage) =>
        IsForeignDomainEvent(model, readModel, id)
            ? new Finding("read-model-source-foreign", foreignMessage, readModel.File, readModel.Line, SubjectOf(readModel))
            : SourceFinding(readModel, message);

    /// <summary>Whether the identifier names a domain event of a module other than the read model's own module.</summary>
    /// <param name="model">The loaded project model that resolves the identifier.</param>
    /// <param name="readModel">The read model record whose module a domain event must sit in to be readable.</param>
    /// <param name="id">The identifier, with an optional fragment, that the reference names.</param>
    /// <returns>True when the identifier names a domain event of another module; otherwise false.</returns>
    private static bool IsForeignDomainEvent(ProjectModel model, Record readModel, string id) =>
        model.ById.TryGetValue(Identifiers.BaseId(id), out var record)
        && record.Type == RecordTypes.DomainEvent
        && record.Module is { Length: > 0 } owner
        && readModel.Module is { Length: > 0 } home
        && !string.Equals(owner, home, StringComparison.Ordinal);
}
