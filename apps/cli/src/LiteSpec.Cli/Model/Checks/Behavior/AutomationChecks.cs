using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The automation checks: each reaction is triggered by its own module's domain events, by module events of modules it depends on, or by inbound integration events, each reaction and job declares the outcomes it can reach, and each job carries a schedule a tool can read.</summary>
/// <follows>litespec/core/automation#trigger-every-reaction-from-its-declared-events</follows>
/// <follows>litespec/core/automation#declare-the-outcomes-of-each-reaction-and-job</follows>
/// <follows>litespec/core/automation#keep-failure-handling-on-the-reaction-or-job</follows>
/// <follows>litespec/core/automation#run-every-job-from-its-declared-kind</follows>
internal static class AutomationChecks
{
    /// <summary>The run outcomes a reaction or job may declare.</summary>
    private static readonly string[] Outcomes = ["completed", "skipped", "suppressed", "failed", "retry-scheduled", "nothing-selected"];

    /// <summary>Reports each reaction or job that declares no outcomes, an outcome outside the closed set, an outcome named twice, or an outcome with no meaning.</summary>
    /// <param name="model">The loaded project model that holds every reaction and job record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunOutcomes(ProjectModel model, List<Finding> findings)
    {
        foreach (var record in model.Records.Where(record => record.Type is RecordTypes.Reaction or RecordTypes.Job))
        {
            if (!record.Raw.TryGetProperty(RecordFields.Outcomes, out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
            {
                findings.Add(new Finding("record-invalid", $"{Label(record.Type)} '{record.Id}' declares no outcomes.", record.File, record.Line, SubjectOf(record)));
                continue;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var entry in list.EnumerateArray())
            {
                var name = Str(entry, RecordFields.Name);

                if (name is null || Str(entry, RecordFields.Meaning) is not { Length: > 0 })
                {
                    findings.Add(new Finding("record-invalid", $"{Label(record.Type)} '{record.Id}' holds an outcome with no name and no meaning.", record.File, record.Line, SubjectOf(record)));
                    continue;
                }

                if (!Outcomes.Contains(name, StringComparer.Ordinal))
                {
                    findings.Add(new Finding("record-invalid", $"{Label(record.Type)} '{record.Id}' declares outcome '{name}' outside {string.Join(", ", Outcomes)}.", record.File, record.Line, SubjectOf(record)));
                }
                else if (!seen.Add(name))
                {
                    findings.Add(new Finding("record-key-duplicate", $"{Label(record.Type)} '{record.Id}' declares outcome '{name}' twice.", record.File, record.Line, SubjectOf(record)));
                }
            }
        }
    }

    /// <summary>Reports a reaction or job that states its failure handling on an effect entry instead of on the record, and each retry failure handling that lacks a dead letter stating both after and action with a surface or a runbook.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunOnFailurePlacement(ProjectModel model, List<Finding> findings)
    {
        foreach (var record in model.Records.Where(record => !record.Derived && record.Type is RecordTypes.Reaction or RecordTypes.Job))
        {
            foreach (var entry in EffectEntries(record))
            {
                if (entry.TryGetProperty(RecordFields.OnFailure, out _))
                {
                    findings.Add(new Finding(
                        "on-failure-placement-invalid",
                        $"{Label(record.Type)} '{record.Id}' states onFailure in an effect entry; state it on the record instead.",
                        record.File, record.Line, SubjectOf(record)));
                    break;
                }
            }
        }

        foreach (var record in model.Records.Where(record => !record.Derived))
        {
            CheckDeadLetter(record, findings);
        }
    }

    /// <summary>Reports each retry failure handling on one record, on the record or in an effect entry, that states no dead letter with both after and action or names neither a surface nor a runbook.</summary>
    /// <param name="record">The record whose failure handling is read.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDeadLetter(Record record, List<Finding> findings)
    {
        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.OnFailure, out var own)
            && own.ValueKind == JsonValueKind.Object)
        {
            ReportDeadLetter(record, own, "onFailure", findings);
        }

        foreach (var entry in EffectEntries(record))
        {
            if (entry.TryGetProperty(RecordFields.OnFailure, out var failure)
                && failure.ValueKind == JsonValueKind.Object)
            {
                ReportDeadLetter(record, failure, "effect onFailure", findings);
            }
        }
    }

