using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior.Contracts;

/// <summary>The contract event shapes: every external-system processes entry names an aggregate with a data class it declares, every module-event and integration-event field is carried by a domain event it translates with the same type and identifies target, and no outbound integration event publishes a personal or sensitive field its external system does not declare in processes.</summary>
/// <follows>litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives</follows>
internal static class ContractEventShapes
{
    /// <summary>Reports an external system processes entry that names no aggregate, or a data class that aggregate does not declare.</summary>
    /// <param name="model">The loaded project model that resolves each aggregate.</param>
    /// <param name="system">The external system record whose processes list is read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void CheckProcesses(ProjectModel model, Record system, List<Finding> findings)
    {
        if (system.Raw.ValueKind != JsonValueKind.Object
            || !system.Raw.TryGetProperty(RecordFields.Processes, out var list)
            || list.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var entry in list.EnumerateArray())
        {
            var aggregateId = Str(entry, RecordFields.Aggregate);
            var dataClass = Str(entry, RecordFields.DataClass);

            if (aggregateId is not { Length: > 0 }
                || !model.ById.TryGetValue(aggregateId, out var aggregate)
                || aggregate.Type != RecordTypes.Aggregate)
            {
                findings.Add(new Finding("reference-unknown", $"External system '{system.Id}' processes '{aggregateId ?? "none"}', which is no aggregate.", system.File, system.Line, SubjectOf(system)));
                continue;
            }

            if (dataClass is not { Length: > 0 } || !DataClassNamesOf(aggregate).Contains(dataClass))
            {
                findings.Add(new Finding("record-invalid", $"External system '{system.Id}' processes data class '{dataClass ?? "none"}' of '{aggregate.Id}', which the aggregate does not declare.", system.File, system.Line, SubjectOf(system)));
            }
        }
    }

    /// <summary>The data class names an aggregate declares, in array or map form.</summary>
    /// <param name="aggregate">The aggregate record whose dataClasses field is read.</param>
    /// <returns>Each declared data class name.</returns>
    internal static HashSet<string> DataClassNamesOf(Record aggregate)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (aggregate.Raw.ValueKind != JsonValueKind.Object || !aggregate.Raw.TryGetProperty(RecordFields.DataClasses, out var classes))
        {
            return names;
        }

