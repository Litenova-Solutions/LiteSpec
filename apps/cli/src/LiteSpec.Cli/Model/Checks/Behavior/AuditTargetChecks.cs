using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The audit target checks: an audited use case that changes a record names its target by input, by inputs, by output field, by batch selector, or by per-record aggregate; each input carries identifies unless it is a batch selector, each output field exists, each per-record aggregate exists, and the target kind matches a single input or per-record aggregate.</summary>
/// <follows>litespec/core/use-cases#state-the-audit-position-of-every-command</follows>
/// <follows>litespec/core/audit#declare-which-commands-are-audited</follows>
internal static class AuditTargetChecks
{
    /// <summary>The field name holding the batch selector input in a batch audit target object.</summary>
    private const string ByField = "by";

    /// <summary>Reports an audited use case changing a record with no target, a target naming no identified input, output field, batch input, or per-record aggregate, and a target kind differing from what a single target input or per-record aggregate identifies.</summary>
    /// <param name="model">The loaded project model that holds every use case and the selected extensions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in model.Records.Where(record => record.Type == RecordTypes.UseCase))
        {
            if (!AuditedAudit(useCase, out var audit))
            {
                continue;
            }

            if (!audit.TryGetProperty(RecordFields.Target, out var target)
                || target.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                if (useCase.Ids(RecordFields.Writes).Count > 0)
                {
                    findings.Add(new Finding(
                        "audit-target-missing",
                        $"Use case '{useCase.Id}' changes a record and is audited, but states no audit target.",
                        useCase.File, useCase.Line, SubjectOf(useCase)));
                }

                continue;
            }

            if (target.ValueKind == JsonValueKind.Array)
            {
                CheckComposite(useCase, target, findings);
                continue;
            }

            if (target.ValueKind == JsonValueKind.Object)
            {
                CheckObjectTarget(model, useCase, audit, target, findings);
                continue;
            }

            if (target.ValueKind != JsonValueKind.String || target.GetString() is not { Length: > 0 } name)
            {
                if (useCase.Ids(RecordFields.Writes).Count > 0)
                {
                    findings.Add(new Finding(
                        "audit-target-missing",
                        $"Use case '{useCase.Id}' changes a record and is audited, but states no audit target.",
                        useCase.File, useCase.Line, SubjectOf(useCase)));
                }

                continue;
            }

            CheckSingle(useCase, audit, name, findings);
        }
    }

    /// <summary>Reports a single target naming no identified input, and a target kind differing from what it identifies.</summary>
    /// <param name="useCase">The audited use case record.</param>
    /// <param name="audit">The audit block holding the target kind.</param>
    /// <param name="target">The input name the target states.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSingle(Record useCase, JsonElement audit, string target, List<Finding> findings)
    {
        var input = useCase.Objects(RecordFields.Inputs)
            .FirstOrDefault(entry => string.Equals(Str(entry, RecordFields.Name), target, StringComparison.Ordinal));

        if (input.ValueKind != JsonValueKind.Object)
        {
            findings.Add(new Finding(
                "audit-target-unknown",
                $"Use case '{useCase.Id}' names audit target '{target}', which no input of the use case carries.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
            return;
        }

        var identifies = Str(input, RecordFields.Identifies);

        if (identifies is not { Length: > 0 })
        {
            findings.Add(new Finding(
                "audit-target-unknown",
                $"Use case '{useCase.Id}' names audit target '{target}', whose input carries no identifies.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
            return;
        }

        var targetKind = Str(audit, RecordFields.TargetKind);

        if (targetKind is { Length: > 0 } && !string.Equals(targetKind, identifies, StringComparison.Ordinal))
        {
            findings.Add(new Finding(
                "audit-target-kind-drift",
                $"Use case '{useCase.Id}' states audit target kind '{targetKind}', but its target input '{target}' identifies '{identifies}'.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
        }
    }

    /// <summary>Reports a composite target naming no identified input; the stated kind is not held to any one input.</summary>
    /// <param name="useCase">The audited use case record.</param>
    /// <param name="target">The target array of input names.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckComposite(Record useCase, JsonElement target, List<Finding> findings)
    {
        foreach (var entry in target.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || entry.GetString() is not { Length: > 0 } name)
            {
                continue;
            }

            var input = useCase.Objects(RecordFields.Inputs)
                .FirstOrDefault(candidate => string.Equals(Str(candidate, RecordFields.Name), name, StringComparison.Ordinal));

            if (input.ValueKind != JsonValueKind.Object)
            {
                findings.Add(new Finding(
                    "audit-target-unknown",
                    $"Use case '{useCase.Id}' names audit target '{name}', which no input of the use case carries.",
                    useCase.File, useCase.Line, SubjectOf(useCase)));
                continue;
            }

            if (Str(input, RecordFields.Identifies) is not { Length: > 0 })
            {
                findings.Add(new Finding(
                    "audit-target-unknown",
                    $"Use case '{useCase.Id}' names audit target '{name}', whose input carries no identifies.",
                    useCase.File, useCase.Line, SubjectOf(useCase)));
            }
        }
    }

    /// <summary>Checks an object-shaped audit target: output field, batch selector, or per-record aggregate.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record.</param>
    /// <param name="useCase">The audited use case record.</param>
    /// <param name="audit">The audit block holding the target kind.</param>
    /// <param name="target">The structured target object.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckObjectTarget(ProjectModel model, Record useCase, JsonElement audit, JsonElement target, List<Finding> findings)
    {
        if (target.TryGetProperty(RecordFields.Kind, out _))
        {
            var kind = Str(target, RecordFields.Kind);

            if (string.Equals(kind, "batch", StringComparison.Ordinal))
            {
                CheckBatchTarget(useCase, target, findings);
                return;
            }

            if (string.Equals(kind, "per-record", StringComparison.Ordinal))
            {
                CheckPerRecordTarget(model, useCase, audit, target, findings);
                return;
            }

            findings.Add(new Finding(
                "audit-target-unknown",
                $"Use case '{useCase.Id}' states unknown audit target kind '{kind ?? ""}'.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
            return;
        }

        if (target.TryGetProperty(RecordFields.From, out _))
        {
            var from = Str(target, RecordFields.From);

            if (!string.Equals(from, "outputs", StringComparison.Ordinal))
            {
                findings.Add(new Finding(
                    "audit-target-unknown",
                    $"Use case '{useCase.Id}' names audit target source '{from ?? ""}', which is not 'outputs'.",
                    useCase.File, useCase.Line, SubjectOf(useCase)));
                return;
            }

            CheckFromOutput(useCase, target, findings);
            return;
        }

        if (target.TryGetProperty(RecordFields.Field, out _))
        {
            CheckFromOutput(useCase, target, findings);
            return;
        }

        if (useCase.Ids(RecordFields.Writes).Count > 0)
        {
            findings.Add(new Finding(
                "audit-target-missing",
                $"Use case '{useCase.Id}' changes a record and is audited, but states no audit target.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
        }
    }

    /// <summary>Reports a batch target missing its selector input field or naming an input the use case does not declare; batch cutoff inputs do not require identifies.</summary>
    /// <param name="useCase">The audited use case record.</param>
    /// <param name="target">The batch target object.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckBatchTarget(Record useCase, JsonElement target, List<Finding> findings)
    {
        var by = Str(target, ByField);

        if (by is not { Length: > 0 })
        {
            findings.Add(new Finding(
                "audit-target-missing",
                $"Use case '{useCase.Id}' names a batch audit target with no 'by' input field.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
            return;
        }

        if (!useCase.Objects(RecordFields.Inputs).Any(entry => string.Equals(Str(entry, RecordFields.Name), by, StringComparison.Ordinal)))
        {
            findings.Add(new Finding(
                "audit-target-unknown",
                $"Use case '{useCase.Id}' names batch audit target field '{by}', which no input of the use case carries.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
        }
    }

    /// <summary>Reports a per-record target missing its aggregate identifier, naming no declared aggregate record, or drifting from targetKind.</summary>
    /// <param name="model">The loaded project model that holds every aggregate record.</param>
    /// <param name="useCase">The audited use case record.</param>
    /// <param name="audit">The audit block holding the target kind.</param>
    /// <param name="target">The per-record target object.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPerRecordTarget(ProjectModel model, Record useCase, JsonElement audit, JsonElement target, List<Finding> findings)
    {
        var aggregate = Str(target, RecordFields.Aggregate);

        if (aggregate is not { Length: > 0 })
        {
            findings.Add(new Finding(
                "audit-target-missing",
                $"Use case '{useCase.Id}' names a per-record audit target with no aggregate.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
            return;
        }

        if (!model.ById.TryGetValue(aggregate, out var resolved) || resolved.Type != RecordTypes.Aggregate)
        {
            findings.Add(new Finding(
                "audit-target-unknown",
                $"Use case '{useCase.Id}' names per-record audit target '{aggregate}', which names no declared aggregate.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
            return;
        }

        var targetKind = Str(audit, RecordFields.TargetKind);

        if (targetKind is { Length: > 0 } && !string.Equals(targetKind, aggregate, StringComparison.Ordinal))
        {
            findings.Add(new Finding(
                "audit-target-kind-drift",
                $"Use case '{useCase.Id}' states audit target kind '{targetKind}', but its per-record target names '{aggregate}'.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
        }
    }

    /// <summary>Reports a target read from an output field missing its field name or naming no output field of the use case.</summary>
    /// <param name="useCase">The audited use case record.</param>
    /// <param name="target">The target object holding the output field.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFromOutput(Record useCase, JsonElement target, List<Finding> findings)
    {
        var field = Str(target, RecordFields.Field);

        if (field is not { Length: > 0 })
        {
            findings.Add(new Finding(
                "audit-target-missing",
                $"Use case '{useCase.Id}' names an output audit target with no field.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
            return;
        }

        if (!OutputFieldsOf(useCase).Contains(field, StringComparer.Ordinal))
        {
            findings.Add(new Finding(
                "audit-target-unknown",
                $"Use case '{useCase.Id}' names audit target output field '{field}', which no output field of the use case carries.",
                useCase.File, useCase.Line, SubjectOf(useCase)));
        }
    }

    /// <summary>The output field names of a use case: its command array output, or its query groups flattened.</summary>
    /// <param name="useCase">The use case record whose output is read.</param>
    /// <returns>The output field names.</returns>
    private static List<string> OutputFieldsOf(Record useCase)
    {
        var fields = new List<string>();

        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Outputs, out var output))
        {
            return fields;
        }

        if (output.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in output.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.Object
                    && Str(entry, RecordFields.Name) is { Length: > 0 } name)
                {
                    fields.Add(name);
                }
            }

            return fields;
        }

        if (output.ValueKind == JsonValueKind.Object
            && output.TryGetProperty(RecordFields.Include, out var include)
            && include.ValueKind == JsonValueKind.Object)
        {
            foreach (var group in include.EnumerateObject())
            {
                if (group.Value.ValueKind != JsonValueKind.Object
                    || !group.Value.TryGetProperty(RecordFields.Fields, out var array)
                    || array.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var entry in array.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.Object
                        && Str(entry, RecordFields.Name) is { Length: > 0 } name)
                    {
                        fields.Add(name);
                    }
                }
            }
        }

        return fields;
    }

    /// <summary>Whether the use case is audited: its audit block carries level required or optional.</summary>
    /// <param name="useCase">The use case record whose audit block is read.</param>
    /// <param name="audit">The audit block, when the use case is audited.</param>
    /// <returns>True when the audit block carries an audited level; otherwise false.</returns>
    private static bool AuditedAudit(Record useCase, out JsonElement audit)
    {
        audit = default;

        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Audit, out var value)
            || value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (Str(value, RecordFields.Level) is not ("required" or "optional"))
        {
            return false;
        }

        audit = value;
        return true;
    }
}