    /// <summary>Reports one retry failure handling that lacks a dead letter stating both after and action, or a surface or a runbook beside it.</summary>
    /// <param name="record">The record that states the failure handling.</param>
    /// <param name="failure">The failure handling object.</param>
    /// <param name="where">Where on the record the handling stands, for the finding words.</param>
    /// <param name="findings">The list that receives the finding this check raises.</param>
    private static void ReportDeadLetter(Record record, JsonElement failure, string where, List<Finding> findings)
    {
        if (Str(failure, RecordFields.Mode) != "retry")
        {
            return;
        }

        var hasDeadLetter = failure.TryGetProperty(RecordFields.DeadLetter, out var deadLetter)
            && deadLetter.ValueKind == JsonValueKind.Object
            && Str(deadLetter, RecordFields.After) is { Length: > 0 }
            && Str(deadLetter, RecordFields.Action) is { Length: > 0 };
        var hasSurface = Str(failure, RecordFields.SurfacesIn) is { Length: > 0 } || Str(failure, RecordFields.Runbook) is { Length: > 0 };

        if (hasDeadLetter && hasSurface)
        {
            return;
        }

        findings.Add(new Finding(
            "dead-letter-incomplete",
            hasDeadLetter
                ? $"{Label(record.Type)} '{record.Id}' states {where} mode 'retry' with a deadLetter stating both after and action but no surfacesIn or runbook."
                : $"{Label(record.Type)} '{record.Id}' states {where} mode 'retry' with no deadLetter stating both after and action.",
            record.File, record.Line, SubjectOf(record)));
    }

    /// <summary>Reports schedule-invalid.</summary>
    /// <param name="model">The loaded project model that holds every job record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunSchedule(ProjectModel model, List<Finding> findings)
    {
        foreach (var job in model.Records.Where(record => record.Type == RecordTypes.Job))
        {
            var structured = StructuredSchedule(job);

            if (job.Field(RecordFields.Kind) == "scheduled" && !structured)
            {
                var missing = !job.Has(RecordFields.Schedule);

                findings.Add(new Finding("schedule-invalid", missing
                    ? $"Job '{job.Id}' runs on time with no structured schedule."
                    : $"Job '{job.Id}' carries a schedule no tool can read.", job.File, job.Line, SubjectOf(job)));
            }
            else if (job.Field(RecordFields.Kind) != "scheduled" && job.Has(RecordFields.Schedule) && !structured)
            {
                findings.Add(new Finding("schedule-invalid", $"Job '{job.Id}' carries a schedule no tool can read.", job.File, job.Line, SubjectOf(job)));
            }
        }
    }

    /// <summary>Decides whether a job carries a schedule a tool can read.</summary>
    /// <param name="job">The job record whose schedule field is inspected.</param>
    /// <returns>True when the schedule object names an interval, a cron form, or startup; otherwise false.</returns>
    internal static bool StructuredSchedule(Record job) =>
        job.Raw.ValueKind == JsonValueKind.Object
        && job.Raw.TryGetProperty(RecordFields.Schedule, out var schedule)
        && schedule.ValueKind == JsonValueKind.Object
        && (Str(schedule, RecordFields.Every) is { Length: > 0 } || Str(schedule, RecordFields.Cron) is { Length: > 0 } || Str(schedule, RecordFields.At) == "startup");

