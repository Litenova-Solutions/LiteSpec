using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The compensation checks: a reaction that undoes a committed step names that step's use case in compensates, runs another use case, and answers an event the undone use case does not raise; every committed inline or after-commit effect states its compensating action, and every process step states the command that compensates it, so a failed later step undoes the earlier steps in reverse order.</summary>
/// <follows>litespec/core/automation#name-the-step-a-compensating-reaction-undoes</follows>
internal static class CompensationChecks
{
    /// <summary>The reaction field naming the use case a compensating reaction undoes.</summary>
    const string Compensates = "compensates";

    /// <summary>Reports each compensating reaction whose target is no command, which runs the step it undoes, or which answers an event the undone step raises; each committed inline or after-commit effect with no compensation; and each process step with no compensating command, or compensated by its own run command.</summary>
    /// <param name="model">The loaded project model that holds every reaction, use case and event.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var reaction in model.Records.Where(record => record.Type == RecordTypes.Reaction))
        {
            if (reaction.Field(Compensates) is not { Length: > 0 } compensatedId)
            {
                continue;
            }

            // An unknown identifier is reference-unknown through the citation checks.
            if (!model.ById.TryGetValue(Identifiers.BaseId(compensatedId), out var compensated))
            {
                continue;
            }

            if (compensated.Type != RecordTypes.UseCase)
            {
                findings.Add(new Finding("compensation-target-invalid", $"Reaction '{reaction.Id}' compensates '{compensatedId}', which is a {compensated.Type}.", reaction.File, reaction.Line, SubjectOf(reaction)));
                continue;
            }

            var kind = compensated.Field(RecordFields.Kind);

            if (kind != "command")
            {
                findings.Add(new Finding(
                    "compensation-target-invalid",
                    kind is null
                        ? $"Reaction '{reaction.Id}' compensates '{compensatedId}', which has no kind."
                        : $"Reaction '{reaction.Id}' compensates '{compensatedId}', which is a {kind}.",
                    reaction.File,
                    reaction.Line,
                    SubjectOf(reaction)));
            }

            if (reaction.EdgeIds(RecordFields.Runs).Contains(compensatedId, StringComparer.Ordinal))
            {
                findings.Add(new Finding(
                    "compensation-target-invalid",
                    $"Reaction '{reaction.Id}' compensates '{compensatedId}' and runs it; a compensating reaction runs the undo, not the undone step.",
                    reaction.File,
                    reaction.Line,
                    SubjectOf(reaction)));
            }

            // The trigger check is a minimum: it reports a trigger the compensated use case
            // lists in its raises, which is the step's own success fact. Whether the trigger
            // reports a later step's failure is left to a reviewer.
            var raised = new HashSet<string>(
                compensated.Ids(RecordFields.Raises).Select(id => Identifiers.BaseId(id)),
                StringComparer.Ordinal);

            foreach (var trigger in ReactionEventTriggers(reaction).Order(StringComparer.Ordinal))
            {
                if (raised.Contains(Identifiers.BaseId(trigger)))
                {
                    findings.Add(new Finding(
                        "compensation-trigger-invalid",
                        $"Reaction '{reaction.Id}' compensates '{compensatedId}' and answers '{trigger}', which '{compensatedId}' raises.",
                        reaction.File,
                        reaction.Line,
                        SubjectOf(reaction)));
                }
            }
        }

        CheckEffectCoverage(model, findings);
        CheckProcessStepCoverage(model, findings);
    }

    /// <summary>Reports each command use-case effect that commits inline or after the commit, sends or calls outside the transaction, and states no compensating action. A query commits nothing, so its effects state no compensation.</summary>
    /// <param name="model">The loaded project model that holds every use case record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckEffectCoverage(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in model.Records.Where(record => record.Type == RecordTypes.UseCase && record.Field(RecordFields.Kind) == "command"))
        {
            foreach (var entry in EffectEntries(useCase))
            {
                var timing = Str(entry, RecordFields.Timing);

                if (timing is not ("inline" or "after-commit"))
                {
                    continue;
                }

                foreach (var verb in new[] { RecordFields.Sends, RecordFields.Calls })
                {
                    if (Str(entry, verb) is { Length: > 0 } target
                        && Str(entry, RecordFields.Compensation) is not { Length: > 0 })
                    {
                        findings.Add(new Finding(
                            "compensation-missing",
                            $"Use case '{useCase.Id}' {verb} '{target}' with {timing} timing and no compensation; a committed effect states its compensating action.",
                            useCase.File,
                            useCase.Line,
                            SubjectOf(useCase)));
                    }
                }
            }
        }
    }

    /// <summary>Reports each process step that states no compensating command, whose compensating command is the step's own run command, or whose compensatedBy names no command use case. Tenant-erasure steps erase for good and state none.</summary>
    /// <param name="model">The loaded project model that holds every process record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckProcessStepCoverage(ProjectModel model, List<Finding> findings)
    {
        foreach (var process in model.Records.Where(record => !record.Derived && record.Type == RecordTypes.Process))
        {
            if (process.Field(RecordFields.Erases) == "tenant")
            {
                continue;
            }

            foreach (var step in ProcessStepChecks.StepsOf(process))
            {
                if (step.CompensatedBy.Length == 0)
                {
                    findings.Add(new Finding(
                        "compensation-missing",
                        $"Process '{process.Id}' step '{step.Id}' runs '{step.Runs}' with no compensatedBy; a committed step states the command that undoes it in reverse order.",
                        process.File,
                        process.Line,
                        SubjectOf(process)));
                }
                else if (Identifiers.BaseId(step.CompensatedBy) == Identifiers.BaseId(step.Runs))
                {
                    findings.Add(new Finding(
                        "compensation-missing",
                        $"Process '{process.Id}' step '{step.Id}' is compensated by '{step.CompensatedBy}', the command it runs; compensation undoes a step in reverse order with another command.",
                        process.File,
                        process.Line,
                        SubjectOf(process)));
                }
                else if (model.ById.TryGetValue(Identifiers.BaseId(step.CompensatedBy), out var undo)
                    && (undo.Type != RecordTypes.UseCase || undo.Field(RecordFields.Kind) != "command"))
                {
                    var named = undo.Type != RecordTypes.UseCase
                        ? $"a {undo.Type}"
                        : $"a {undo.Field(RecordFields.Kind) ?? "use case with no kind"}";

                    findings.Add(new Finding(
                        "compensation-missing",
                        $"Process '{process.Id}' step '{step.Id}' is compensated by '{step.CompensatedBy}', which is {named}; compensation runs a command use case.",
                        process.File,
                        process.Line,
                        SubjectOf(process)));
                }
            }
        }
    }
}
