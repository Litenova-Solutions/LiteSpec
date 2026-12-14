using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.RecordShape;

/// <summary>The template value check: a record that <c>litespec new</c> scaffolded keeps no text or number its template copied.</summary>
/// <follows>litespec/core/authoring#validate-each-template-against-the-record-schema</follows>
internal static class TemplateValueChecks
{
    /// <summary>The keys that name the record's kind and identity and so never count as a copied value.</summary>
    private static readonly HashSet<string> StructuralKeys = new(["type", "schemaVersion"], StringComparer.Ordinal);

    /// <summary>Reports template-value-unchanged.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var records = model.Records;

        // The page record of a file holds the file's whole tree, which every record of the file
        // is compared by; entries hold only their own subtree.
        var pageByFile = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var record in records)
        {
            if (!record.IsEntry && RecordFiles.IsRecordFile(record.File))
            {
                pageByFile.TryAdd(record.File, record);
            }
        }

        // Each template is read and parsed once per run however many records name it, and each
        // file's tree is converted once however many records it holds. Both caches only ever
        // hand out nodes the walk below reads and never writes.
        var templates = new ConcurrentDictionary<string, JsonObject?>(StringComparer.Ordinal);
        var scaffolds = new ConcurrentDictionary<string, JsonObject?>(StringComparer.Ordinal);
        var found = new Finding?[records.Count];

        Parallel.For(
            0,
            records.Count,
            index => found[index] = FindingFor(records[index], pageByFile, templates, scaffolds));

        foreach (var finding in found)
        {
            if (finding is not null)
            {
                findings.Add(finding);
            }
        }
    }

    /// <summary>The finding one record raises, or null when it keeps no copied template value.</summary>
    /// <param name="record">The record to judge.</param>
    /// <param name="pageByFile">The page record of each record file, by file path.</param>
    /// <param name="templates">The parsed templates read so far, by template path.</param>
    /// <param name="scaffolds">The converted file trees converted so far, by record file path.</param>
    /// <returns>The finding, or null when the record is no scaffold or keeps no copied value.</returns>
    private static Finding? FindingFor(
        Record record,
        Dictionary<string, Record> pageByFile,
        ConcurrentDictionary<string, JsonObject?> templates,
        ConcurrentDictionary<string, JsonObject?> scaffolds)
    {
        var recordedTemplate = record.TemplateFile;

        if (!RecordFiles.IsRecordFile(record.File) || recordedTemplate is null)
        {
            return null;
        }

        string templateFile;
        JsonObject? scaffold;

        if (recordedTemplate.Length > 0)
        {
            templateFile = recordedTemplate;
            scaffold = pageByFile.TryGetValue(record.File, out var page)
                ? scaffolds.GetOrAdd(record.File, _ => ObjectOf(page.Raw))
                : ReadScaffold(record, out _);
        }
        else
        {
            // No reader recorded the file's marker, as for a derived record or a hand-built one:
            // the file itself answers, exactly as it did before the reader recorded it.
            scaffold = ReadScaffold(record, out var readTemplate);

            if (readTemplate is null)
            {
                return null;
            }

            templateFile = readTemplate;
        }

        if (scaffold is null)
        {
            return null;
        }

        var templatePath = LiteSpecHome.PathTo($"templates/consumer/{templateFile}");
        var template = templates.GetOrAdd(templatePath, LoadTemplate);

        if (template is null)
        {
            return null;
        }

        var kept = new List<string>();
        Unchanged(scaffold, template, string.Empty, kept);

        return kept.Count > 0
            ? new Finding(
                "template-value-unchanged",
                $"Record '{record.Id}' keeps the template values at {string.Join(", ", kept.Take(5))}",
                record.File,
                1,
                SubjectOf(record))
            : null;
    }

    /// <summary>Reads and converts the record file itself, for a record no reader recorded.</summary>
    /// <param name="record">The record whose file is read.</param>
    /// <param name="templateFile">The template file name the file's marker names, or null when it names none.</param>
    /// <returns>The file tree as a JSON object, or null when the file cannot be read or parsed as one.</returns>
    private static JsonObject? ReadScaffold(Record record, out string? templateFile)
    {
        string text;

        try
        {
            text = SourceTree.Read(record.File);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            templateFile = null;
            return null;
        }

        templateFile = RecordScaffold.TemplateOf(text);

        if (templateFile is null)
        {
            return null;
        }

        try
        {
            return RecordFile.TryParse(text, out _, out var tree, out _)
                && RecordFile.NodeOf(tree) is JsonObject scaffold
                    ? scaffold
                    : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Reads and parses one scaffold template.</summary>
    /// <param name="templatePath">The template file path.</param>
    /// <returns>The template as a JSON object, or null when it cannot be read or parsed as one.</returns>
    private static JsonObject? LoadTemplate(string templatePath)
    {
        try
        {
            return File.Exists(templatePath)
                && RecordFile.TryParse(File.ReadAllText(templatePath), out _, out var tree, out _)
                && RecordFile.NodeOf(tree) is JsonObject template
                    ? template
                    : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The JSON object of a record's raw fields, built node by node as <see cref="RecordFile.NodeOf"/> builds one.</summary>
    /// <param name="raw">The raw fields of a page record: its file's whole tree.</param>
    /// <returns>The object, or null when the fields hold no object or no object can be built from them.</returns>
    private static JsonObject? ObjectOf(JsonElement raw)
    {
        try
        {
            return NodeOf(raw) as JsonObject;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The JSON node of one raw field value.</summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>The node, or null for a JSON null.</returns>
    private static JsonNode? NodeOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => new JsonObject(value.EnumerateObject().Select(property => KeyValuePair.Create(property.Name, NodeOf(property.Value)))),
        JsonValueKind.Array => new JsonArray(value.EnumerateArray().Select(NodeOf).ToArray()),
        JsonValueKind.String => JsonValue.Create(value.GetString()),
        JsonValueKind.Number => JsonNode.Parse(value.GetRawText()),
        JsonValueKind.True => JsonValue.Create(true),
        JsonValueKind.False => JsonValue.Create(false),
        _ => null,
    };

    /// <summary>Collects the paths of the text and number values a record holds exactly as its template does.</summary>
    /// <param name="record">The record node.</param>
    /// <param name="template">The template node at the same path.</param>
    /// <param name="path">The dotted path of the node.</param>
    /// <param name="kept">The paths of the unchanged values.</param>
    private static void Unchanged(JsonNode? record, JsonNode? template, string path, List<string> kept)
    {
        switch (record)
        {
            case JsonObject node when template is JsonObject templateNode:
                foreach (var pair in node)
                {
                    var identity = path.Length == 0 && pair.Key == "title";
                    if (StructuralKeys.Contains(pair.Key) || identity || pair.Key == "id" && path.Length == 0)
                    {
                        continue;
                    }

                    if (templateNode.TryGetPropertyValue(pair.Key, out var child))
                    {
                        Unchanged(pair.Value, child, path.Length == 0 ? pair.Key : $"{path}.{pair.Key}", kept);
                    }
                }

                break;
            case JsonArray items when template is JsonArray templateItems:
                for (var index = 0; index < Math.Min(items.Count, templateItems.Count); index++)
                {
                    Unchanged(items[index], templateItems[index], $"{path}[{index}]", kept);
                }

                break;
            case JsonValue value when template is JsonValue templateValue:
                var json = value.ToJsonString();
                var copied = json.Length > 0 && (json[0] == '"' || char.IsDigit(json[0]) || json[0] == '-');
                if (copied && json == templateValue.ToJsonString())
                {
                    kept.Add(path);
                }

                break;
        }
    }
}
