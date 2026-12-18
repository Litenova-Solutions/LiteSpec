using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The sync file check: every file <c>litespec sync</c> writes from the
///     configured targets and frontend clients exists and matches what the records render now,
///     and no non-partial hand-written file suppresses a file sync renders cleanly.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SyncFileChecks
{
    /// <summary>Reports each synced file that is missing, differs from what the records render, is replaced and still present, and each hand-written file that suppresses a cleanly rendered sync output.</summary>
    /// <param name="model">The loaded project model holding the targets and frontend clients.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        // An invalid target renders nothing: the project schema owns its shape, and
        // sync names its error when it runs. The check judges the files that render.
        // A record sync cannot render from (a slot naming what no screen offers, two
        // screens on one route) stops the plan; the check reports that once instead
        // of failing the whole model check, and the record checks name the cause.
        SyncPlan.Plan plan;
        var sink = new List<SyncPlan.SyncAuditEntry>();
        var filterModule = model.OnlyModule ?? model.SyncFilterModule;

        try
        {
            plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(
                FilterModule: filterModule,
                AuditSink: sink,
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

        foreach (var file in plan.Files)
        {
            var relative = PathText.Relative(model.Config.Root, file.AbsolutePath);

            if (!File.Exists(file.AbsolutePath))
            {
                findings.Add(new Finding(
                    "sync-drift",
                    $"File '{relative}' is written by `litespec sync` and is missing. Run `litespec sync` and keep the files it writes.",
                    file.AbsolutePath,
                    1,
                    null));
                continue;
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
                findings.Add(new Finding(
                    "sync-drift",
                    $"File '{relative}' differs from what `litespec sync` renders from the records. Run `litespec sync` and keep the files it writes.",
                    file.AbsolutePath,
                    1,
                    null));
            }
        }

        foreach (var deleted in plan.Deletions)
        {
            var relative = PathText.Relative(model.Config.Root, deleted.AbsolutePath);
            var replacement = PathText.Relative(model.Config.Root, deleted.ReplacedBy);

            findings.Add(new Finding(
                "sync-drift",
                $"File '{relative}' is replaced by '{replacement}' from `litespec sync` and is still present. Run `litespec sync` and keep the files it writes.",
                deleted.AbsolutePath,
                1,
                null));
        }

        ReportSuppressed(model, plan, sink, findings, filterModule);
    }

    /// <summary>Reports each cleanly generatable sync output a non-partial hand-written file suppresses, from the audit entries of the normal build and from the files a suppression-bypassed build renders beside them. Nothing on disk is moved or written.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="plan">The normal plan rendered with suppression in force.</param>
    /// <param name="sink">The audit entries the normal build recorded.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="filterModule">Optional module filter restricting suppression checks.</param>
    private static void ReportSuppressed(ProjectModel model, SyncPlan.Plan plan, List<SyncPlan.SyncAuditEntry> sink, List<Finding> findings, string? filterModule)
    {
        var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var root = model.Config.Root;
        var bypassSink = new List<SyncPlan.SyncAuditEntry>();
        SyncPlan.Plan bypass;

        try
        {
            bypass = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(
                FilterModule: filterModule,
                AuditSink: bypassSink,
                BypassSuppression: true,
                DotnetOnly: true,
                SkipDeletions: true));
        }
        catch (InvalidOperationException)
        {
            return;
        }

        var bypassPaths = new HashSet<string>(
            bypass.Files.Select(file => Path.GetFullPath(file.AbsolutePath)),
            StringComparer.OrdinalIgnoreCase);
        var refusedTargets = new HashSet<string>(
            bypassSink
                .Where(candidate => candidate.Status == "shape-refused" && candidate.TargetPath.Length > 0)
                .Select(candidate => AbsoluteOf(root, candidate.TargetPath)),
            StringComparer.OrdinalIgnoreCase);
        var refusedRecords = new HashSet<(string Kind, string RecordId)>(
            bypassSink
                .Where(candidate => candidate.Status == "shape-refused" && candidate.Kind.Length > 0 && candidate.RecordId.Length > 0)
                .Select(candidate => (candidate.Kind, candidate.RecordId)));

        foreach (var entry in sink
            .Where(candidate => candidate.Status == "suppressed" && candidate.TargetPath.Length > 0)
            .GroupBy(candidate => candidate.TargetPath, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(candidate => candidate.TargetPath, StringComparer.Ordinal))
        {
            var target = AbsoluteOf(root, entry.TargetPath);

            if (refusedTargets.Contains(target)
                || (entry.Kind.Length > 0 && entry.RecordId.Length > 0 && refusedRecords.Contains((entry.Kind, entry.RecordId)))
                || !bypassPaths.Contains(target))
            {
                continue;
            }

            var suppressor = SuppressorOf(model, entry.SuppressorPath, target);

            if (suppressor is not null && IsPartialCompanion(suppressor, StemOf(target)))
            {
                continue;
            }

            if (!reported.Add(target))
            {
                continue;
            }

            findings.Add(SuppressedFinding(model, target, suppressor));
        }

        var normalPaths = new HashSet<string>(
            plan.Files.Select(file => file.AbsolutePath),
            StringComparer.OrdinalIgnoreCase);

        foreach (var file in bypass.Files
            .Where(candidate => !normalPaths.Contains(candidate.AbsolutePath))
            .OrderBy(candidate => candidate.AbsolutePath, StringComparer.Ordinal))
        {
            var fullTarget = Path.GetFullPath(file.AbsolutePath);

            if (reported.Contains(fullTarget) || refusedTargets.Contains(fullTarget))
            {
                continue;
            }

            var suppressor = FindSuppressor(file.AbsolutePath);

            if (suppressor is null || IsPartialCompanion(suppressor, StemOf(file.AbsolutePath)))
            {
                continue;
            }

            reported.Add(fullTarget);
            findings.Add(SuppressedFinding(model, file.AbsolutePath, suppressor));
        }
    }

    /// <summary>The suppressed-output finding for one generatable file and the hand-written file that suppresses it, when known.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="target">The absolute generated file path sync renders with suppression bypassed.</param>
    /// <param name="suppressor">The absolute hand-written suppressor path, or null when no suppressor file is named.</param>
    /// <returns>The sync-suppressed finding.</returns>
    private static Finding SuppressedFinding(ProjectModel model, string target, string? suppressor)
    {
        var relativeTarget = PathText.Relative(model.Config.Root, target);
        var message = suppressor is null
            ? $"A hand-written file suppresses generated file '{relativeTarget}' that `litespec sync` renders cleanly from the records. Remove the hand-written file, or make it a partial companion."
            : $"File '{PathText.Relative(model.Config.Root, suppressor)}' suppresses generated file '{relativeTarget}' that `litespec sync` renders cleanly from the records. Remove the hand-written file, or make it a partial companion.";

        return new Finding("sync-suppressed", message, suppressor ?? target, 1, null);
    }

    /// <summary>The absolute path of one root-relative or rooted path as written.</summary>
    /// <param name="root">The consumer root the relative path resolves under.</param>
    /// <param name="path">The path as written, with forward slashes.</param>
    /// <returns>The absolute path.</returns>
    private static string AbsoluteOf(string root, string path)
    {
        var local = path.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);

        return Path.GetFullPath(Path.IsPathRooted(local) ? local : Path.Combine(root, local));
    }

    /// <summary>The suppressor of one suppressed output: the path the audit entry names, else the hand-written sibling of the generated stem, else null.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="suppressorPath">The suppressor path the audit entry names, or null.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <returns>The absolute suppressor path, or null when none is named or stands beside the target.</returns>
    private static string? SuppressorOf(ProjectModel model, string? suppressorPath, string target)
    {
        if (suppressorPath is { Length: > 0 })
        {
            return AbsoluteOf(model.Config.Root, suppressorPath);
        }

        var folder = Path.GetDirectoryName(target);
        var sibling = folder is null ? null : Path.Combine(folder, StemOf(target) + ".cs");

        return sibling is not null && File.Exists(sibling) ? sibling : null;
    }

    /// <summary>The hand-written file beside one generatable output that suppresses it: the same-stem sibling, else the first sibling file declaring a type of the generated stem name.</summary>
    /// <param name="target">The absolute generated file path.</param>
    /// <returns>The absolute suppressor path, or null when no sibling suppresses it.</returns>
    private static string? FindSuppressor(string target)
    {
        var folder = Path.GetDirectoryName(target);

        if (folder is null || !Directory.Exists(folder))
        {
            return null;
        }

        var stem = StemOf(target);
        var sibling = Path.Combine(folder, stem + ".cs");

        if (File.Exists(sibling))
        {
            return sibling;
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*.cs").OrderBy(path => path, StringComparer.Ordinal))
        {
            if (file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (DeclaresType(file, stem))
            {
                return file;
            }
        }

        return null;
    }

    /// <summary>The generated stem of one sync output file: its file name without the generated suffix.</summary>
    /// <param name="target">The absolute generated file path.</param>
    /// <returns>The stem the generated type carries.</returns>
    private static string StemOf(string target)
    {
        var name = Path.GetFileName(target);

        return name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            ? name[..^".generated.cs".Length]
            : Path.GetFileNameWithoutExtension(name);
    }

    /// <summary>Whether one hand-written file stands beside its generated output as a partial companion: it declares a partial top-level type of the generated stem name.</summary>
    /// <param name="file">The absolute hand-written file path.</param>
    /// <param name="stem">The generated stem name.</param>
    /// <returns>True when the file declares a partial top-level type of the stem name.</returns>
    private static bool IsPartialCompanion(string file, string stem)
    {
        if (!TryReadRoot(file, out var root) || root is null)
        {
            return false;
        }

        return root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Any(declaration => declaration.Parent is not TypeDeclarationSyntax
                && declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && string.Equals(declaration.Identifier.ValueText, stem, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether one hand-written file declares a top-level type of the given name.</summary>
    /// <param name="file">The absolute hand-written file path.</param>
    /// <param name="stem">The type name sought.</param>
    /// <returns>True when the file declares a top-level type of that name.</returns>
    private static bool DeclaresType(string file, string stem)
    {
        if (!TryReadRoot(file, out var root) || root is null)
        {
            return false;
        }

        return root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Any(declaration => declaration.Parent is not TypeDeclarationSyntax
                && string.Equals(declaration.Identifier.ValueText, stem, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The syntax root of one C# file, or null when the file cannot be read.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <param name="root">The syntax root, or null when the file cannot be read.</param>
    /// <returns>True when a root was read; otherwise false.</returns>
    private static bool TryReadRoot(string file, out SyntaxNode? root)
    {
        try
        {
            root = File.Exists(file) ? CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            root = null;
        }

        return root is not null;
    }
}