        if (classes.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in classes.EnumerateArray())
            {
                if (Str(entry, RecordFields.Name) is { Length: > 0 } name)
                {
                    names.Add(name);
                }
            }
        }
        else if (classes.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in classes.EnumerateObject())
            {
                names.Add(property.Name);
            }
        }

        return names;
    }

    /// <summary>Reports a module-event field that its translated domain event does not carry, or whose stated type or identifies target disagrees with the carried field.</summary>
    /// <param name="model">The loaded project model that resolves the translated domain event.</param>
    /// <param name="published">The module event record whose fields are compared with the domain event it translates.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void CheckFieldsCarried(ProjectModel model, Record published, List<Finding> findings)
    {
        if (published.Raw.ValueKind != JsonValueKind.Object
            || !published.Raw.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var domainId in published.Ids(RecordFields.Translates))
        {
            if (!model.ById.TryGetValue(Identifiers.BaseId(domainId), out var domain)
                || domain.Type != RecordTypes.DomainEvent
                || domain.Raw.ValueKind != JsonValueKind.Object
                || !domain.Raw.TryGetProperty(RecordFields.Fields, out var carries)
                || carries.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var carriedByName = DomainFieldsByName(carries);

            foreach (var entry in fields.EnumerateArray())
            {
                var field = entry.ValueKind == JsonValueKind.String ? entry.GetString() : Str(entry, RecordFields.Name);

                if (field is not { Length: > 0 })
                {
                    continue;
                }

                if (!carriedByName.TryGetValue(field, out var carriedField))
                {
                    findings.Add(new Finding("event-field-uncarried", $"Module event '{published.Id}' publishes field '{field}' that its translated domain event '{domain.Id}' does not hold.", published.File, published.Line, SubjectOf(published)));
                    continue;
                }

                CheckFieldParity(published, "Module event", domain, field, Str(entry, RecordFields.Type), Str(entry, RecordFields.Identifies), carriedField, findings);
            }
        }
    }

    /// <summary>Reports an integration-event field that its translated domain event does not carry or carries with another type or identifies target, and each personal or sensitive outbound field its external system does not declare in processes.</summary>
    /// <param name="model">The loaded project model that resolves each translated domain event.</param>
    /// <param name="published">The integration event record whose fields are compared with the domain events it translates.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void CheckPayloadCarried(ProjectModel model, Record published, List<Finding> findings)
    {
        if (published.Raw.ValueKind != JsonValueKind.Object
            || !published.Raw.TryGetProperty(RecordFields.Fields, out var payload)
            || payload.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var domainId in published.Ids(RecordFields.Translates))
        {
            if (!model.ById.TryGetValue(Identifiers.BaseId(domainId), out var domain)
                || domain.Type != RecordTypes.DomainEvent
                || domain.Raw.ValueKind != JsonValueKind.Object
                || !domain.Raw.TryGetProperty(RecordFields.Fields, out var carries)
                || carries.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var carriedByName = DomainFieldsByName(carries);

            foreach (var entry in payload.EnumerateArray())
            {
                if (Str(entry, RecordFields.Name) is not { Length: > 0 } field)
                {
                    continue;
                }

                if (!carriedByName.TryGetValue(field, out var carriedField))
                {
                    findings.Add(new Finding("event-field-uncarried", $"Integration event '{published.Id}' publishes field '{field}' that its translated domain event '{domain.Id}' does not hold.", published.File, published.Line, SubjectOf(published)));
                    continue;
                }

                CheckFieldParity(published, "Integration event", domain, field, Str(entry, RecordFields.Type), Str(entry, RecordFields.Identifies), carriedField, findings);
            }
        }

        CheckPersonalFields(model, published, findings);
    }

    /// <summary>The fields one domain event carries, by field name, each with its type and identifies target when it states them.</summary>
    /// <param name="carries">The domain event fields array.</param>
    /// <returns>Each carried field by name.</returns>
    private static Dictionary<string, (string? Type, string? Identifies)> DomainFieldsByName(JsonElement carries)
    {
        var byName = new Dictionary<string, (string? Type, string? Identifies)>(StringComparer.Ordinal);

        foreach (var entry in carries.EnumerateArray())
        {
            if (Str(entry, RecordFields.Name) is { Length: > 0 } name)
            {
                byName[name] = (Str(entry, RecordFields.Type), Str(entry, RecordFields.Identifies));
            }
        }

        return byName;
    }

    /// <summary>Reports one contract event field whose stated type or identifies target disagrees with the field its translated domain event carries.</summary>
    /// <param name="published">The module event or integration event record that publishes the field.</param>
    /// <param name="label">The record kind description that opens the finding.</param>
    /// <param name="domain">The translated domain event record.</param>
    /// <param name="field">The field name under test.</param>
    /// <param name="type">The type the published field states, or null when it states none.</param>
    /// <param name="identifies">The identifies target the published field states, or null when it states none.</param>
    /// <param name="carriedField">The type and identifies target the domain event field carries.</param>
    /// <param name="findings">The list that receives the finding this check raises.</param>
    private static void CheckFieldParity(
        Record published,
        string label,
        Record domain,
        string field,
        string? type,
        string? identifies,
        (string? Type, string? Identifies) carriedField,
        List<Finding> findings)
    {
        var drift = new List<string>();

        if (type is { Length: > 0 } && carriedField.Type is { Length: > 0 }
            && !string.Equals(type, carriedField.Type, StringComparison.Ordinal))
        {
            drift.Add($"type '{type}' against '{carriedField.Type}'");
        }

        if (identifies is { Length: > 0 } && carriedField.Identifies is { Length: > 0 }
            && !string.Equals(identifies, carriedField.Identifies, StringComparison.Ordinal))
        {
            drift.Add($"identifies '{identifies}' against '{carriedField.Identifies}'");
        }

        if (drift.Count > 0)
        {
            findings.Add(new Finding("contract-event-type-drift", $"{label} '{published.Id}' field '{field}' disagrees with translated domain event '{domain.Id}': {string.Join(", ", drift)}.", published.File, published.Line, SubjectOf(published)));
        }
    }

    /// <summary>Reports each personal or sensitive field of an outbound integration event whose specific data class its external system does not declare in processes. A field's specific data class is the class the field names, the class naming the field in its fields list, or the class an aggregate data field of the same name names; another data class of the same classification on a processed aggregate declares nothing for the field.</summary>
    /// <param name="model">The loaded project model that resolves the external system and each aggregate it processes.</param>
    /// <param name="published">The integration event record whose outbound fields are read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPersonalFields(ProjectModel model, Record published, List<Finding> findings)
    {
        if (published.Field(RecordFields.Direction) != "send"
            || published.Raw.ValueKind != JsonValueKind.Object
            || !published.Raw.TryGetProperty(RecordFields.Fields, out var payload)
            || payload.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        var declared = DeclaredProcesses(model, published);

        foreach (var entry in payload.EnumerateArray())
        {
            var classification = Str(entry, RecordFields.Classification);

            if (classification is not ("personal" or "sensitive")
                || Str(entry, RecordFields.Name) is not { Length: > 0 } field)
            {
                continue;
            }

            if (!IsDeclared(declared, field, Str(entry, RecordFields.DataClass)))
            {
                var via = published.Field(RecordFields.Via) ?? "none";

                findings.Add(new Finding("integration-event-pii-undeclared", $"Integration event '{published.Id}' publishes {classification} field '{field}' that external system '{via}' does not declare in processes.", published.File, published.Line, SubjectOf(published)));
            }
        }
    }

    /// <summary>The processes entries the external system an integration event travels via declares: each entry's aggregate when it resolves, with the one data class the entry names.</summary>
    /// <param name="model">The loaded project model that resolves the external system and each aggregate it processes.</param>
    /// <param name="published">The integration event record whose via target is read.</param>
    /// <returns>Each declared processes entry as its resolved aggregate and named data class.</returns>
    private static List<(Record? Aggregate, string DataClass)> DeclaredProcesses(ProjectModel model, Record published)
    {
        var declared = new List<(Record? Aggregate, string DataClass)>();

        if (published.Field(RecordFields.Via) is not { Length: > 0 } via
            || !model.ById.TryGetValue(Identifiers.BaseId(via), out var system)
            || system.Type != RecordTypes.ExternalSystem
            || system.Raw.ValueKind != JsonValueKind.Object
            || !system.Raw.TryGetProperty(RecordFields.Processes, out var processes)
            || processes.ValueKind != JsonValueKind.Array)
        {
            return declared;
        }

        foreach (var entry in processes.EnumerateArray())
        {
            if (Str(entry, RecordFields.DataClass) is not { Length: > 0 } dataClass)
            {
                continue;
            }

            Record? aggregate = null;

            if (Str(entry, RecordFields.Aggregate) is { Length: > 0 } aggregateId
                && model.ById.TryGetValue(Identifiers.BaseId(aggregateId), out var resolved)
                && resolved.Type == RecordTypes.Aggregate)
            {
                aggregate = resolved;
            }

            declared.Add((aggregate, dataClass));
        }

        return declared;
    }

    /// <summary>Whether a processes entry declares the specific data class of one outbound field: the entry names the field, names the data class the field itself names, names a data class whose fields list holds the field, or names the data class an aggregate data field of the same name names.</summary>
    /// <param name="declared">Each processes entry the external system declares, as its resolved aggregate and named data class.</param>
    /// <param name="field">The outbound field name under test.</param>
    /// <param name="fieldDataClass">The data class the field itself names, or null when it names none.</param>
    /// <returns>True when a declared entry is the field's specific data class; otherwise false.</returns>
    private static bool IsDeclared(IReadOnlyList<(Record? Aggregate, string DataClass)> declared, string field, string? fieldDataClass)
    {
        foreach (var (aggregate, dataClass) in declared)
        {
            if (dataClass == field
                || (fieldDataClass is { Length: > 0 } && dataClass == fieldDataClass)
                || (aggregate is not null && DataClassFieldsOf(aggregate, dataClass).Contains(field))
                || (aggregate is not null && AggregateFieldDataClass(aggregate, field) == dataClass))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The field names one named data class of one aggregate lists in its fields, in array or map form.</summary>
    /// <param name="aggregate">The aggregate record whose dataClasses field is read.</param>
    /// <param name="dataClass">The data class name whose fields are read.</param>
    /// <returns>Each field name the named data class lists.</returns>
    private static HashSet<string> DataClassFieldsOf(Record aggregate, string dataClass)
    {
        var fields = new HashSet<string>(StringComparer.Ordinal);

        if (aggregate.Raw.ValueKind != JsonValueKind.Object || !aggregate.Raw.TryGetProperty(RecordFields.DataClasses, out var classes))
        {
            return fields;
        }

        JsonElement? listed = null;

        if (classes.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in classes.EnumerateArray())
            {
                if (Str(entry, RecordFields.Name) == dataClass)
                {
                    listed = entry;
                    break;
                }
            }
        }
        else if (classes.ValueKind == JsonValueKind.Object && classes.TryGetProperty(dataClass, out var byName))
        {
            listed = byName;
        }

        if (listed is { ValueKind: JsonValueKind.Object }
            && listed.Value.TryGetProperty(RecordFields.Fields, out var names)
            && names.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in names.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
                {
                    fields.Add(name);
                }
            }
        }

        return fields;
    }

    /// <summary>The data class one aggregate data field names, when a data field of the name states one.</summary>
    /// <param name="aggregate">The aggregate record whose data field is read.</param>
    /// <param name="field">The data field name under test.</param>
    /// <returns>The data class the named data field states, or null when no data field of the name states one.</returns>
    private static string? AggregateFieldDataClass(Record aggregate, string field)
    {
        if (aggregate.Raw.ValueKind != JsonValueKind.Object
            || !aggregate.Raw.TryGetProperty(RecordFields.Data, out var data)
            || data.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var entry in data.EnumerateArray())
        {
            if (Str(entry, RecordFields.Name) == field)
            {
                return Str(entry, RecordFields.DataClass);
            }
        }

        return null;
    }
}