    /// <summary>Reports each reaction with no trigger, a trigger no event holds or that is no event, a domain-event trigger from another module than the reaction's own, an outbound integration-event trigger, and each received integration event no reaction, process or read model consumes. A module event is the declared crossing between modules, so a reaction may answer one from any module.</summary>
    /// <param name="model">The loaded project model that holds every reaction record and event.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunReactionTrigger(ProjectModel model, List<Finding> findings)
    {
        foreach (var reaction in model.Records.Where(record => record.Type == RecordTypes.Reaction))
        {
            var triggers = ReactionEventTriggers(reaction);

            if (triggers.Count == 0)
            {
                findings.Add(new Finding("reference-unknown", $"Reaction '{reaction.Id}' names no trigger.", reaction.File, reaction.Line, SubjectOf(reaction)));
                continue;
            }

            foreach (var trigger in triggers.Order(StringComparer.Ordinal))
            {
                var baseId = Identifiers.BaseId(trigger);

                if (!model.ById.TryGetValue(baseId, out var resolved))
                {
                    findings.Add(new Finding("reference-unknown", $"Reaction '{reaction.Id}' names trigger '{trigger}' which no event holds.", reaction.File, reaction.Line, SubjectOf(reaction)));
                }
                else if (resolved.Type is not (RecordTypes.DomainEvent or RecordTypes.ModuleEvent or RecordTypes.IntegrationEvent))
                {
                    findings.Add(new Finding("reference-unknown", $"Reaction '{reaction.Id}' names trigger '{trigger}' which is a {resolved.Type}.", reaction.File, reaction.Line, SubjectOf(reaction)));
                }
                else if (resolved.Type == RecordTypes.DomainEvent && resolved.Module is { } eventModule && reaction.Module is { } reactionModule && eventModule != reactionModule)
                {
                    findings.Add(new Finding("reaction-trigger-foreign", $"Reaction '{reaction.Id}' in module '{reactionModule}' triggers on domain event '{trigger}' of module '{eventModule}'; it answers a module event or an inbound integration event instead.", reaction.File, reaction.Line, SubjectOf(reaction)));
                }
                else if (resolved.Type == RecordTypes.IntegrationEvent && resolved.Field(RecordFields.Direction) == "send")
                {
                    findings.Add(new Finding("reaction-trigger-foreign", $"Reaction '{reaction.Id}' triggers on outbound integration event '{trigger}'; it answers an inbound integration event instead.", reaction.File, reaction.Line, SubjectOf(reaction)));
                }
            }
        }

        CheckReceiveConsumers(model, findings);
    }

    /// <summary>Reports each received integration event that no reaction triggers on, no process starts from, and no read model copies a field from.</summary>
    /// <param name="model">The loaded project model that holds every reaction, process, read model and integration event record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckReceiveConsumers(ProjectModel model, List<Finding> findings)
    {
        var consumed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var reaction in model.Records.Where(record => record.Type == RecordTypes.Reaction))
        {
            foreach (var trigger in ReactionEventTriggers(reaction))
            {
                consumed.Add(Identifiers.BaseId(trigger));
            }
        }

        foreach (var process in model.Records.Where(record => !record.Derived && record.Type == RecordTypes.Process))
        {
            if (process.Field(RecordFields.TriggeredBy) is { Length: > 0 } triggeredBy)
            {
                consumed.Add(Identifiers.BaseId(triggeredBy));
            }
        }

        foreach (var readModel in model.Records.Where(record => record.Type == RecordTypes.ReadModel))
        {
            foreach (var field in readModel.Objects(RecordFields.Fields))
            {
                if (Str(field, RecordFields.From) is { Length: > 0 } from)
                {
                    consumed.Add(Identifiers.BaseId(from));
                }
            }
        }

        foreach (var received in model.Records.Where(record => !record.Derived
            && record.Type == RecordTypes.IntegrationEvent
            && record.Field(RecordFields.Direction) == "receive"))
        {
            if (!consumed.Contains(received.Id))
            {
                findings.Add(new Finding("integration-event-unused", $"Integration event '{received.Id}' is received but no reaction, process or read model consumes it.", received.File, received.Line, SubjectOf(received)));
            }
        }
    }
}
