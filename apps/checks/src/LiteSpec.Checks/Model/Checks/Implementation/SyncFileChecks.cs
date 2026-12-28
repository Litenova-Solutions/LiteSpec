using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The sync file check: every file <c>litespec sync</c> emits from the deterministic sync
///     targets and frontend clients exists and matches what the records render now, and no
///     orphan <c>*.generated.cs</c> or <c>*.generated.ts</c> file remains on disk.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SyncFileChecks
{
    /// <summary>Reports each synced file that is missing, differs from what the records render, or is an orphan generated file still on disk.</summary>
    /// <param name="model">The loaded project model holding the targets and frontend clients.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        SyncPlan.Plan plan;
        var filterModule = model.OnlyModule ?? model.SyncFilterModule;

        try
        {
            plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(
                FilterModule: filterModule,
                DotnetOnly: model.SyncDotnetOnly));
        }
        catch (InvalidOperationException exception)
        {
            findings.Add(new Finding(
                "sync-drift",
                $"`litespec sync` cannot render the records: {exception.Message}",
                ConsumerRoot.ProjectFile(model.Config.Root),
                1,
                null));
            return;
        }

        var statuses = new byte[plan.Files.Count];

        Parallel.For(
            0,
            plan.Files.Count,
            index =>
            {
                var file = plan.Files[index];

                if (!File.Exists(file.AbsolutePath))
                {
                    statuses[index] = 1;
                    return;
                }

                string current;
                try
                {
                    current = File.ReadAllText(file.AbsolutePath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    current = "";
                }

                if (current != file.Content)
                {
                    statuses[index] = 2;
                }
            });

        for (var index = 0; index < plan.Files.Count; index++)
        {
            if (statuses[index] == 0)
            {
                continue;
            }

            var file = plan.Files[index];
            var relative = PathText.Relative(model.Config.Root, file.AbsolutePath);
            var message = statuses[index] == 1
                ? $"File '{relative}' is written by `litespec sync` and is missing. Run `litespec sync` and keep the files it writes."
                : $"File '{relative}' differs from what `litespec sync` renders from the records. Run `litespec sync` and keep the files it writes.";

            findings.Add(new Finding(
                "sync-drift",
                message,
                file.AbsolutePath,
                1,
                null));
        }

        foreach (var deleted in plan.Deletions)
        {
            var relative = PathText.Relative(model.Config.Root, deleted.AbsolutePath);
            var isOrphan = string.Equals(
                Path.GetFullPath(deleted.AbsolutePath),
                Path.GetFullPath(deleted.ReplacedBy),
                StringComparison.OrdinalIgnoreCase);
            var message = isOrphan
                ? $"File '{relative}' is a generated file that `litespec sync` does not produce from the records and is still present. Run `litespec sync` and keep the files it writes."
                : $"File '{relative}' is replaced by '{PathText.Relative(model.Config.Root, deleted.ReplacedBy)}' from `litespec sync` and is still present. Run `litespec sync` and keep the files it writes.";

            findings.Add(new Finding(
                "sync-drift",
                message,
                deleted.AbsolutePath,
                1,
                null));
        }
    }
}
