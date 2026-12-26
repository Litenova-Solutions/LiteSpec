using static LiteSpec.Cli.Scaffold.JobScaffoldPlan;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     Renders one job scaffold as C#: the job sending its command once per selected item, its
///     schedule, and its selection, in the job Application folder.
/// </summary>
/// <follows>litespec/core/backend-application#issue-per-record-work-from-a-job</follows>
static class JobScaffoldRender
{
    /// <summary>Renders every scaffold file of the plan, in write order: the job, its schedule, and its selection.</summary>
    /// <param name="plan">The resolved job scaffold.</param>
    /// <param name="root">The consumer root the relative paths resolve under.</param>
    /// <returns>The rendered files with consumer-relative paths.</returns>
    public static IReadOnlyList<ScaffoldPlan.ScaffoldFile> Render(ScaffoldedJob plan, string root)
    {
        var moduleDir = Path.GetRelativePath(root, plan.ModuleProject);
        var dir = Path.Combine(moduleDir, "Application", "Jobs", plan.Folder);
        var synced = ReactionScaffoldRender.IsReactionDispatchSynced(
            root,
            Path.Combine(root, dir, plan.Folder + "Job.generated.cs"),
            Path.Combine(root, dir, plan.Folder + "Schedule.generated.cs"));

        return
        [
            new ScaffoldPlan.ScaffoldFile(
                Path.Combine(dir, plan.Folder + "Job.cs"),
                synced ? PartialJob(plan) : Job(plan)),
            new ScaffoldPlan.ScaffoldFile(
                Path.Combine(dir, plan.Folder + "Schedule.cs"),
                synced ? PartialSchedule(plan) : Schedule(plan)),
            new ScaffoldPlan.ScaffoldFile(Path.Combine(dir, plan.Folder + "Selection.cs"), Selection(plan)),
        ];
    }

    /// <summary>Renders a thin partial job companion that pairs with the synced <c>.generated.cs</c> job dispatcher.</summary>
    /// <param name="plan">The resolved job scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string PartialJob(ScaffoldedJob plan)
    {
        var summary = plan.Title.Length > 0
            ? $"{plan.Title}."
            : $"The {LiteSpec.Model.Naming.Kebab(plan.Folder)} job.";
        var lines = new List<string>
        {
            $"namespace {NamespaceOf(plan)};",
            "",
            $"/// <summary>{summary}</summary>",
            ScaffoldNaming.ImplementsLine(plan.JobId),
            $"internal sealed partial class {plan.Folder}Job",
            "{",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders a thin partial schedule companion that pairs with the synced <c>.generated.cs</c> job schedule.</summary>
    /// <param name="plan">The resolved job scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string PartialSchedule(ScaffoldedJob plan)
    {
        var lines = new List<string>
        {
            $"namespace {NamespaceOf(plan)};",
            "",
            $"/// <summary>The schedule of the {LiteSpec.Model.Naming.Kebab(plan.Folder)} job.</summary>",
            ScaffoldNaming.ImplementsLine(plan.JobId, "schedule"),
            $"internal sealed partial class {plan.Folder}Schedule",
            "{",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The job namespace of the plan.</summary>
    /// <param name="plan">The resolved job scaffold.</param>
    /// <returns>The namespace.</returns>
    private static string NamespaceOf(ScaffoldedJob plan) => $"{plan.NamespaceBase}.Application.Jobs.{plan.Folder}";

    /// <summary>Renders the job: one batch through its selection, sending its command once per selected item.</summary>
    /// <param name="plan">The resolved job scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Job(ScaffoldedJob plan)
    {
        var lines = new List<string>
        {
            "using LiteBus.Commands.Abstractions;",
            "",
            $"namespace {NamespaceOf(plan)};",
            "",
            plan.Title.Length > 0 ? $"/// <summary>{plan.Title}.</summary>" : $"/// <summary>The {LiteSpec.Model.Naming.Kebab(plan.Folder)} job.</summary>",
            ScaffoldNaming.ImplementsLine(plan.JobId),
            $"internal sealed class {plan.Folder}Job",
            "{",
            "    /// <summary>The mediator the job sends its command through.</summary>",
            "    private readonly ICommandMediator _commands;",
            "",
            $"    /// <summary>The selection the job reads its batch through.</summary>",
            $"    private readonly I{plan.Folder}Selection _selection;",
            "",
            $"    /// <summary>Initializes a new instance of the <see cref=\"{plan.Folder}Job\"/> class.</summary>",
            "    /// <param name=\"commands\">The mediator the job sends its command through.</param>",
            $"    /// <param name=\"selection\">The selection the job reads its batch through.</param>",
            $"    public {plan.Folder}Job(ICommandMediator commands, I{plan.Folder}Selection selection)",
            "    {",
            "        _commands = commands;",
            "        _selection = selection;",
            "    }",
            "",
            "    /// <summary>Runs one batch: sends the command once per selected item, then stores the cursor.</summary>",
            "    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>",
            "    /// <returns>A task.</returns>",
            "    public Task RunBatchAsync(CancellationToken cancellationToken)",
            "    {",
            "        var items = _selection.NextBatch();",
            "",
            "        foreach (var item in items)",
            "        {",
            "            _ = item;",
            $"            throw new InvalidOperationException(\"Send {(plan.Command is not null ? plan.Command : "the job command")} once per selected item, then store the cursor.\");",
            "        }",
            "",
            "        return Task.CompletedTask;",
            "    }",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the schedule: the declared cadence the host registers the job on.</summary>
    /// <param name="plan">The resolved job scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Schedule(ScaffoldedJob plan)
    {
        var lines = new List<string>
        {
            $"namespace {NamespaceOf(plan)};",
            "",
            $"/// <summary>The schedule of the {LiteSpec.Model.Naming.Kebab(plan.Folder)} job.</summary>",
            ScaffoldNaming.ImplementsLine(plan.JobId, "schedule"),
            $"internal sealed class {plan.Folder}Schedule",
            "{",
            "    /// <summary>Gets the ISO 8601 duration the job repeats on.</summary>",
            $"    public string Every {{ get; }} = \"{ScaffoldNaming.Escape(plan.Schedule.Every)}\";",
            "",
            "    /// <summary>Gets a value indicating whether the job repeats on a cron expression.</summary>",
            $"    public bool HasCron => Cron is not null;",
            "",
            "    /// <summary>Gets the cron expression the job repeats on, or null for a duration schedule.</summary>",
            $"    public string? Cron {{ get; }} = {(plan.Schedule.Cron.Length > 0 ? $"\"{ScaffoldNaming.Escape(plan.Schedule.Cron)}\"" : "null")};",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the selection interface: the next batch and its cursor.</summary>
    /// <param name="plan">The resolved job scaffold.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string Selection(ScaffoldedJob plan)
    {
        var lines = new List<string>
        {
            $"namespace {NamespaceOf(plan)};",
            "",
            $"/// <summary>Selects the items the {LiteSpec.Model.Naming.Kebab(plan.Folder)} job runs on, and stores their cursor.</summary>",
            ScaffoldNaming.ImplementsLine(plan.JobId, "selection"),
            $"internal interface I{plan.Folder}Selection",
            "{",
            "    /// <summary>Gets the next batch of items to run on, resuming from the stored cursor.</summary>",
            "    /// <returns>The selected items in selection order.</returns>",
            "    IReadOnlyList<string> NextBatch();",
            "",
            "    /// <summary>Stores the cursor past the batch just run, so a restart resumes after it.</summary>",
            "    void StoreCursor();",
            "}",
        };

        return string.Join('\n', lines) + "\n";
    }
}
