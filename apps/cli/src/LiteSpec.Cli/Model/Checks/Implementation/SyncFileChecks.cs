using System.Text.Json;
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
///     no non-partial hand-written file suppresses a file sync renders cleanly, no
///     hand-written partial companion stands beside a generated file outside the four
///     sanctioned partial hook slots, and no hand-written partial type stands without a
///     generated counterpart outside those slots.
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

        ReportSuppressed(model, plan, sink, findings, filterModule);
    }

    /// <summary>Reports each cleanly generatable sync output a non-partial hand-written file suppresses, from the audit entries of the normal build and from the files a suppression-bypassed build renders beside them, each hand-written partial companion of a generated file outside the four sanctioned partial hook slots, and each hand-written partial type with no generated counterpart outside those slots. Nothing on disk is moved or written.</summary>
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
        catch (InvalidOperationException exception)
        {
            findings.Add(new Finding(
                "sync-drift",
                $"`litespec sync` cannot render the records with suppression bypassed: {exception.Message}",
                ConsumerRoot.ProjectFile(model.Config.Root),
                1,
                null));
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
        var reportedUnauthorized = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var generatedContent = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in plan.Files)
        {
            generatedContent[Path.GetFullPath(file.AbsolutePath)] = file.Content;
        }

        foreach (var file in bypass.Files)
        {
            generatedContent[Path.GetFullPath(file.AbsolutePath)] = file.Content;
        }

        var candidates = SyncAudit.CandidateFiles(model, new SyncPlan.SyncBuildOptions(FilterModule: filterModule), plan);
        var candidateIndex = new SyncAudit.CandidateIndex(candidates);
        var recordedSuppressors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var suppressedEntry in sink
            .Where(candidate => candidate.Status == "suppressed" && candidate.TargetPath.Length > 0 && candidate.SuppressorPath is { Length: > 0 }))
        {
            recordedSuppressors.TryAdd(
                AbsoluteOf(root, suppressedEntry.TargetPath),
                AbsoluteOf(root, suppressedEntry.SuppressorPath!));
        }

        var bypassByPath = new Dictionary<string, SyncPlan.SyncedFile>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in bypass.Files)
        {
            bypassByPath.TryAdd(Path.GetFullPath(file.AbsolutePath), file);
        }

        var pairedSuppressors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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

            var suppressor = bypassByPath.TryGetValue(target, out var bypassFile)
                ? SyncAudit.BestSuppressor(bypassFile, candidateIndex, pairedSuppressors, recordedSuppressors)
                : null;

            if (suppressor is not null)
            {
                pairedSuppressors.Add(suppressor);
            }

            if (suppressor is not null && SyncAudit.IsPartialCompanion(suppressor, StemOf(target)))
            {
                if (!IsSanctionedPartial(model, suppressor, target, GeneratedContentOf(generatedContent, target)))
                {
                    ReportUnauthorized(model, target, suppressor, findings, reportedUnauthorized);
                }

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

            var suppressor = SyncAudit.BestSuppressor(file, candidateIndex, pairedSuppressors, recordedSuppressors);

            if (suppressor is null)
            {
                continue;
            }

            pairedSuppressors.Add(suppressor);

            if (SyncAudit.IsPartialCompanion(suppressor, StemOf(file.AbsolutePath)))
            {
                if (!IsSanctionedPartial(model, suppressor, file.AbsolutePath, file.Content))
                {
                    ReportUnauthorized(model, file.AbsolutePath, suppressor, findings, reportedUnauthorized);
                }

                continue;
            }

            reported.Add(fullTarget);
            findings.Add(SuppressedFinding(model, file.AbsolutePath, suppressor));
        }

        ReportUnauthorizedCompanions(model, plan, candidateIndex, generatedContent, recordedSuppressors, refusedTargets, findings, reportedUnauthorized);
        ReportOrphanPartials(model, plan, bypass, candidates, refusedTargets, reportedUnauthorized, findings);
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
            ? $"A hand-written file suppresses generated file '{relativeTarget}' that `litespec sync` renders cleanly from the records. Remove the hand-written file, or keep it only as a partial companion in one of the four sanctioned partial hook slots, and run `litespec sync`."
            : $"File '{PathText.Relative(model.Config.Root, suppressor)}' suppresses generated file '{relativeTarget}' that `litespec sync` renders cleanly from the records. Remove the hand-written file, or keep it only as a partial companion in one of the four sanctioned partial hook slots, and run `litespec sync`.";

        return new Finding("sync-suppressed", message, suppressor ?? target, 1, null);
    }

    /// <summary>Reports one hand-written partial companion beside one generated file, once per companion and generated file pair.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="companion">The absolute hand-written partial companion path.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="reportedUnauthorized">The companion and generated file pairs already reported.</param>
    private static void ReportUnauthorized(ProjectModel model, string target, string companion, List<Finding> findings, HashSet<string> reportedUnauthorized)
    {
        var key = Path.GetFullPath(target) + "|" + Path.GetFullPath(companion);

        if (!reportedUnauthorized.Add(key))
        {
            return;
        }

        var relativeTarget = PathText.Relative(model.Config.Root, target);
        var relativeCompanion = PathText.Relative(model.Config.Root, companion);
        var message = $"File '{relativeCompanion}' is a hand-written partial companion of generated file '{relativeTarget}' outside the four sanctioned partial hook slots. Remove the partial companion, or move its code into one of the four sanctioned partial hook slots.";

        findings.Add(new Finding(
            "generated-partial-unauthorized",
            message,
            companion,
            1,
            null));
    }

    /// <summary>Reports each hand-written partial companion of a generated file the normal plan renders, discovered through the shared <see cref="SyncAudit.BestSuppressor" /> pairing, outside the four sanctioned partial hook slots.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="plan">The normal plan rendered with suppression in force.</param>
    /// <param name="candidateIndex">The pre-indexed candidate hand-written files in scope.</param>
    /// <param name="generatedContent">The rendered content of each generated file by full path.</param>
    /// <param name="recordedSuppressors">Suppressors recorded by target path during the normal build.</param>
    /// <param name="refusedTargets">The generated targets a shape-refused slice refuses.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="reportedUnauthorized">The companion and generated file pairs already reported.</param>
    private static void ReportUnauthorizedCompanions(ProjectModel model, SyncPlan.Plan plan, SyncAudit.CandidateIndex candidateIndex, Dictionary<string, string> generatedContent, Dictionary<string, string> recordedSuppressors, HashSet<string> refusedTargets, List<Finding> findings, HashSet<string> reportedUnauthorized)
    {
        foreach (var file in plan.Files
            .Where(candidate => candidate.AbsolutePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            .OrderBy(candidate => candidate.AbsolutePath, StringComparer.Ordinal))
        {
            var target = Path.GetFullPath(file.AbsolutePath);

            if (refusedTargets.Contains(target))
            {
                continue;
            }

            var stem = StemOf(file.AbsolutePath);
            var paired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            while (SyncAudit.BestSuppressor(file, candidateIndex, paired, recordedSuppressors) is { } companion)
            {
                if (!paired.Add(companion))
                {
                    break;
                }

                if (!SyncAudit.IsPartialCompanion(companion, stem)
                    || IsSanctionedPartial(model, companion, file.AbsolutePath, GeneratedContentOf(generatedContent, file.AbsolutePath)))
                {
                    continue;
                }

                ReportUnauthorized(model, file.AbsolutePath, companion, findings, reportedUnauthorized);
            }
        }
    }

    /// <summary>Reports each hand-written partial type with no generated counterpart in its folder relation, outside the four sanctioned partial hook slots.</summary>
    /// <param name="model">The loaded project model holding the consumer root and the use-case records.</param>
    /// <param name="plan">The normal plan rendered with suppression in force.</param>
    /// <param name="bypass">The plan rendered with suppression bypassed.</param>
    /// <param name="candidates">The candidate hand-written files in scope.</param>
    /// <param name="refusedTargets">The generated targets a shape-refused slice refuses.</param>
    /// <param name="reportedUnauthorized">The companion and generated file pairs already reported.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void ReportOrphanPartials(ProjectModel model, SyncPlan.Plan plan, SyncPlan.Plan bypass, List<string> candidates, HashSet<string> refusedTargets, HashSet<string> reportedUnauthorized, List<Finding> findings)
    {
        var generated = plan.Files
            .Concat(bypass.Files)
            .Where(file => file.AbsolutePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && !refusedTargets.Contains(Path.GetFullPath(file.AbsolutePath)))
            .ToList();

        foreach (var candidate in candidates
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            var companionFull = Path.GetFullPath(candidate);
            var reportedStems = new HashSet<string>(StringComparer.Ordinal);

            foreach (var key in reportedUnauthorized)
            {
                var separator = key.LastIndexOf('|');

                if (separator > 0
                    && string.Equals(key[(separator + 1)..], companionFull, StringComparison.OrdinalIgnoreCase))
                {
                    reportedStems.Add(StemOf(key[..separator]));
                }
            }

            foreach (var typeName in PartialTypeNamesOf(candidate))
            {
                if (reportedStems.Contains(typeName)
                    || HasRenderedCounterpart(candidate, typeName, generated)
                    || HasGeneratedCounterpartOnDisk(candidate, typeName)
                    || IsCustomHandlerSlot(model, candidate, typeName))
                {
                    continue;
                }

                var relative = PathText.Relative(model.Config.Root, candidate);
                findings.Add(new Finding(
                    "generated-partial-unauthorized",
                    $"File '{relative}' declares partial type '{typeName}' with no generated counterpart outside the four sanctioned partial hook slots. Remove the partial modifier, or move the type into one of the four sanctioned partial hook slots beside its generated file.",
                    candidate,
                    1,
                    null));
            }
        }
    }

    /// <summary>Whether a rendered generated file of the same type name stands in the folder relation of one hand-written file: the same folder, the module <c>Generated</c> folder pair, or the aggregate root use-case companion folder.</summary>
    /// <param name="companion">The absolute hand-written file path.</param>
    /// <param name="typeName">The declared partial type name.</param>
    /// <param name="generated">The rendered non-refused generated files in scope.</param>
    /// <returns>True when a rendered counterpart stands in the folder relation.</returns>
    private static bool HasRenderedCounterpart(string companion, string typeName, List<SyncPlan.SyncedFile> generated)
    {
        var companionFolder = Path.GetDirectoryName(companion);

        if (companionFolder is null)
        {
            return false;
        }

        var companionFullFolder = Path.GetFullPath(companionFolder);

        foreach (var file in generated)
        {
            if (!string.Equals(StemOf(file.AbsolutePath), typeName, StringComparison.Ordinal))
            {
                continue;
            }

            var targetFolder = Path.GetDirectoryName(file.AbsolutePath);

            if (targetFolder is null)
            {
                continue;
            }

            var targetFullFolder = Path.GetFullPath(targetFolder);

            if (string.Equals(targetFullFolder, companionFullFolder, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(Path.GetFileName(targetFullFolder), "Generated", StringComparison.OrdinalIgnoreCase)
                && Path.GetDirectoryName(targetFullFolder) is { } targetParent
                && string.Equals(Path.GetFullPath(targetParent), companionFullFolder, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(Path.GetFileName(companionFullFolder), "Generated", StringComparison.OrdinalIgnoreCase)
                && Path.GetDirectoryName(companionFullFolder) is { } companionParent
                && string.Equals(Path.GetFullPath(companionParent), targetFullFolder, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (IsRootUseCaseCompanion(companion, file.AbsolutePath, typeName))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether one hand-written handler file stands in the custom handler slot: named for its type, ending in <c>Handler</c>, under <c>customHandler: true</c>, in the use-case folder its record names.</summary>
    /// <param name="model">The loaded project model holding the use-case records.</param>
    /// <param name="companion">The absolute hand-written file path.</param>
    /// <param name="typeName">The declared partial type name.</param>
    /// <returns>True when the file stands in the custom handler slot folder.</returns>
    private static bool IsCustomHandlerSlot(ProjectModel model, string companion, string typeName)
    {
        if (!typeName.EndsWith("Handler", StringComparison.Ordinal)
            || !string.Equals(Path.GetFileName(companion), typeName + ".cs", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var message = typeName[..^"Handler".Length];

        if (message.EndsWith("Command", StringComparison.Ordinal))
        {
            message = message[..^"Command".Length];
        }
        else if (message.EndsWith("Query", StringComparison.Ordinal))
        {
            message = message[..^"Query".Length];
        }

        if (message.Length == 0)
        {
            return false;
        }

        var suffix = "." + KebabOf(message);
        var companionFolder = Path.GetDirectoryName(companion);

        if (companionFolder is null)
        {
            return false;
        }

        var companionSegments = SegmentsOf(Path.GetFullPath(companionFolder));

        foreach (var record in model.Records)
        {
            if (!record.Id.EndsWith(suffix, StringComparison.Ordinal) || !CustomHandlerFlag(record.Raw))
            {
                continue;
            }

            var folderSegments = record.Folder.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, '/', '\\'], StringSplitOptions.RemoveEmptyEntries);

            if (folderSegments.Length == 0)
            {
                continue;
            }

            var useCaseKebab = folderSegments[^1];
            var aggregatesAt = -1;
            var modulesAt = -1;

            for (var at = 0; at < folderSegments.Length; at++)
            {
                if (string.Equals(folderSegments[at], "aggregates", StringComparison.OrdinalIgnoreCase))
                {
                    aggregatesAt = at;
                }
                else if (string.Equals(folderSegments[at], "modules", StringComparison.OrdinalIgnoreCase))
                {
                    modulesAt = at;
                }
            }

            var expected = aggregatesAt >= 0 && aggregatesAt + 1 < folderSegments.Length
                ? ["Application", "UseCases", SyncNaming.Pascal(folderSegments[aggregatesAt + 1]), SyncNaming.Pascal(useCaseKebab)]
                : new string[] { "Application", "UseCases", SyncNaming.Pascal(useCaseKebab) };

            if (companionSegments.Length < expected.Length)
            {
                continue;
            }

            var tail = companionSegments[^expected.Length..];
            var folderMatches = true;

            for (var at = 0; at < expected.Length; at++)
            {
                if (!string.Equals(tail[at], expected[at], StringComparison.OrdinalIgnoreCase))
                {
                    folderMatches = false;
                    break;
                }
            }

            if (!folderMatches)
            {
                continue;
            }

            if (modulesAt >= 0 && modulesAt + 1 < folderSegments.Length)
            {
                var modulePascal = SyncNaming.Pascal(folderSegments[modulesAt + 1]);
                var moduleMatches = companionSegments.Any(segment =>
                    string.Equals(segment, modulePascal, StringComparison.OrdinalIgnoreCase)
                    || segment.EndsWith("." + modulePascal, StringComparison.OrdinalIgnoreCase));

                if (!moduleMatches)
                {
                    continue;
                }
            }

            return true;
        }

        return false;
    }

    /// <summary>Whether one record raw object sets <c>customHandler</c> to true.</summary>
    /// <param name="raw">The record raw fields.</param>
    /// <returns>True when customHandler is true.</returns>
    private static bool CustomHandlerFlag(JsonElement raw) =>
        raw.ValueKind == JsonValueKind.Object
        && raw.TryGetProperty("customHandler", out var value)
        && (value.ValueKind == JsonValueKind.True
            || (value.ValueKind == JsonValueKind.String && string.Equals(value.GetString(), "true", StringComparison.OrdinalIgnoreCase)));

    /// <summary>The distinct partial type names one hand-written file declares.</summary>
    /// <param name="file">The absolute hand-written file path.</param>
    /// <returns>The partial type names in declaration order.</returns>
    private static List<string> PartialTypeNamesOf(string file)
    {
        if (!TryReadRoot(file, out var root) || root is null)
        {
            return [];
        }

        var names = new List<string>();

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && !names.Contains(declaration.Identifier.ValueText, StringComparer.Ordinal))
            {
                names.Add(declaration.Identifier.ValueText);
            }
        }

        return names;
    }

    /// <summary>Whether a generated file for one type stands beside one hand-written file on disk, in the same folder or its <c>Generated</c> subfolder.</summary>
    /// <param name="companion">The absolute hand-written file path.</param>
    /// <param name="typeName">The declared partial type name.</param>
    /// <returns>True when a generated counterpart file stands on disk.</returns>
    private static bool HasGeneratedCounterpartOnDisk(string companion, string typeName)
    {
        var folder = Path.GetDirectoryName(companion);

        return folder is not null
            && (File.Exists(Path.Combine(folder, typeName + ".generated.cs"))
                || File.Exists(Path.Combine(folder, "Generated", typeName + ".generated.cs")));
    }

    /// <summary>The rendered content of one generated file, from the rendered plans when known and else from the file on disk.</summary>
    /// <param name="generatedContent">The rendered content of each generated file by full path.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <returns>The rendered content, or null when no plan renders the file and it does not stand on disk.</returns>
    private static string? GeneratedContentOf(Dictionary<string, string> generatedContent, string target)
    {
        if (generatedContent.TryGetValue(Path.GetFullPath(target), out var content))
        {
            return content;
        }

        try
        {
            return File.Exists(target) ? File.ReadAllText(target) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether one hand-written partial companion stands in one of the four sanctioned partial hook slots for its generated file and the generated file declares that slot's hook: the aggregate root behavior slot (<c>partial void {Act}Body</c>), the cross-field validation slot (<c>partial void ValidateCrossFieldRules</c>), the custom handler slot (<c>partial Task ExecuteAsync</c> under <c>customHandler: true</c>), or the custom module adapter wiring slot (<c>partial void ConfigureCustomAdapters</c>).</summary>
    /// <param name="model">The loaded project model holding the use-case records.</param>
    /// <param name="companion">The absolute hand-written partial companion path.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="generatedContent">The rendered content of the generated file, or null when unknown.</param>
    /// <returns>True when the companion stands in a sanctioned partial hook slot whose hook the generated file declares.</returns>
    private static bool IsSanctionedPartial(ProjectModel model, string companion, string target, string? generatedContent)
    {
        var stem = StemOf(target);
        var exactName = string.Equals(Path.GetFileName(companion), stem + ".cs", StringComparison.OrdinalIgnoreCase);
        var targetDirectory = Path.GetDirectoryName(target);
        var companionDirectory = Path.GetDirectoryName(companion);
        var sameDirectory = targetDirectory is not null
            && companionDirectory is not null
            && string.Equals(Path.GetFullPath(targetDirectory), Path.GetFullPath(companionDirectory), StringComparison.OrdinalIgnoreCase);

        if (exactName
            && sameDirectory
            && stem.EndsWith("Validator", StringComparison.OrdinalIgnoreCase)
            && HasPartialVoidMethod(generatedContent, "ValidateCrossFieldRules"))
        {
            return true;
        }

        if (exactName
            && sameDirectory
            && stem.EndsWith("Module", StringComparison.OrdinalIgnoreCase)
            && HasPartialVoidMethod(generatedContent, "ConfigureCustomAdapters"))
        {
            return true;
        }

        if (exactName
            && stem.EndsWith("Module", StringComparison.OrdinalIgnoreCase)
            && targetDirectory is not null
            && companionDirectory is not null
            && string.Equals(Path.GetFileName(targetDirectory), "Generated", StringComparison.OrdinalIgnoreCase))
        {
            var moduleRoot = Path.GetDirectoryName(targetDirectory);

            if (moduleRoot is not null
                && string.Equals(Path.GetFullPath(companionDirectory), Path.GetFullPath(moduleRoot), StringComparison.OrdinalIgnoreCase)
                && HasPartialVoidMethod(generatedContent, "ConfigureCustomAdapters"))
            {
                return true;
            }
        }

        if (IsAggregateRootTarget(target, stem)
            && ((exactName && sameDirectory) || IsRootUseCaseCompanion(companion, target, stem))
            && HasPartialBodyMethod(generatedContent))
        {
            return true;
        }

        if (exactName
            && sameDirectory
            && stem.EndsWith("Handler", StringComparison.OrdinalIgnoreCase)
            && HasCustomHandler(model, stem)
            && HasPartialExecuteAsync(generatedContent))
        {
            return true;
        }

        return false;
    }

    /// <summary>Whether one generated file is an aggregate root file: it stands directly in the aggregate folder under Domain and its stem names no generated subkind.</summary>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="stem">The generated stem name.</param>
    /// <returns>True when the generated file stands as an aggregate root file.</returns>
    private static bool IsAggregateRootTarget(string target, string stem)
    {
        var segments = SegmentsOf(target);

        if (segments.Length < 3 || !string.Equals(segments[^3], "Domain", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var suffix in new[] { "Id", "State", "DomainEvent", "DomainException", "ModuleEvent", "Configuration", "Repository" })
        {
            if (stem.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether one companion is the aggregate root behavior companion in the use-case folder under the same aggregate folder.</summary>
    /// <param name="companion">The absolute hand-written partial companion path.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="stem">The generated stem name.</param>
    /// <returns>True when the companion stands in Domain, the aggregate folder, UseCases and one use-case folder, named for the root and the use case.</returns>
    private static bool IsRootUseCaseCompanion(string companion, string target, string stem)
    {
        var companionSegments = SegmentsOf(companion);
        var targetSegments = SegmentsOf(target);

        if (targetSegments.Length < 3)
        {
            return false;
        }

        var fileName = companionSegments.Length > 0 ? companionSegments[^1] : "";

        if (!fileName.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        for (var at = 0; at + 4 < companionSegments.Length; at++)
        {
            if (string.Equals(companionSegments[at], "Domain", StringComparison.OrdinalIgnoreCase)
                && string.Equals(companionSegments[at + 1], targetSegments[^2], StringComparison.OrdinalIgnoreCase)
                && string.Equals(companionSegments[at + 2], "UseCases", StringComparison.OrdinalIgnoreCase)
                && at + 4 == companionSegments.Length - 1)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the use case of one generated handler stem declares <c>customHandler: true</c>.</summary>
    /// <param name="model">The loaded project model holding the use-case records.</param>
    /// <param name="stem">The generated handler stem name.</param>
    /// <returns>True when the handler use-case record sets customHandler to true.</returns>
    private static bool HasCustomHandler(ProjectModel model, string stem)
    {
        var message = stem[..^"Handler".Length];

        if (message.EndsWith("Command", StringComparison.Ordinal))
        {
            message = message[..^"Command".Length];
        }
        else if (message.EndsWith("Query", StringComparison.Ordinal))
        {
            message = message[..^"Query".Length];
        }

        var suffix = "." + KebabOf(message);

        foreach (var record in model.Records)
        {
            if (record.Id.EndsWith(suffix, StringComparison.Ordinal) && CustomHandlerFlag(record.Raw))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The kebab-case form of one PascalCase name.</summary>
    /// <param name="pascal">The PascalCase name.</param>
    /// <returns>The kebab-case name.</returns>
    private static string KebabOf(string pascal)
    {
        var kebab = "";

        for (var at = 0; at < pascal.Length; at++)
        {
            var current = pascal[at];

            if (at > 0 && char.IsUpper(current))
            {
                kebab += "-";
            }

            kebab += char.ToLowerInvariant(current);
        }

        return kebab;
    }

    /// <summary>Whether one generated text declares a partial void method of the given name.</summary>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <param name="name">The partial method name sought.</param>
    /// <returns>True when the generated text declares a partial void method of that name.</returns>
    private static bool HasPartialVoidMethod(string? content, string name)
    {
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(content).GetRoot();

        return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && declaration.ReturnType is PredefinedTypeSyntax predefined
                && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword)
                && string.Equals(declaration.Identifier.ValueText, name, StringComparison.Ordinal));
    }

    /// <summary>Whether one generated text declares the custom handler hook: a partial <c>ExecuteAsync</c> method returning <c>Task</c> or <c>Task&lt;TResult&gt;</c>.</summary>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <returns>True when the generated text declares the partial ExecuteAsync hook.</returns>
    private static bool HasPartialExecuteAsync(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(content).GetRoot();

        return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && string.Equals(declaration.Identifier.ValueText, "ExecuteAsync", StringComparison.Ordinal)
                && IsTaskReturn(declaration.ReturnType));
    }

    /// <summary>Whether one return type syntax is <c>Task</c> or <c>Task&lt;TResult&gt;</c>.</summary>
    /// <param name="returnType">The declared return type syntax.</param>
    /// <returns>True when the return type names Task.</returns>
    private static bool IsTaskReturn(TypeSyntax returnType) => returnType switch
    {
        GenericNameSyntax generic => string.Equals(generic.Identifier.ValueText, "Task", StringComparison.Ordinal),
        IdentifierNameSyntax identifier => string.Equals(identifier.Identifier.ValueText, "Task", StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>Whether one generated text declares a partial void method whose name ends with Body, the aggregate root behavior hook.</summary>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <returns>True when the generated text declares a partial void body method.</returns>
    private static bool HasPartialBodyMethod(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(content).GetRoot();

        return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && declaration.ReturnType is PredefinedTypeSyntax predefined
                && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword)
                && declaration.Identifier.ValueText.Length > "Body".Length
                && declaration.Identifier.ValueText.EndsWith("Body", StringComparison.Ordinal));
    }

    /// <summary>The non-empty path segments of one path.</summary>
    /// <param name="path">The path to split.</param>
    /// <returns>The path segments.</returns>
    private static string[] SegmentsOf(string path) =>
        path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The absolute path of one root-relative or rooted path as written.</summary>
    /// <param name="root">The consumer root the relative path resolves under.</param>
    /// <param name="path">The path as written, with forward slashes.</param>
    /// <returns>The absolute path.</returns>
    private static string AbsoluteOf(string root, string path)
    {
        var local = path.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);

        return Path.GetFullPath(Path.IsPathRooted(local) ? local : Path.Combine(root, local));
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
