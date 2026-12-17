using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Verify.Probes;

/// <summary>
///     The scenario probes the project model holds: every scenario record with a
///     probe object, optionally narrowed to one carrying use case.
/// </summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
internal static class ProbeCollector
{
    /// <summary>Collects the scenario probes of the model.</summary>
    /// <param name="model">The built project model holding the scenario records.</param>
    /// <param name="useCase">The use-case id to keep, or null for every probe.</param>
    /// <param name="error">The usage error when the use case is unknown, or null.</param>
    /// <returns>The probes in file then line order.</returns>
    public static IReadOnlyList<ProbeCase> Collect(ProjectModel model, string? useCase, out string? error)
    {
        error = null;

        if (useCase is { Length: > 0 })
        {
            var known = model.Records.Any(record =>
                !record.Derived
                && string.Equals(record.Id, useCase, StringComparison.Ordinal)
                && string.Equals(record.Type, RecordTypes.UseCase, StringComparison.Ordinal));

            if (!known)
            {
                var names = model.Records
                    .Where(record => !record.Derived && string.Equals(record.Type, RecordTypes.UseCase, StringComparison.Ordinal))
                    .Select(record => record.Id)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .Take(5)
                    .ToList();

                error = names.Count == 0
                    ? $"Unknown use case '{useCase}': this project declares no use cases."
                    : $"Unknown use case '{useCase}'. Use one of: {string.Join(", ", names)}.";

                return [];
            }
        }

        var probes = new List<ProbeCase>();

        foreach (var record in model.Records
            .Where(record => !record.Derived && string.Equals(record.Type, RecordTypes.Scenario, StringComparison.Ordinal))
            .OrderBy(record => record.File, StringComparer.Ordinal)
            .ThenBy(record => record.Line))
        {
            if (record.Raw.ValueKind != JsonValueKind.Object
                || !record.Raw.TryGetProperty("probe", out var probe)
                || probe.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (useCase is { Length: > 0 } && !string.Equals(record.PageId, useCase, StringComparison.Ordinal))
            {
                continue;
            }

            probes.Add(ReadProbe(record, probe));
        }

        return probes;
    }

    /// <summary>Reads one scenario probe from its JSON object.</summary>
    /// <param name="record">The scenario record holding the probe.</param>
    /// <param name="probe">The probe JSON object.</param>
    /// <returns>The probe case.</returns>
    private static ProbeCase ReadProbe(Record record, JsonElement probe)
    {
        var asPerson = TextOf(probe, "as");

        if (probe.TryGetProperty("steps", out var rawSteps) && rawSteps.ValueKind == JsonValueKind.Array)
        {
            var steps = new List<ProbeStep>();

            foreach (var rawStep in rawSteps.EnumerateArray())
            {
                if (rawStep.ValueKind == JsonValueKind.Object)
                {
                    steps.Add(ReadStep(rawStep, asPerson));
                }
            }

            if (steps.Count > 0)
            {
                var final = steps[^1];

                return new ProbeCase(
                    record.Id,
                    record.PageId ?? "",
                    record.File,
                    record.Line,
                    final.As,
                    final.Method,
                    final.Path,
                    final.Body,
                    final.Status,
                    final.Refusal,
                    final.Fields,
                    steps,
                    asPerson);
            }
        }

        var step = ReadStep(probe, null);

        return new ProbeCase(
            record.Id,
            record.PageId ?? "",
            record.File,
            record.Line,
            step.As,
            step.Method,
            step.Path,
            step.Body,
            step.Status,
            step.Refusal,
            step.Fields);
    }

    /// <summary>Reads one probe step from its JSON object, inheriting the probe caller when the step names none.</summary>
    /// <param name="holder">The step JSON object, or the probe object of a single-step probe.</param>
    /// <param name="inheritedAs">The probe-level cast person id a step without its own as inherits.</param>
    /// <returns>The probe step.</returns>
    private static ProbeStep ReadStep(JsonElement holder, string? inheritedAs)
    {
        var asPerson = TextOf(holder, "as") ?? inheritedAs;
        var request = holder.TryGetProperty("request", out var current) && current.ValueKind == JsonValueKind.Object
            ? current
            : default;
        var expect = holder.TryGetProperty("expect", out var wanted) && wanted.ValueKind == JsonValueKind.Object
            ? wanted
            : default;
        // A missing method or path stays empty and a missing status stays 0: InvalidReasonOf names the gap.
        // No default is supplied, so an incomplete probe never runs as though it named GET, /, or 200.
        var method = request.ValueKind == JsonValueKind.Object ? TextOf(request, "method") ?? "" : "";
        var path = request.ValueKind == JsonValueKind.Object ? TextOf(request, "path") ?? "" : "";
        JsonNode? body = null;

        if (request.ValueKind == JsonValueKind.Object
            && request.TryGetProperty("body", out var rawBody)
            && rawBody.ValueKind != JsonValueKind.Undefined
            && rawBody.ValueKind != JsonValueKind.Null)
        {
            body = JsonNode.Parse(rawBody.GetRawText());
        }

        var status = 0;

        if (expect.ValueKind == JsonValueKind.Object
            && expect.TryGetProperty("status", out var rawStatus)
            && rawStatus.ValueKind == JsonValueKind.Number
            && rawStatus.TryGetInt32(out var parsed))
        {
            status = parsed;
        }

        var refusal = expect.ValueKind == JsonValueKind.Object ? TextOf(expect, "refusal") : null;
        var fields = new List<ProbeFieldCheck>();

        if (expect.ValueKind == JsonValueKind.Object
            && expect.TryGetProperty("fields", out var rawFields)
            && rawFields.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in rawFields.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var fieldPath = TextOf(entry, "path") ?? "/";
                JsonNode? equals = null;
                var hasEquals = false;
                bool? present = null;

                if (entry.TryGetProperty("equals", out var rawEquals)
                    && rawEquals.ValueKind != JsonValueKind.Undefined)
                {
                    hasEquals = true;
                    equals = rawEquals.ValueKind == JsonValueKind.Null ? null : JsonNode.Parse(rawEquals.GetRawText());
                }

                if (entry.TryGetProperty("present", out var rawPresent)
                    && (rawPresent.ValueKind == JsonValueKind.True || rawPresent.ValueKind == JsonValueKind.False))
                {
                    present = rawPresent.ValueKind == JsonValueKind.True;
                }

                fields.Add(new ProbeFieldCheck(fieldPath, equals, hasEquals, present));
            }
        }

        var save = new Dictionary<string, string>(StringComparer.Ordinal);

        if (holder.TryGetProperty("save", out var rawSave) && rawSave.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in rawSave.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.String && entry.Value.GetString() is { Length: > 0 } pointer)
                {
                    save[entry.Name] = pointer;
                }
            }
        }

        return new ProbeStep(asPerson, method, path, body, status, refusal, fields, save);
    }

    /// <summary>The reason one probe cannot run as written, or null when every step names a method, a path, and an expected status.</summary>
    /// <param name="probe">The probe under inspection.</param>
    /// <returns>The missing or invalid request or expectation members joined with commas, or null when the probe is complete.</returns>
    public static string? InvalidReasonOf(ProbeCase probe)
    {
        var reasons = new List<string>();

        for (var index = 0; index < probe.Steps.Count; index++)
        {
            var step = probe.Steps[index];
            var prefix = probe.Steps.Count > 1 ? $"step {index + 1}: " : "";

            if (string.IsNullOrWhiteSpace(step.Method))
            {
                reasons.Add(prefix + "missing request.method");
            }

            if (string.IsNullOrWhiteSpace(step.Path))
            {
                reasons.Add(prefix + "missing request.path");
            }

            if (step.Status == 0)
            {
                reasons.Add(prefix + "missing expect.status");
            }
            else if (step.Status is < 100 or > 599)
            {
                reasons.Add(prefix + $"expect.status {step.Status} is outside 100 to 599");
            }
        }

        return reasons.Count == 0 ? null : string.Join(", ", reasons);
    }

    /// <summary>Reads one string member of a JSON object, or null when it is missing or not a string.</summary>
    /// <param name="holder">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement holder, string name) =>
        holder.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
