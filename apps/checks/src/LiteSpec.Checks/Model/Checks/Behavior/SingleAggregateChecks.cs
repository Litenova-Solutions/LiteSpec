using System.Text.Json;
using LiteSpec.Cli.Model.Checks.RecordShape;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The single-aggregate checks: a command changes one aggregate instance, a command writing one aggregate sits under that aggregate, an atomic co-writing command may sit under its primary aggregate when its writes include it, and a non-atomic or unowned multi-aggregate command sits at module level.</summary>
/// <follows>litespec/core/use-cases#change-one-aggregate-in-each-command</follows>
internal static class SingleAggregateChecks
{
    /// <summary>Reports a command writing more than one aggregate without a boundBy rule governing it and naming a decision, a command writing one aggregate at module level, and a command under an aggregate whose writes exclude that aggregate or co-write without atomic consistency.</summary>
    /// <param name="model">The loaded project model that holds every use case and decision.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var useCase in model.Records.Where(record =>
            !record.Derived && record.Type == RecordTypes.UseCase && record.Field(RecordFields.Kind) == "command"))
        {
            CheckWrites(model, useCase, findings);
            CheckModuleLevel(model, useCase, findings);
        }
    }

    /// <summary>Reports a command whose writes name more than one aggregate, unless a rule governing the use case is named in its consistency boundBy and names a decision in basedOn.</summary>
    /// <param name="model">The loaded project model that resolves each written aggregate and holds every decision.</param>
    /// <param name="useCase">The command whose writes are judged.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckWrites(ProjectModel model, Record useCase, List<Finding> findings)
    {
        // A name no aggregate holds is reference-unknown, so only held aggregates count here.
        var written = WrittenAggregates(model, useCase);

        if (written.Count < 2)
        {
            return;
        }

        // A decision records the judgment that two aggregates belong in one transaction. The use
        // case cites the invariant in consistency boundBy, and that rule names the decision in
        // basedOn, so every link points up: use case to rule by boundBy, rule to decision by basedOn.
        if (BasedOnDecision(model, useCase))
        {
            return;
        }

        findings.Add(new Finding(
            "use-case-writes-invalid",
            $"Command '{useCase.Id}' writes {written.Count} aggregates ('{string.Join("', '", written)}'); a command changes one aggregate, or a rule that governs the use case is named in its consistency boundBy and names its decision in basedOn.",
            useCase.File,
            useCase.Line,
            SubjectOf(useCase)));
    }

    /// <summary>Reports a command writing one aggregate at module level, where only commands writing two or more aggregates sit, and a command under an aggregate whose writes exclude that aggregate or write two or more aggregates without atomic consistency.</summary>
    /// <param name="model">The loaded project model that holds the project configuration.</param>
    /// <param name="useCase">The command whose folder is judged.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckModuleLevel(ProjectModel model, Record useCase, List<Finding> findings)
    {
        if (!FolderChecks.UnderRoot(model.Config, useCase.File, out var segments))
        {
            return;
        }

        var written = WrittenAggregates(model, useCase);

        if (segments is ["behavior", "modules", _, "use-cases", ..])
        {
            if (written.Count >= 2)
            {
                return;
            }

            findings.Add(new Finding(
                "record-placement-invalid",
                written.Count == 1
                    ? $"Command '{useCase.Id}' writes '{written[0]}' but sits at module level; a command writing one aggregate sits under that aggregate."
                    : $"Command '{useCase.Id}' sits at module level; every command belongs to the aggregate it changes.",
                useCase.File,
                useCase.Line,
                SubjectOf(useCase)));
            return;
        }

        if (segments is ["behavior", "modules", var module, "aggregates", var aggregateFolder, "use-cases", ..])
        {
            if (written.Count == 0)
            {
                return;
            }

            var includesPrimary = IncludesPrimaryAggregate(model, module, aggregateFolder, useCase, written);

            if (written.Count == 1)
            {
                if (includesPrimary)
                {
                    return;
                }

                findings.Add(new Finding(
                    "record-placement-invalid",
                    $"Command '{useCase.Id}' writes '{written[0]}' but sits under aggregate folder '{aggregateFolder}'; a command writing one aggregate sits under that aggregate.",
                    useCase.File,
                    useCase.Line,
                    SubjectOf(useCase)));
                return;
            }

            if (includesPrimary && string.Equals(ConsistencyModeOf(useCase), "atomic", StringComparison.Ordinal))
            {
                return;
            }

            findings.Add(new Finding(
                "record-placement-invalid",
                includesPrimary
                    ? $"Command '{useCase.Id}' writes {written.Count} aggregates ('{string.Join("', '", written)}') without atomic consistency under one aggregate; a non-atomic command writing two or more aggregates sits at module level."
                    : $"Command '{useCase.Id}' writes {written.Count} aggregates ('{string.Join("', '", written)}') under aggregate folder '{aggregateFolder}', which does not include its owning aggregate.",
                useCase.File,
                useCase.Line,
                SubjectOf(useCase)));
        }
    }

    /// <summary>Whether the written aggregates include the primary aggregate whose folder holds the use case.</summary>
    /// <param name="model">The loaded project model that holds aggregate folder mappings.</param>
    /// <param name="module">The module folder name containing the use case.</param>
    /// <param name="aggregateFolder">The aggregate folder name under <c>aggregates/</c>.</param>
    /// <param name="useCase">The use case record under inspection.</param>
    /// <param name="written">The resolved written aggregate identifiers.</param>
    /// <returns>True when the owning primary aggregate appears in <paramref name="written"/>; otherwise false.</returns>
    private static bool IncludesPrimaryAggregate(
        ProjectModel model,
        string module,
        string aggregateFolder,
        Record useCase,
        IReadOnlyList<string> written)
    {
        if (AggregateFolderNames.OwnerDirectory(useCase.File) is { } ownerDirectory
            && model.AggregatesByFolder.TryGetValue(ownerDirectory, out var owner))
        {
            return written.Contains(Identifiers.BaseId(owner.Id), StringComparer.Ordinal);
        }

        foreach (var id in written)
        {
            if (!Identifiers.TrySplit(id, out _, out var aggModule, out var aggName)
                || !string.Equals(aggModule, module, StringComparison.Ordinal))
            {
                continue;
            }

            if (string.Equals(Naming.PluralKebab(aggName), aggregateFolder, StringComparison.Ordinal)
                || string.Equals(aggName, aggregateFolder, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The consistency mode declared on a use case record, or null when omitted.</summary>
    /// <param name="useCase">The use case record whose consistency mode is read.</param>
    /// <returns>The mode string when declared; otherwise null.</returns>
    private static string? ConsistencyModeOf(Record useCase)
    {
        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Consistency, out var consistency)
            || consistency.ValueKind != JsonValueKind.Object
            || !consistency.TryGetProperty(RecordFields.Mode, out var mode)
            || mode.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return mode.GetString();
    }

    /// <summary>The aggregates a command writes that the model holds, in identifier order.</summary>
    /// <param name="model">The loaded project model that resolves each written aggregate.</param>
    /// <param name="useCase">The command whose writes are read.</param>
    /// <returns>The held aggregate identifiers without duplicates, in identifier order.</returns>
    private static List<string> WrittenAggregates(ProjectModel model, Record useCase) =>
        useCase.Ids(RecordFields.Writes)
            .Select(Identifiers.BaseId)
            .Distinct(StringComparer.Ordinal)
            .Where(id => model.ById.TryGetValue(id, out var target) && target.Type == RecordTypes.Aggregate)
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>Whether the use case's consistency boundBy names a rule that governs it and names, in its basedOn, a decision record the model holds.</summary>
    /// <param name="model">The loaded project model that holds every rule and decision.</param>
    /// <param name="useCase">The command whose boundBy is judged.</param>
    /// <returns>True when such a rule exists.</returns>
    private static bool BasedOnDecision(ProjectModel model, Record useCase)
    {
        var bound = BoundByOf(useCase)
            .Select(Identifiers.BaseId)
            .ToHashSet(StringComparer.Ordinal);

        if (bound.Count == 0)
        {
            return false;
        }

        return model.Records
            .Where(rule => !rule.Derived && rule.Type == RecordTypes.Rule)
            .Where(rule => bound.Contains(Identifiers.BaseId(rule.Id)))
            .Where(rule => rule.Ids(RecordFields.Governs).Select(Identifiers.BaseId).Contains(useCase.Id, StringComparer.Ordinal))
            .SelectMany(rule => rule.Ids(RecordFields.BasedOn).Select(Identifiers.BaseId))
            .Any(id => model.ById.TryGetValue(id, out var target) && target.Type == RecordTypes.Decision);
    }

    /// <summary>The rule identifiers a use case's consistency boundBy names.</summary>
    /// <param name="useCase">The use case record whose consistency boundBy is read.</param>
    /// <returns>The bound rule identifiers as a single value or an array, or an empty list when it binds none.</returns>
    private static IReadOnlyList<string> BoundByOf(Record useCase)
    {
        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Consistency, out var consistency)
            || consistency.ValueKind != JsonValueKind.Object
            || !consistency.TryGetProperty(RecordFields.BoundBy, out var bound))
        {
            return [];
        }

        if (bound.ValueKind == JsonValueKind.String && bound.GetString() is { Length: > 0 } single)
        {
            return [single];
        }

        if (bound.ValueKind == JsonValueKind.Array)
        {
            return
            [
                .. bound.EnumerateArray()
                        .Where(entry => entry.ValueKind == JsonValueKind.String)
                        .Select(entry => entry.GetString()!),
            ];
        }

        return [];
    }
}
