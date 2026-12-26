using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Behavior;

/// <summary>The erasure participant check: every domain module that erases tenant data takes part in the tenant-erasure process.</summary>
/// <follows>litespec/core/privacy#name-every-erasing-module-in-the-tenant-erasure-process</follows>
internal static class ErasureParticipantChecks
{
    /// <summary>The onErasure positions that erase tenant data.</summary>
    private static readonly HashSet<string> ErasingPositions = new(StringComparer.Ordinal)
    {
        "erase", "pseudonymize", "anonymize",
    };

    /// <summary>Reports a domain module that erases tenant data and takes no part in the tenant-erasure process, and each such module when the project holds no such process.</summary>
    /// <param name="model">The loaded project model that holds every module, aggregate and process record.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var erasing = ErasingModules(model);

        if (erasing.Count == 0)
        {
            return;
        }

        var processes = model.Records
            .Where(record => !record.Derived && record.Type == RecordTypes.Process && record.Field(RecordFields.Erases) == "tenant")
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .ToList();

        if (processes.Count == 0)
        {
            if (erasing.Count < 2)
            {
                return;
            }

            foreach (var module in erasing)
            {
                findings.Add(new Finding(
                    "erasure-participant-missing",
                    $"Module '{module.Id}' erases tenant data and the project holds no tenant-erasure process.",
                    module.File,
                    module.Line,
                    SubjectOf(module)));
            }

            return;
        }

        var covered = processes
            .SelectMany(process => process.Ids(RecordFields.Participants))
            .Select(Identifiers.BaseId)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var module in erasing)
        {
            if (!covered.Contains(module.Id))
            {
                findings.Add(new Finding(
                    "erasure-participant-missing",
                    $"Module '{module.Id}' erases tenant data and no tenant-erasure process lists it as a participant.",
                    module.File,
                    module.Line,
                    SubjectOf(module)));
            }
        }
    }

    /// <summary>The data scope of an aggregate record: tenant, account, or product. An absent scope reads as tenant.</summary>
    /// <param name="aggregate">The aggregate record whose data scope is read.</param>
    /// <returns>The data scope as written, or tenant when the record states none.</returns>
    internal static string DataScopeOf(Record aggregate) =>
        aggregate.Field(RecordFields.DataScope) is { Length: > 0 } scope ? scope : "tenant";

    /// <summary>The domain modules that erase tenant data: each holds a tenant-scoped aggregate with an erasing data class.</summary>
    /// <param name="model">The loaded project model that holds every module and aggregate record.</param>
    /// <returns>Each erasing domain module, in identifier order.</returns>
    private static List<Record> ErasingModules(ProjectModel model)
    {
        var erasing = new List<Record>();

        foreach (var module in model.Records.Where(record => !record.Derived && record.Type == RecordTypes.Module).OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!LocalityChecks.ModuleKindOf(module).Equals("domain", StringComparison.Ordinal))
            {
                continue;
            }

            if (!Identifiers.TrySplit(module.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var erases = model.Records.Any(aggregate =>
                !aggregate.Derived
                && aggregate.Type == RecordTypes.Aggregate
                && name.Equals(LocalityChecks.ModuleOf(model, aggregate), StringComparison.Ordinal)
                && ErasesTenantData(aggregate));

            if (erases)
            {
                erasing.Add(module);
            }
        }

        return erasing;
    }

    /// <summary>Whether an aggregate erases tenant data: a tenant-scoped aggregate with an erasing data class.</summary>
    /// <param name="aggregate">The aggregate record whose data scope and data classes are read.</param>
    /// <returns>True when the aggregate is tenant-scoped and a data class erases tenant data; otherwise false.</returns>
    private static bool ErasesTenantData(Record aggregate)
    {
        if (!DataScopeOf(aggregate).Equals("tenant", StringComparison.Ordinal))
        {
            return false;
        }

        if (aggregate.Raw.ValueKind != System.Text.Json.JsonValueKind.Object
            || !aggregate.Raw.TryGetProperty(RecordFields.DataClasses, out var classes))
        {
            return false;
        }

        if (classes.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            return classes.EnumerateArray().Any(ErasesTenantData);
        }

        if (classes.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            return classes.EnumerateObject().Select(property => property.Value).Any(ErasesTenantData);
        }

        return false;
    }

    /// <summary>Whether one data class entry erases tenant data.</summary>
    /// <param name="entry">The data class object whose onErasure position is read.</param>
    /// <returns>True when the entry carries an erasing onErasure position; otherwise false.</returns>
    private static bool ErasesTenantData(System.Text.Json.JsonElement entry) =>
        entry.ValueKind == System.Text.Json.JsonValueKind.Object
        && entry.TryGetProperty(RecordFields.OnErasure, out var position)
        && position.ValueKind == System.Text.Json.JsonValueKind.String
        && position.GetString() is { Length: > 0 } value
        && ErasingPositions.Contains(value);
}
