using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Serve;

// The serve tools type and the live verify-slice execution part it declares share one type across two files.
#pragma warning disable SA1402
/// <summary>The live execution part of the serve tools: the sync-drift check and the targeted probes one verify slice runs on request.</summary>
static partial class ServeTools
{
    /// <summary>The longest time one live verify-slice execution lets its targeted probes run, in seconds.</summary>
    internal const int ExecutionTimeoutSeconds = 60;

    /// <summary>The most characters of captured probe output one execution block carries.</summary>
    internal const int MaxProbeOutputCharacters = 2000;

    /// <summary>The longest time one live verify-slice execution lets its targeted probes run.</summary>
    /// <returns>The default probe timeout.</returns>
    internal static TimeSpan DefaultProbeTimeout() => TimeSpan.FromSeconds(ExecutionTimeoutSeconds);

    /// <summary>Runs live slice sync-drift checks and targeted verify probes when <paramref name="execute"/> is true.</summary>
    /// <param name="state">The warm model the slice reads.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="execute">Whether live execution is requested.</param>
    /// <param name="lines">The output lines to append execution results to.</param>
    /// <param name="isError">Set true when execution detects blocking drift or failed probes.</param>
    static partial void AppendVerifySliceExecution(ServeModel state, string useCaseId, bool execute, List<string> lines, ref bool isError) =>
        AppendVerifySliceExecution(state, useCaseId, execute, lines, ref isError, DefaultProbeTimeout());

    /// <summary>Runs live slice sync-drift checks and targeted verify probes with the stated probe timeout.</summary>
    /// <param name="state">The warm model the slice reads.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="execute">Whether live execution is requested.</param>
    /// <param name="lines">The output lines to append execution results to.</param>
    /// <param name="isError">Set true when execution detects blocking drift or failed probes.</param>
    /// <param name="probeTimeout">The longest time the targeted probes may run before the execution reports a timeout.</param>
    internal static void AppendVerifySliceExecution(ServeModel state, string useCaseId, bool execute, List<string> lines, ref bool isError, TimeSpan probeTimeout)
    {
        if (!execute)
        {
            return;
        }

        var model = state.Model;

        if (!model.ById.TryGetValue(useCaseId, out var record))
        {
            return;
        }

        lines.Add("Execution verification:");
        var ownedFolders = OwnedFolders(state, useCaseId, record);
        var (module, aggregateFolder) = SliceQualifiers(model, useCaseId, record);
        var drift = LiveSyncDrift(state, useCaseId, ownedFolders, module, aggregateFolder, lines, ref isError);
        lines.Add($"- live findings: {LiveSliceFindingCount(state, useCaseId, record, ownedFolders, module, aggregateFolder, drift)} open for this slice.");
    }

    /// <summary>The module name and aggregate folder segment that qualify a per-use-case folder of the slice.</summary>
    /// <param name="model">The built project model holding the aggregate folders.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="record">The use-case record.</param>
    /// <returns>The record module name and the PascalCase plural aggregate folder, or null for the part the slice does not name.</returns>
    static (string? Module, string? AggregateFolder) SliceQualifiers(ProjectModel model, string useCaseId, Record record)
    {
        string? module = Identifiers.TrySplit(useCaseId, out _, out var home, out _) ? home : null;
        string? aggregateFolder = null;

        if (UseCaseQueries.AggregateOf(model, record) is { } aggregate
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder is { Length: > 0 })
        {
            aggregateFolder = Naming.PluralPascal(holder);
        }

        return (module, aggregateFolder);
    }

    /// <summary>The folders that hold the use case: its record folder, the folders of the files that implement it, and its scenario folders.</summary>
    /// <param name="state">The warm model holding the slice links.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="record">The use-case record.</param>
    /// <returns>The distinct folders, in record then link order.</returns>
    static List<string> OwnedFolders(ServeModel state, string useCaseId, Record record)
    {
        var folders = new List<string>();

        void Add(string? file)
        {
            if (file is not { Length: > 0 })
            {
                return;
            }

            string? folder;

            try
            {
                folder = Path.GetDirectoryName(Path.GetFullPath(file));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return;
            }

            if (folder is { Length: > 0 } && !folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                folders.Add(folder);
            }
        }

        Add(record.File);

        foreach (var link in state.Model.Implements.Where(link => string.Equals(link.To, useCaseId, StringComparison.Ordinal)))
        {
            Add(Path.IsPathFullyQualified(link.Path) ? link.Path : Path.Combine(state.Config.Root, link.Path));
        }

        foreach (var scenario in state.Model.Records.Where(candidate =>
            string.Equals(candidate.Type, RecordTypes.Scenario, StringComparison.Ordinal)
            && string.Equals(candidate.PageId, useCaseId, StringComparison.Ordinal)))
        {
            Add(scenario.File);
        }

        return folders;
    }

