using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     The production files <c>litespec scaffold job/&lt;id&gt;</c> writes for one job: the plan the
///     command renders in memory from the built model before it touches the disk.
/// </summary>
/// <follows>litespec/core/backend-application#issue-per-record-work-from-a-job</follows>
static class JobScaffoldPlan
{
    /// <summary>The scheduled cadence the job record states, as written.</summary>
    /// <param name="Every">The ISO 8601 duration the schedule repeats on, or empty for a one-off job.</param>
    /// <param name="Cron">The cron expression the schedule states, or empty.</param>
    public sealed record JobSchedule(string Every, string Cron);

    /// <summary>The resolved job scaffold: every name, schedule value and file the renderer needs.</summary>
    /// <param name="JobId">The job identifier.</param>
    /// <param name="Title">The job title.</param>
    /// <param name="Module">The record module name.</param>
    /// <param name="Folder">The job folder name in PascalCase, holding the job files.</param>
    /// <param name="ModuleProject">The absolute module project folder the files go under.</param>
    /// <param name="NamespaceBase">The namespace root from the module project folder name.</param>
    /// <param name="Schedule">The declared schedule values.</param>
    /// <param name="Command">The command name the job sends once per selected item, or null when its record names no runs effect.</param>
    /// <param name="Files">The rendered files in write order.</param>
    public sealed record ScaffoldedJob(
        string JobId,
        string Title,
        string Module,
        string Folder,
        string ModuleProject,
        string NamespaceBase,
        JobSchedule Schedule,
        string? Command,
        IReadOnlyList<ScaffoldPlan.ScaffoldFile> Files);

    /// <summary>Builds the scaffold plan for one job id, without touching the disk.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The job id, with or without the job prefix.</param>
    /// <param name="plan">The resolved plan, or null when the id cannot scaffold.</param>
    /// <param name="error">Why the id cannot scaffold, or null when it can.</param>
    /// <returns>True when the plan built; otherwise false.</returns>
    public static bool TryBuild(ProjectModel model, string rawId, out ScaffoldedJob? plan, out string? error)
    {
        plan = null;
        error = null;

        var id = rawId.Contains('/', StringComparison.Ordinal) ? rawId : $"job/{rawId}";

        if (!model.ById.TryGetValue(id, out var record) || record.Derived)
        {
            error = $"Job '{id}' not found.";
            return false;
        }

        if (record.Type != RecordTypes.Job)
        {
            error = $"Record '{id}' is a {record.Type}, not a job.";
            return false;
        }

        if (!Identifiers.TrySplit(id, out _, out var module, out var name)
            || module is null
            || name.Length == 0)
        {
            error = $"Job id '{id}' names no module and job.";
            return false;
        }

        var project = ScaffoldPlan.ModuleProjectOf(model, module);

        if (project is null)
        {
            error = $"No module project for module '{module}': declare it in stackConfig.dotnet.modules.";
            return false;
        }

        var commandName = RunsOf(record) is { } runs ? CommandNameOf(runs) : null;
        var files = new List<ScaffoldPlan.ScaffoldFile>();
        var resolved = new ScaffoldedJob(
            id,
            record.Title,
            module,
            Naming.Pascal(name),
            project,
            Path.GetFileName(project.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
            ScheduleOf(record),
            commandName,
            files);

        files.AddRange(JobScaffoldRender.Render(resolved, model.Config.Root));

        plan = resolved;

        return true;
    }

    /// <summary>The schedule values the job record states, or empty values for a one-off job.</summary>
    /// <param name="record">The job record.</param>
    /// <returns>The every duration and cron expression as written.</returns>
    private static JobSchedule ScheduleOf(Record record)
    {
        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Schedule, out var schedule)
            && schedule.ValueKind == JsonValueKind.Object)
        {
            return new JobSchedule(TextOf(schedule, RecordFields.Every) ?? "", TextOf(schedule, RecordFields.Cron) ?? "");
        }

        return new JobSchedule("", "");
    }

    /// <summary>The command use case the job runs through its first runs effect, or null when it names none.</summary>
    /// <param name="record">The job record.</param>
    /// <returns>The use case identifier, or null.</returns>
    private static string? RunsOf(Record record)
    {
        foreach (var entry in record.Objects(RecordFields.Effects))
        {
            if (TextOf(entry, RecordFields.Runs) is { Length: > 0 } runs)
            {
                return Naming.StripFragment(runs);
            }
        }

        return null;
    }

    /// <summary>The command message name of the use case the job runs.</summary>
    /// <param name="runs">The command use case id.</param>
    /// <returns>The message name in PascalCase with the Command suffix.</returns>
    private static string CommandNameOf(string runs) => Naming.Pascal(Naming.UseCaseStem(runs)) + "Command";

    /// <summary>Reads one string member of a JSON object, or null when it is missing or not a string.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