    /// <summary>Whether a path sits on an owned path of the slice: inside an owned folder, or in a folder qualified for this use case.</summary>
    /// <param name="path">The absolute path to test.</param>
    /// <param name="ownedFolders">The folders that hold the slice.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="module">The record module name of the slice, or null when the id names none.</param>
    /// <param name="aggregateFolder">The PascalCase plural aggregate folder segment of the slice, or null for a module-level use case.</param>
    /// <returns>True when the path belongs to the slice.</returns>
    internal static bool IsOwnedPath(string path, IReadOnlyList<string> ownedFolders, string useCaseId, string? module, string? aggregateFolder)
    {
        string full;

        try
        {
            full = Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (ownedFolders.Any(folder => Under(folder, full)))
        {
            return true;
        }

        // A per-use-case synced file sits in a folder named for the use case beside the
        // folder its hand-written code lives in, so no owned folder holds it. The folder
        // name alone is not enough: the same name under another module, or under another
        // aggregate of the same module, is that other use case's folder. The segment
        // counts only with its aggregate (or layer) parent and its module segment.
        if (!Identifiers.TrySplit(useCaseId, out _, out _, out var name) || name is not { Length: > 0 })
        {
            return false;
        }

        var stem = Naming.Pascal(name);
        var segments = full.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        for (var index = 0; index < segments.Length; index++)
        {
            if (!string.Equals(segments[index], name, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(segments[index], stem, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!ParentQualifies(segments, index, aggregateFolder))
            {
                continue;
            }

            if (module is { Length: > 0 } && !HasModuleSegment(segments, index, module))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>Whether the segment before a use-case folder names the aggregate that holds the use case, or its layer when no aggregate holds it.</summary>
    /// <param name="segments">The path segments.</param>
    /// <param name="index">The index of the use-case folder segment.</param>
    /// <param name="aggregateFolder">The PascalCase plural aggregate folder segment, or null for a module-level use case.</param>
    /// <returns>True when the parent segment qualifies the folder.</returns>
    static bool ParentQualifies(string[] segments, int index, string? aggregateFolder)
    {
        if (index == 0)
        {
            return false;
        }

        var parent = segments[index - 1];

        if (aggregateFolder is { Length: > 0 })
        {
            if (string.Equals(parent, aggregateFolder, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // A record folder sits under the use-cases folder of its aggregate.
            return string.Equals(parent, "use-cases", StringComparison.OrdinalIgnoreCase)
                && index >= 2
                && string.Equals(segments[index - 2], aggregateFolder, StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(parent, "Application", StringComparison.OrdinalIgnoreCase)
            || string.Equals(parent, "WebApi", StringComparison.OrdinalIgnoreCase)
            || string.Equals(parent, "Module", StringComparison.OrdinalIgnoreCase)
            || string.Equals(parent, "use-cases", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether a segment before a use-case folder names the module of the slice.</summary>
    /// <param name="segments">The path segments.</param>
    /// <param name="index">The index of the use-case folder segment.</param>
    /// <param name="module">The record module name of the slice.</param>
    /// <returns>True when an earlier segment is the module slug, its PascalCase form, or a dotted folder ending in it.</returns>
    static bool HasModuleSegment(string[] segments, int index, string module)
    {
        var pascal = Naming.Pascal(module);

        for (var before = 0; before < index; before++)
        {
            var segment = segments[before];

            if (string.Equals(segment, module, StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, pascal, StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith("." + pascal, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Runs the sync plan and the sync file check live and reports the drift on the owned paths of the slice.</summary>
    /// <param name="state">The warm model the plan renders from.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="ownedFolders">The folders that hold the slice.</param>
    /// <param name="module">The record module name of the slice, or null when the id names none.</param>
    /// <param name="aggregateFolder">The PascalCase plural aggregate folder segment of the slice, or null for a module-level use case.</param>
    /// <param name="lines">The output lines to append the drift report to.</param>
    /// <param name="isError">Set true when the plan cannot render for this slice, a plan error names an owned target, or drift sits on an owned path.</param>
    /// <returns>The drift findings on the owned paths, in check order.</returns>
    static List<Finding> LiveSyncDrift(ServeModel state, string useCaseId, IReadOnlyList<string> ownedFolders, string? module, string? aggregateFolder, List<string> lines, ref bool isError)
    {
        SyncPlan.Plan plan;

        try
        {
            plan = SyncPlan.Build(state.Model);
        }
        catch (InvalidOperationException exception)
        {
            if (MessageNamesSlice(state.Model, useCaseId, ownedFolders, module, aggregateFolder, exception.Message))
            {
                lines.Add($"- sync drift: `litespec sync` cannot render the records: {exception.Message}");
                isError = true;
            }

            return [];
        }

        foreach (var error in plan.Errors.Where(candidate => IsOwnedPlanError(state, useCaseId, ownedFolders, module, aggregateFolder, candidate)))
        {
            lines.Add($"- sync drift: {error}");
            isError = true;
        }

        var findings = new List<Finding>();
        SyncFileChecks.Run(state.Model, findings);
        var drift = findings
            .Where(finding => IsOwnedPath(finding.Path, ownedFolders, useCaseId, module, aggregateFolder))
            .ToList();

        if (drift.Count == 0)
        {
            lines.Add("- sync drift: none on owned paths.");
        }
        else
        {
            lines.Add($"- sync drift ({drift.Count}):");

            foreach (var finding in drift)
            {
                lines.Add($"-   {PathText.Relative(state.Config.Root, finding.Path)}:{finding.Line} [{finding.Code}] {finding.Message}");
            }

            isError = true;
        }

        return drift;
    }

    /// <summary>Whether a sync render failure names this slice: the use case itself, a screen offering it, or a record on an owned path.</summary>
    /// <param name="model">The built project model holding the named records.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="ownedFolders">The folders that hold the slice.</param>
    /// <param name="module">The record module name of the slice, or null when the id names none.</param>
    /// <param name="aggregateFolder">The PascalCase plural aggregate folder segment of the slice, or null for a module-level use case.</param>
    /// <param name="message">The render failure message.</param>
    /// <returns>True when the message names the slice.</returns>
    static bool MessageNamesSlice(ProjectModel model, string useCaseId, IReadOnlyList<string> ownedFolders, string? module, string? aggregateFolder, string message)
    {
        if (message.Contains(useCaseId, StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var token in QuotedTokens(message))
        {
            if (model.ById.TryGetValue(token, out var named)
                && (named.Ids(RecordFields.Offers).Contains(useCaseId, StringComparer.Ordinal)
                    || IsOwnedPath(named.File, ownedFolders, useCaseId, module, aggregateFolder)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether one sync plan error belongs to this slice: a screen error of a screen offering the use case, or a target error of a target whose folder holds the slice.</summary>
    /// <param name="state">The warm model holding the screens and the sync targets.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="ownedFolders">The folders that hold the slice.</param>
    /// <param name="module">The record module name of the slice, or null when the id names none.</param>
    /// <param name="aggregateFolder">The PascalCase plural aggregate folder segment of the slice, or null for a module-level use case.</param>
    /// <param name="error">The plan error text.</param>
    /// <returns>True when the error can render nothing for this slice.</returns>
    static bool IsOwnedPlanError(ServeModel state, string useCaseId, IReadOnlyList<string> ownedFolders, string? module, string? aggregateFolder, string error)
    {
        var tokens = QuotedTokens(error);

        if (error.StartsWith("Screen '", StringComparison.Ordinal) && tokens.Count > 0)
        {
            return state.Model.ById.TryGetValue(tokens[0], out var screen)
                && (screen.Ids(RecordFields.Offers).Contains(useCaseId, StringComparer.Ordinal)
                    || IsOwnedPath(screen.File, ownedFolders, useCaseId, module, aggregateFolder));
        }

        if (!error.StartsWith("Sync target", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var target in MatchingTargets(state.Model.Config.Sync, error, tokens))
        {
            var folder = TargetFolder(state.Config.Root, target, module);

            if (ownedFolders.Any(owned => Under(folder, owned) || Under(owned, folder)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The sync targets one plan error names, matched on the kind and stack the error quotes.</summary>
    /// <param name="targets">The declared sync targets.</param>
    /// <param name="error">The plan error text.</param>
    /// <param name="tokens">The quoted tokens of the error, in order.</param>
    /// <returns>The matching targets in declaration order.</returns>
    static List<SyncTarget> MatchingTargets(IReadOnlyList<SyncTarget> targets, string error, List<string> tokens)
    {
        var matching = new List<SyncTarget>();

        if (tokens.Count == 0)
        {
            return matching;
        }

        foreach (var target in targets)
        {
            var matches = error.StartsWith("Sync target stack '", StringComparison.Ordinal)
                ? string.Equals(target.Stack, tokens[0], StringComparison.Ordinal)
                : error.StartsWith("Sync target kind '", StringComparison.Ordinal)
                    ? string.Equals(target.Kind, tokens[0], StringComparison.Ordinal)
                    : string.Equals(target.Kind, tokens[0], StringComparison.Ordinal)
                        && (tokens.Count < 2 || string.Equals(target.Stack, tokens[1], StringComparison.Ordinal));

            if (matches)
            {
                matching.Add(target);
            }
        }

        return matching;
    }

    /// <summary>The folder one sync target writes into for the module of the slice.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="target">The declared sync target.</param>
    /// <param name="module">The record module name of the slice, or null when the id names none.</param>
    /// <returns>The absolute target folder for the module.</returns>
    static string TargetFolder(string root, SyncTarget target, string? module)
    {
        var name = module ?? "";
        var resolved = SyncNaming.HasModulePlaceholder(target.Path)
            ? SyncNaming.ResolveModule(target.Path, name)
            : Path.Combine(
                target.Path.Replace('/', Path.DirectorySeparatorChar),
                SyncNaming.ModulePascal(name));

        try
        {
            return Path.GetFullPath(Path.Combine(root, resolved.Replace('/', Path.DirectorySeparatorChar)));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Path.Combine(root, resolved);
        }
    }

    /// <summary>The single-quoted tokens of one message, in order.</summary>
    /// <param name="message">The message text.</param>
    /// <returns>The quoted tokens.</returns>
    static List<string> QuotedTokens(string message)
    {
        var tokens = new List<string>();
        var index = 0;

        while (index < message.Length && message.IndexOf('\'', index) is var open && open >= 0)
        {
            var close = message.IndexOf('\'', open + 1);

            if (close < 0)
            {
                break;
            }

            tokens.Add(message[(open + 1)..close]);
            index = close + 1;
        }

        return tokens;
    }

    /// <summary>The count of open findings that belong to the slice: the warm findings on its subject and owned paths, plus drift found live.</summary>
    /// <param name="state">The warm model holding the cached findings.</param>
    /// <param name="useCaseId">The use-case record id.</param>
    /// <param name="record">The use-case record.</param>
    /// <param name="ownedFolders">The folders that hold the slice.</param>
    /// <param name="module">The record module name of the slice, or null when the id names none.</param>
    /// <param name="aggregateFolder">The PascalCase plural aggregate folder segment of the slice, or null for a module-level use case.</param>
    /// <param name="drift">The live drift findings on the owned paths.</param>
    /// <returns>The distinct slice findings.</returns>
    static int LiveSliceFindingCount(ServeModel state, string useCaseId, Record record, IReadOnlyList<string> ownedFolders, string? module, string? aggregateFolder, IReadOnlyList<Finding> drift)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var count = 0;

        void Count(Finding finding)
        {
            if (seen.Add($"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Message}"))
            {
                count++;
            }
        }

        foreach (var finding in state.Findings)
        {
            if (string.Equals(finding.Subject, useCaseId, StringComparison.Ordinal)
                || string.Equals(finding.Path, record.File, StringComparison.OrdinalIgnoreCase)
                || IsOwnedPath(finding.Path, ownedFolders, useCaseId, module, aggregateFolder))
            {
                Count(finding);
            }
        }

        foreach (var finding in drift)
        {
            Count(finding);
        }

        return count;
    }
}
#pragma warning restore SA1402
