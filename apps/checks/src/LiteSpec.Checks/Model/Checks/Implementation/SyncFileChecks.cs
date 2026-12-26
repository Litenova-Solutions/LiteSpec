using System.Text.Json;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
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
    /// <summary>The generated module wiring methods a hand-written module companion must never declare: only the <c>ConfigureCustomAdapters</c> hook implementation and private helpers may stand in that file.</summary>
    static readonly HashSet<string> ModuleGeneratedMethods = new(StringComparer.Ordinal)
    {
        "AddServices", "ConfigureStore", "ContributeCommands", "ContributeRefusals", "ContributeRefusalProblems", "ContributeOutbox",
    };

    /// <summary>The generated EF Core repository CRUD methods a custom-finder partial companion must never declare.</summary>
    static readonly HashSet<string> EfCoreRepositoryGeneratedMethods = new(StringComparer.Ordinal)
    {
        "GetByIdAsync", "FindByIdAsync", "GuardByIdAsync", "Store", "Remove", "EraseForTenantAsync",
    };

    /// <summary>The probe of a missing or empty generated text: no method and no class declarations.</summary>
    private static readonly GeneratedProbe EmptyGeneratedProbe = new();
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

        // The disk comparison runs in parallel into per-file slots (0 unchanged,
        // 1 missing, 2 differs) and the findings emit afterward in plan order,
        // so the reported findings match the sequential pass exactly.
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
        var reportedSuppressorPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var customHandlerIndex = BuildCustomHandlerIndex(model);
        var probes = new ProbeCache();

        foreach (var entry in sink
            .Where(candidate => candidate.Status == "suppressed" && candidate.TargetPath.Length > 0)
            .GroupBy(candidate => candidate.TargetPath, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(candidate => candidate.TargetPath, StringComparer.Ordinal))
        {
            var target = AbsoluteOf(root, entry.TargetPath);
            var stem = StemOf(target);
            SyncPlan.SyncedFile? bypassFile = null;

            if (bypassByPath.TryGetValue(target, out var renderedBypassFile))
            {
                bypassFile = renderedBypassFile;
            }

            string? suppressor = null;

            if (bypassFile is not null)
            {
                suppressor = SyncAudit.BestSuppressor(bypassFile, candidateIndex, pairedSuppressors, recordedSuppressors);
            }
            else if (recordedSuppressors.TryGetValue(target, out var recordedSuppressor))
            {
                suppressor = recordedSuppressor;
            }
            else
            {
                suppressor = CandidateSuppressorOf(target, stem, candidateIndex, pairedSuppressors);
            }

            var isRefused = refusedTargets.Contains(target)
                || (entry.Kind.Length > 0 && entry.RecordId.Length > 0 && refusedRecords.Contains((entry.Kind, entry.RecordId)));
            var inBypass = bypassPaths.Contains(target);

            if (!inBypass)
            {
                // The bypass build did not render this target cleanly (for
                // example, a genuine spec shape refusal or a scope filter), so
                // removing the hand-written file would not produce a generated
                // replacement. Renderers must not launder hand-written overrides
                // as shape refusals: they render cleanly under BypassSuppression.
                continue;
            }

            if (suppressor is not null)
            {
                pairedSuppressors.Add(suppressor);
            }

            if (suppressor is not null && SyncAudit.IsPartialCompanion(suppressor, stem))
            {
                if (!IsSanctionedPartial(model, suppressor, target, GeneratedContentOf(generatedContent, target, probes), customHandlerIndex, probes)
                    && !IsCleanCustomHandlerSlot(model, suppressor, stem, customHandlerIndex, probes))
                {
                    ReportUnauthorized(model, target, suppressor, findings, reportedUnauthorized);
                }

                continue;
            }

            if (suppressor is not null
                && !reportedSuppressorPairs.Add(SuppressorPairKey(target, suppressor)))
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

            if (reported.Contains(fullTarget))
            {
                continue;
            }

            var stem = StemOf(file.AbsolutePath);
            var suppressor = SyncAudit.BestSuppressor(file, candidateIndex, pairedSuppressors, recordedSuppressors);

            if (suppressor is null)
            {
                // No suppressor file is identified, but the file renders with
                // suppression bypassed and vanished in the normal build:
                // report it unless a shape refusal alone explains why it
                // vanished. A refusal with no standing suppressor still
                // skips, so a pure spec-shape refusal reports nothing here.
                if (refusedTargets.Contains(fullTarget))
                {
                    continue;
                }

                reported.Add(fullTarget);
                findings.Add(SuppressedFinding(model, file.AbsolutePath, null));
                continue;
            }

            // A suppressor stands for the target, so a shape refusal of the
            // same target never hides the suppression in this loop either.

            pairedSuppressors.Add(suppressor);

            if (SyncAudit.IsPartialCompanion(suppressor, stem))
            {
                if (!IsSanctionedPartial(model, suppressor, file.AbsolutePath, file.Content, customHandlerIndex, probes)
                    && !IsCleanCustomHandlerSlot(model, suppressor, stem, customHandlerIndex, probes))
                {
                    ReportUnauthorized(model, file.AbsolutePath, suppressor, findings, reportedUnauthorized);
                }

                continue;
            }

            if (!reportedSuppressorPairs.Add(SuppressorPairKey(fullTarget, suppressor)))
            {
                continue;
            }

            reported.Add(fullTarget);
            findings.Add(SuppressedFinding(model, file.AbsolutePath, suppressor));
        }

        ReportUnauthorizedCompanions(model, plan, candidateIndex, generatedContent, recordedSuppressors, customHandlerIndex, findings, reportedUnauthorized, probes);
        ReportOrphanPartials(model, plan, bypass, candidates, refusedTargets, customHandlerIndex, reportedUnauthorized, findings, probes);
    }

    /// <summary>The suppressed-output finding for one generatable file and the hand-written file that suppresses it, when known.</summary>
    /// <param name="model">The loaded project model holding the consumer root.</param>
    /// <param name="target">The absolute generated file path sync renders with suppression bypassed.</param>
    /// <param name="suppressor">The absolute hand-written suppressor path, or null when no suppressor file is named.</param>
    /// <returns>The sync-suppressed finding.</returns>
    private static Finding SuppressedFinding(ProjectModel model, string target, string? suppressor)
    {
        var relativeTarget = PathText.Relative(model.Config.Root, target);
        var remedy = $"Remove the hand-written file so `litespec sync` writes '{relativeTarget}', or move its code into one of the four sanctioned partial hook slots as a partial companion beside its generated file, and run `litespec sync`.";
        var message = suppressor is null
            ? $"A hand-written file suppresses generated file '{relativeTarget}' that `litespec sync` renders cleanly from the records. {remedy}"
            : $"File '{PathText.Relative(model.Config.Root, suppressor)}' suppresses generated file '{relativeTarget}' that `litespec sync` renders cleanly from the records. {remedy}";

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
    /// <param name="customHandlerIndex">The custom handler records indexed by handler id suffix.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="reportedUnauthorized">The companion and generated file pairs already reported.</param>
    /// <param name="probes">The per-run probe cache.</param>
    private static void ReportUnauthorizedCompanions(ProjectModel model, SyncPlan.Plan plan, SyncAudit.CandidateIndex candidateIndex, Dictionary<string, string> generatedContent, Dictionary<string, string> recordedSuppressors, Dictionary<string, List<Record>> customHandlerIndex, List<Finding> findings, HashSet<string> reportedUnauthorized, ProbeCache probes)
    {
        foreach (var file in plan.Files
            .Where(candidate => candidate.AbsolutePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            .OrderBy(candidate => candidate.AbsolutePath, StringComparer.Ordinal))
        {
            var stem = StemOf(file.AbsolutePath);
            var paired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            while (SyncAudit.BestSuppressor(file, candidateIndex, paired, recordedSuppressors) is { } companion)
            {
                if (!paired.Add(companion))
                {
                    break;
                }

                if (!SyncAudit.IsPartialCompanion(companion, stem)
                    || IsSanctionedPartial(model, companion, file.AbsolutePath, GeneratedContentOf(generatedContent, file.AbsolutePath, probes), customHandlerIndex, probes))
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
    /// <param name="customHandlerIndex">The custom handler records indexed by handler id suffix.</param>
    /// <param name="reportedUnauthorized">The companion and generated file pairs already reported.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <param name="probes">The per-run probe cache.</param>
    private static void ReportOrphanPartials(ProjectModel model, SyncPlan.Plan plan, SyncPlan.Plan bypass, List<string> candidates, HashSet<string> refusedTargets, Dictionary<string, List<Record>> customHandlerIndex, HashSet<string> reportedUnauthorized, List<Finding> findings, ProbeCache probes)
    {
        var generated = plan.Files
            .Concat(bypass.Files)
            .Where(file => file.AbsolutePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && !refusedTargets.Contains(Path.GetFullPath(file.AbsolutePath)))
            .ToList();

        // Index the rendered generated files by stem and full folder, and by
        // stem alone for the aggregate root use-case companion relation, so
        // each hand-written partial type resolves its counterpart in one
        // lookup instead of scanning every generated file.
        var generatedByStemAndFolder = new Dictionary<(string Stem, string Folder), List<SyncPlan.SyncedFile>>();
        var generatedByStem = new Dictionary<string, List<SyncPlan.SyncedFile>>(StringComparer.Ordinal);

        foreach (var file in generated)
        {
            var stem = StemOf(file.AbsolutePath);
            var folder = Path.GetFullPath(Path.GetDirectoryName(file.AbsolutePath) ?? "");
            var folderKey = (stem, folder.ToUpperInvariant());

            if (!generatedByStemAndFolder.TryGetValue(folderKey, out var folderBucket))
            {
                folderBucket = [];
                generatedByStemAndFolder[folderKey] = folderBucket;
            }

            folderBucket.Add(file);

            if (!generatedByStem.TryGetValue(stem, out var stemBucket))
            {
                stemBucket = [];
                generatedByStem[stem] = stemBucket;
            }

            stemBucket.Add(file);
        }

        // Index the reported companion pairs by companion path once, so each
        // candidate resolves its reported stems in one lookup instead of
        // scanning every reported pair.
        var reportedByCompanion = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var key in reportedUnauthorized)
        {
            var separator = key.LastIndexOf('|');

            if (separator > 0)
            {
                var companionKey = key[(separator + 1)..];

                if (!reportedByCompanion.TryGetValue(companionKey, out var keyStems))
                {
                    keyStems = new HashSet<string>(StringComparer.Ordinal);
                    reportedByCompanion[companionKey] = keyStems;
                }

                keyStems.Add(StemOf(key[..separator]));
            }
        }

        foreach (var candidate in candidates
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            reportedByCompanion.TryGetValue(Path.GetFullPath(candidate), out var reportedStems);

            foreach (var typeName in PartialTypeNamesOf(model, candidate, probes))
            {
                if ((reportedStems is not null && reportedStems.Contains(typeName))
                    || HasRenderedCounterpart(candidate, typeName, generatedByStemAndFolder, generatedByStem)
                    || HasGeneratedCounterpartOnDisk(candidate, typeName, probes)
                    || IsCustomHandlerSlot(candidate, typeName, customHandlerIndex, probes)
                    || IsPlatformMigrationFile(candidate))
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

    /// <summary>Whether a rendered generated file of the same type name stands in the folder relation of one hand-written file: the same folder or the aggregate root use-case companion folder.</summary>
    /// <param name="companion">The absolute hand-written file path.</param>
    /// <param name="typeName">The declared partial type name.</param>
    /// <param name="generatedByStemAndFolder">The rendered non-refused generated files indexed by stem and full folder.</param>
    /// <param name="generatedByStem">The rendered non-refused generated files indexed by stem.</param>
    /// <returns>True when a rendered counterpart stands in the folder relation.</returns>
    private static bool HasRenderedCounterpart(string companion, string typeName, Dictionary<(string Stem, string Folder), List<SyncPlan.SyncedFile>> generatedByStemAndFolder, Dictionary<string, List<SyncPlan.SyncedFile>> generatedByStem)
    {
        var companionFolder = Path.GetDirectoryName(companion);

        if (companionFolder is null)
        {
            return false;
        }

        var companionFullFolder = Path.GetFullPath(companionFolder);

        if (generatedByStemAndFolder.ContainsKey((typeName, companionFullFolder.ToUpperInvariant())))
        {
            return true;
        }

        if (!generatedByStem.TryGetValue(typeName, out var sameStem))
        {
            return false;
        }

        foreach (var file in sameStem)
        {
            if (IsRootUseCaseCompanion(companion, file.AbsolutePath, typeName))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether one hand-written handler file stands in the custom handler slot, memoized per companion and type name for the run.</summary>
    /// <param name="companion">The absolute hand-written file path.</param>
    /// <param name="typeName">The declared partial type name.</param>
    /// <param name="customHandlerIndex">The custom handler records indexed by handler id suffix.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the file stands in the custom handler slot folder.</returns>
    private static bool IsCustomHandlerSlot(string companion, string typeName, Dictionary<string, List<Record>> customHandlerIndex, ProbeCache probes)
    {
        var key = Path.GetFullPath(companion) + "\0" + typeName;

        if (!probes.CustomHandlerSlots.TryGetValue(key, out var verdict))
        {
            verdict = IsCustomHandlerSlotUncached(companion, typeName, customHandlerIndex);
            probes.CustomHandlerSlots[key] = verdict;
        }

        return verdict;
    }

    /// <summary>Whether one hand-written handler file stands in the custom handler slot: named for its type, ending in <c>Handler</c>, under <c>customHandler: true</c>, in the use-case folder its record names.</summary>
    /// <param name="companion">The absolute hand-written file path.</param>
    /// <param name="typeName">The declared partial type name.</param>
    /// <param name="customHandlerIndex">The custom handler records indexed by handler id suffix.</param>
    /// <returns>True when the file stands in the custom handler slot folder.</returns>
    private static bool IsCustomHandlerSlotUncached(string companion, string typeName, Dictionary<string, List<Record>> customHandlerIndex)
    {
        if (!typeName.EndsWith("Handler", StringComparison.Ordinal)
            || !string.Equals(Path.GetFileName(companion), typeName + ".cs", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var suffix = CustomHandlerSuffixOf(typeName);

        if (suffix.Length <= 1)
        {
            return false;
        }
        var companionFolder = Path.GetDirectoryName(companion);

        if (companionFolder is null)
        {
            return false;
        }

        var companionSegments = SegmentsOf(Path.GetFullPath(companionFolder));

        if (!customHandlerIndex.TryGetValue(suffix, out var matchingRecords))
        {
            return false;
        }

        foreach (var record in matchingRecords)
        {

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

    /// <summary>The distinct partial type names one hand-written file declares, memoized per file for the run.</summary>
    /// <param name="model">The loaded project model holding the shared syntax trees.</param>
    /// <param name="file">The absolute hand-written file path.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>The partial type names in declaration order.</returns>
    private static List<string> PartialTypeNamesOf(ProjectModel model, string file, ProbeCache probes)
    {
        var key = Path.GetFullPath(file);

        if (probes.PartialTypeNames.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var names = new List<string>();

        if (TryReadRoot(model, file, out var root) && root is not null)
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                    && !HasDotnetSourceGeneratorHook(declaration)
                    && !names.Contains(declaration.Identifier.ValueText, StringComparer.Ordinal))
                {
                    names.Add(declaration.Identifier.ValueText);
                }
            }
        }

        probes.PartialTypeNames[key] = names;
        return names;
    }

    /// <summary>Standard .NET compile-time Roslyn source-generator attribute simple names on types that require the <c>partial</c> modifier without a LiteSpec <c>.generated.cs</c> file.</summary>
    private static readonly HashSet<string> DotnetTypeGeneratorAttributes = new(StringComparer.Ordinal)
    {
        "JsonSerializable",
        "JsonSerializableAttribute",
        "OptionsValidator",
        "OptionsValidatorAttribute",
        "GeneratedComInterface",
        "GeneratedComInterfaceAttribute",
        "GeneratedComClass",
        "GeneratedComClassAttribute",
    };

    /// <summary>Standard .NET compile-time Roslyn source-generator attribute simple names on partial members that require the enclosing type to be <c>partial</c>.</summary>
    private static readonly HashSet<string> DotnetMemberGeneratorAttributes = new(StringComparer.Ordinal)
    {
        "GeneratedRegex",
        "GeneratedRegexAttribute",
        "LoggerMessage",
        "LoggerMessageAttribute",
        "LibraryImport",
        "LibraryImportAttribute",
        "JSImport",
        "JSImportAttribute",
        "JSExport",
        "JSExportAttribute",
    };

    /// <summary>Whether a partial type declaration requires <c>partial</c> for a built-in .NET compile-time Roslyn source generator (such as <c>[GeneratedRegex]</c>, <c>[LoggerMessage]</c>, or <c>[JsonSerializable]</c>).</summary>
    /// <param name="declaration">The partial type declaration to inspect.</param>
    /// <returns>True when the type or any of its partial members carries a standard .NET source-generator attribute.</returns>
    private static bool HasDotnetSourceGeneratorHook(TypeDeclarationSyntax declaration)
    {
        if (HasAttributeNamed(declaration.AttributeLists, DotnetTypeGeneratorAttributes))
        {
            return true;
        }

        foreach (var member in declaration.Members)
        {
            if (member.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && HasAttributeNamed(member.AttributeLists, DotnetMemberGeneratorAttributes))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether any attribute in <paramref name="lists"/> carries a simple name in <paramref name="names"/>.</summary>
    /// <param name="lists">The attribute lists to inspect.</param>
    /// <param name="names">The matching simple attribute names.</param>
    /// <returns>True when a matching attribute is present.</returns>
    private static bool HasAttributeNamed(SyntaxList<AttributeListSyntax> lists, HashSet<string> names)
    {
        foreach (var list in lists)
        {
            foreach (var attribute in list.Attributes)
            {
                var raw = attribute.Name.ToString();
                var dot = raw.LastIndexOf('.');
                var simple = dot >= 0 ? raw[(dot + 1)..] : raw;
                if (names.Contains(simple))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether a generated file for one type stands beside one hand-written file on disk, in the same folder, memoized per generated path for the run.</summary>
    /// <param name="companion">The absolute hand-written file path.</param>
    /// <param name="typeName">The declared partial type name.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when a generated counterpart file stands on disk.</returns>
    private static bool HasGeneratedCounterpartOnDisk(string companion, string typeName, ProbeCache probes)
    {
        var folder = Path.GetDirectoryName(companion);

        if (folder is null)
        {
            return false;
        }

        var generated = Path.Combine(folder, typeName + ".generated.cs");
        var key = Path.GetFullPath(generated);

        if (!probes.DiskCounterparts.TryGetValue(key, out var found))
        {
            found = File.Exists(generated);
            probes.DiskCounterparts[key] = found;
        }

        return found;
    }

    /// <summary>The rendered content of one generated file, from the rendered plans when known and else from the file on disk, memoized per target for the run.</summary>
    /// <param name="generatedContent">The rendered content of each generated file by full path.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>The rendered content, or null when no plan renders the file and it does not stand on disk.</returns>
    private static string? GeneratedContentOf(Dictionary<string, string> generatedContent, string target, ProbeCache probes)
    {
        var key = Path.GetFullPath(target);

        if (generatedContent.TryGetValue(key, out var content))
        {
            return content;
        }

        if (probes.DiskContents.TryGetValue(key, out var diskContent))
        {
            return diskContent;
        }

        string? read = null;

        try
        {
            read = File.Exists(target) ? File.ReadAllText(target) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            read = null;
        }

        probes.DiskContents[key] = read;
        return read;
    }

    /// <summary>Whether one hand-written partial companion stands in one of the four sanctioned partial hook slots for its generated file, the generated file declares that slot's hook, and the companion itself declares no sealed generated member beyond the slot hook: the aggregate root behavior slot (<c>partial void {Act}Body</c>), the cross-field validation slot (<c>partial void ValidateCrossFieldRules</c>, never <c>ValidateAsync</c>), the custom handler slot (<c>partial Task ExecuteAsync</c> under <c>customHandler: true</c>, never <c>HandleAsync</c>), or the custom module adapter wiring slot (<c>partial void ConfigureCustomAdapters</c>, never a generated wiring method). Outside the hook method named for each slot, only private helper methods may stand in the companion.</summary>
    /// <param name="model">The loaded project model holding the use-case records and the shared syntax trees.</param>
    /// <param name="companion">The absolute hand-written partial companion path.</param>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="generatedContent">The rendered content of the generated file, or null when unknown.</param>
    /// <param name="customHandlerIndex">The custom handler records indexed by handler id suffix.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the companion stands in a sanctioned partial hook slot whose hook the generated file declares and the companion stays within the hook.</returns>
    private static bool IsSanctionedPartial(ProjectModel model, string companion, string target, string? generatedContent, Dictionary<string, List<Record>> customHandlerIndex, ProbeCache probes)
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
            && HasPartialVoidMethod(generatedContent, "ValidateCrossFieldRules", probes)
            && CompanionStaysWithinHook(model, companion, stem, "ValidateAsync", "ValidateCrossFieldRules", probes))
        {
            return true;
        }

        if (exactName
            && sameDirectory
            && stem.EndsWith("Module", StringComparison.OrdinalIgnoreCase)
            && HasPartialVoidMethod(generatedContent, "ConfigureCustomAdapters", probes)
            && CompanionDeclaresNoGeneratedWiring(model, companion, stem, probes))
        {
            return true;
        }

        if (IsAggregateRootTarget(target, stem)
            && ((exactName && sameDirectory) || IsRootUseCaseCompanion(companion, target, stem))
            && HasPartialBodyMethod(generatedContent, probes))
        {
            return true;
        }

        if (exactName
            && sameDirectory
            && stem.EndsWith("Handler", StringComparison.OrdinalIgnoreCase)
            && HasCustomHandler(stem, customHandlerIndex)
            && HasPartialExecuteAsync(generatedContent, probes)
            && CompanionStaysWithinHook(model, companion, stem, "HandleAsync", "ExecuteAsync", probes))
        {
            return true;
        }

        if (sameDirectory
            && stem.StartsWith("EfCore", StringComparison.OrdinalIgnoreCase)
            && stem.EndsWith("Repository", StringComparison.OrdinalIgnoreCase)
            && (exactName || string.Equals(Path.GetFileName(companion), stem + ".Queries.cs", StringComparison.OrdinalIgnoreCase))
            && HasPartialClassDeclaration(generatedContent, stem, probes)
            && !CompanionMethodsOf(model, companion, stem, probes).Any(method => EfCoreRepositoryGeneratedMethods.Contains(method.Identifier.ValueText)))
        {
            return true;
        }

        return false;
    }

    /// <summary>Whether the generated file text declares a <c>partial</c> class named <paramref name="stem"/>.</summary>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <param name="stem">The expected type name.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the generated file declares the named type with the <c>partial</c> modifier.</returns>
    private static bool HasPartialClassDeclaration(string? content, string stem, ProbeCache probes) =>
        GeneratedProbeOf(probes, content).Classes
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && string.Equals(declaration.Identifier.ValueText, stem, StringComparison.OrdinalIgnoreCase));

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

    /// <summary>Indexes the records that set <c>customHandler: true</c> by the dotted kebab suffix their handler name derives, so slot checks resolve in one lookup instead of scanning every record.</summary>
    /// <param name="model">The loaded project model holding the use-case records.</param>
    /// <returns>The custom handler records by dotted kebab suffix, including the dot.</returns>
    private static Dictionary<string, List<Record>> BuildCustomHandlerIndex(ProjectModel model)
    {
        var index = new Dictionary<string, List<Record>>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (!CustomHandlerFlag(record.Raw))
            {
                continue;
            }

            var dot = record.Id.LastIndexOf('.');
            var suffix = dot >= 0 ? record.Id[dot..] : record.Id;

            if (!index.TryGetValue(suffix, out var bucket))
            {
                bucket = [];
                index[suffix] = bucket;
            }

            bucket.Add(record);
        }

        return index;
    }

    /// <summary>The dotted kebab suffix one handler name derives: its message name without the handler suffix and without a trailing command or query suffix, in kebab-case.</summary>
    /// <param name="handlerName">The handler type or stem name, ending in Handler.</param>
    /// <returns>The dotted kebab suffix, including the dot.</returns>
    private static string CustomHandlerSuffixOf(string handlerName)
    {
        var message = handlerName[..^"Handler".Length];

        if (message.EndsWith("Command", StringComparison.Ordinal))
        {
            message = message[..^"Command".Length];
        }
        else if (message.EndsWith("Query", StringComparison.Ordinal))
        {
            message = message[..^"Query".Length];
        }

        return "." + KebabOf(message);
    }

    /// <summary>Whether the use case of one generated handler stem declares <c>customHandler: true</c>.</summary>
    /// <param name="stem">The generated handler stem name.</param>
    /// <param name="customHandlerIndex">The custom handler records indexed by handler id suffix.</param>
    /// <returns>True when the handler use-case record sets customHandler to true.</returns>
    private static bool HasCustomHandler(string stem, Dictionary<string, List<Record>> customHandlerIndex) =>
        customHandlerIndex.TryGetValue(CustomHandlerSuffixOf(stem), out var bucket) && bucket.Count > 0;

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
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the generated text declares a partial void method of that name.</returns>
    private static bool HasPartialVoidMethod(string? content, string name, ProbeCache probes) =>
        GeneratedProbeOf(probes, content).Methods
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && declaration.ReturnType is PredefinedTypeSyntax predefined
                && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword)
                && string.Equals(declaration.Identifier.ValueText, name, StringComparison.Ordinal));

    /// <summary>Whether one generated text declares the custom handler hook: a partial <c>ExecuteAsync</c> method returning <c>Task</c> or <c>Task&lt;TResult&gt;</c>.</summary>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the generated text declares the partial ExecuteAsync hook.</returns>
    private static bool HasPartialExecuteAsync(string? content, ProbeCache probes) =>
        GeneratedProbeOf(probes, content).Methods
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && string.Equals(declaration.Identifier.ValueText, "ExecuteAsync", StringComparison.Ordinal)
                && IsTaskReturn(declaration.ReturnType));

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
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the generated text declares a partial void body method.</returns>
    private static bool HasPartialBodyMethod(string? content, ProbeCache probes) =>
        GeneratedProbeOf(probes, content).Methods
            .Any(declaration => declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                && declaration.ReturnType is PredefinedTypeSyntax predefined
                && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword)
                && declaration.Identifier.ValueText.Length > "Body".Length
                && declaration.Identifier.ValueText.EndsWith("Body", StringComparison.Ordinal));

    /// <summary>Whether one file stands inside a Platform <c>Persistence/Migrations</c> folder, where EF Core migrations pair partial migration classes with their designer and model snapshot companions (Slot 7).</summary>
    /// <param name="path">The absolute file path.</param>
    /// <returns>True when the path stands under Persistence/Migrations.</returns>
    private static bool IsPlatformMigrationFile(string path)
    {
        var segments = SegmentsOf(path);

        for (var at = 0; at + 2 < segments.Length; at++)
        {
            if (string.Equals(segments[at], "Persistence", StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[at + 1], "Migrations", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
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

    /// <summary>The syntax root of one C# file, from the model's shared syntax trees when the file stands there and else parsed from disk, or null when the file cannot be read.</summary>
    /// <param name="model">The loaded project model holding the shared syntax trees.</param>
    /// <param name="file">The absolute file path.</param>
    /// <param name="root">The syntax root, or null when the file cannot be read.</param>
    /// <returns>True when a root was read; otherwise false.</returns>
    private static bool TryReadRoot(ProjectModel model, string file, out SyntaxNode? root)
    {
        var fullPath = Path.GetFullPath(file);

        if (model.SourceTrees.TryGetValue(fullPath, out var fullTree))
        {
            root = fullTree.GetRoot();
            return true;
        }

        if (!string.Equals(fullPath, file, StringComparison.Ordinal)
            && model.SourceTrees.TryGetValue(file, out var rawTree))
        {
            root = rawTree.GetRoot();
            return true;
        }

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

    /// <summary>The methods the top-level partial type named <paramref name="stem" /> declares in one hand-written companion file, read through the model's shared syntax trees when available, memoized per companion and stem for the run.</summary>
    /// <param name="model">The loaded project model holding the shared syntax trees.</param>
    /// <param name="companion">The absolute hand-written companion path.</param>
    /// <param name="stem">The generated stem name the companion pairs with.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>The declared methods in declaration order; empty when the file or type cannot be read.</returns>
    private static List<MethodDeclarationSyntax> CompanionMethodsOf(ProjectModel model, string companion, string stem, ProbeCache probes)
    {
        var key = Path.GetFullPath(companion) + "\0" + stem;

        if (probes.CompanionMethods.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var methods = new List<MethodDeclarationSyntax>();

        if (TryReadRoot(model, companion, out var root) && root is not null)
        {
            foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (type.Parent is TypeDeclarationSyntax
                    || !string.Equals(type.Identifier.ValueText, stem, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                methods.AddRange(type.Members.OfType<MethodDeclarationSyntax>());
            }
        }

        probes.CompanionMethods[key] = methods;
        return methods;
    }

    /// <summary>Whether one companion type stays within its slot hook: it never declares the sealed generated method named <paramref name="forbiddenMethod" />, and outside the hook method named <paramref name="allowedHook" /> only private helper methods stand.</summary>
    /// <param name="model">The loaded project model holding the shared syntax trees.</param>
    /// <param name="companion">The absolute hand-written companion path.</param>
    /// <param name="stem">The generated stem name the companion pairs with.</param>
    /// <param name="forbiddenMethod">The sealed generated method name the companion must never declare.</param>
    /// <param name="allowedHook">The slot hook method name the companion may implement.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the companion declares no sealed generated method and no non-private method outside the hook.</returns>
    private static bool CompanionStaysWithinHook(ProjectModel model, string companion, string stem, string forbiddenMethod, string allowedHook, ProbeCache probes)
    {
        foreach (var method in CompanionMethodsOf(model, companion, stem, probes))
        {
            if (string.Equals(method.Identifier.ValueText, forbiddenMethod, StringComparison.Ordinal))
            {
                return false;
            }

            if (!string.Equals(method.Identifier.ValueText, allowedHook, StringComparison.Ordinal)
                && !method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PrivateKeyword)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether one module companion declares no generated wiring method: only the <c>ConfigureCustomAdapters</c> hook implementation and private helpers may stand in that file.</summary>
    /// <param name="model">The loaded project model holding the shared syntax trees.</param>
    /// <param name="companion">The absolute hand-written companion path.</param>
    /// <param name="stem">The generated module stem name.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the companion declares no generated wiring method name.</returns>
    private static bool CompanionDeclaresNoGeneratedWiring(ProjectModel model, string companion, string stem, ProbeCache probes) =>
        !CompanionMethodsOf(model, companion, stem, probes).Any(method => ModuleGeneratedMethods.Contains(method.Identifier.ValueText));

    /// <summary>Whether one companion method list declares a custom <c>ExecuteAsync</c> implementation with a body and the two hook parameters.</summary>
    /// <param name="model">The loaded project model holding the shared syntax trees.</param>
    /// <param name="companion">The absolute hand-written companion path.</param>
    /// <param name="stem">The generated handler stem name.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the companion type declares a two-parameter ExecuteAsync method with a body.</returns>
    private static bool CompanionDeclaresCustomExecute(ProjectModel model, string companion, string stem, ProbeCache probes) =>
        CompanionMethodsOf(model, companion, stem, probes).Any(method =>
            string.Equals(method.Identifier.ValueText, "ExecuteAsync", StringComparison.Ordinal)
            && method.ParameterList.Parameters.Count == 2
            && (method.Body is not null || method.ExpressionBody is not null));

    /// <summary>Whether one hand-written handler companion cleanly occupies the custom handler slot on its own contents alone: the record opts in, the file stands in the slot folder, it implements <c>ExecuteAsync</c> with a body, and it never declares <c>HandleAsync</c> or any other non-private method outside the hook. This check needs no generated content, so a shape refusal that withholds the generated file cannot hide or falsely condemn the slot.</summary>
    /// <param name="model">The loaded project model holding the shared syntax trees.</param>
    /// <param name="companion">The absolute hand-written companion path.</param>
    /// <param name="stem">The generated handler stem name.</param>
    /// <param name="customHandlerIndex">The custom handler records indexed by handler id suffix.</param>
    /// <param name="probes">The per-run probe cache.</param>
    /// <returns>True when the companion cleanly occupies the custom handler slot.</returns>
    private static bool IsCleanCustomHandlerSlot(ProjectModel model, string companion, string stem, Dictionary<string, List<Record>> customHandlerIndex, ProbeCache probes) =>
        stem.EndsWith("Handler", StringComparison.OrdinalIgnoreCase)
        && HasCustomHandler(stem, customHandlerIndex)
        && IsCustomHandlerSlot(companion, stem, customHandlerIndex, probes)
        && CompanionStaysWithinHook(model, companion, stem, "HandleAsync", "ExecuteAsync", probes)
        && CompanionDeclaresCustomExecute(model, companion, stem, probes);

    /// <summary>The candidate hand-written file that stands for one generated target when no rendered bypass file and no recorded suppressor names it: a same-folder file of the target stem first, then any file of that stem, then a file declaring the target type; unpaired candidates win when one exists.</summary>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="stem">The generated stem name.</param>
    /// <param name="candidateIndex">The pre-indexed candidate hand-written files in scope.</param>
    /// <param name="pairedSuppressors">The suppressor paths already paired with an earlier target.</param>
    /// <returns>The candidate suppressor path, or null when no candidate matches.</returns>
    private static string? CandidateSuppressorOf(string target, string stem, SyncAudit.CandidateIndex candidateIndex, HashSet<string> pairedSuppressors)
    {
        var folder = Path.GetDirectoryName(target) ?? "";

        string? BestFrom(List<string> bucket)
        {
            string? pairedPick = null;

            foreach (var candidate in bucket)
            {
                if (string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!pairedSuppressors.Contains(candidate))
                {
                    return candidate;
                }

                pairedPick ??= candidate;
            }

            return pairedPick;
        }

        return BestFrom(candidateIndex.ByFolderAndStem(folder, stem))
            ?? BestFrom(candidateIndex.ByStem(stem))
            ?? BestFrom(candidateIndex.ByDeclaredType(stem));
    }

    /// <summary>The probe of one generated file text, parsed once per rendered content instance for the run.</summary>
    /// <param name="probes">The per-run probe cache.</param>
    /// <param name="content">The generated file text, or null when unknown.</param>
    /// <returns>The method and class declarations of the text in declaration order.</returns>
    private static GeneratedProbe GeneratedProbeOf(ProbeCache probes, string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return EmptyGeneratedProbe;
        }

        if (!probes.GeneratedProbes.TryGetValue(content, out var probe))
        {
            var root = CSharpSyntaxTree.ParseText(content).GetRoot();
            var methods = new List<MethodDeclarationSyntax>();
            var classes = new List<ClassDeclarationSyntax>();

            foreach (var node in root.DescendantNodes())
            {
                if (node is MethodDeclarationSyntax method)
                {
                    methods.Add(method);
                }
                else if (node is ClassDeclarationSyntax declaration)
                {
                    classes.Add(declaration);
                }
            }

            probe = new GeneratedProbe { Methods = methods, Classes = classes };
            probes.GeneratedProbes[content] = probe;
        }

        return probe;
    }

    /// <summary>The deduplication key of one generated target and suppressor pair.</summary>
    /// <param name="target">The absolute generated file path.</param>
    /// <param name="suppressor">The absolute hand-written suppressor path.</param>
    /// <returns>The target and suppressor pair key.</returns>
    private static string SuppressorPairKey(string target, string suppressor) =>
        Path.GetFullPath(target) + "|" + Path.GetFullPath(suppressor);

    /// <summary>Per-run probe results for the suppression checks: each generated text parses once and each companion file scans once, however many slot probes ask.</summary>
    private sealed class ProbeCache
    {
        /// <summary>Gets the generated-text probes by rendered content instance.</summary>
        public Dictionary<string, GeneratedProbe> GeneratedProbes { get; } = new(ReferenceEqualityComparer.Instance);

        /// <summary>Gets the companion method lists by full companion path and stem.</summary>
        public Dictionary<string, List<MethodDeclarationSyntax>> CompanionMethods { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the partial type names by full file path.</summary>
        public Dictionary<string, List<string>> PartialTypeNames { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the custom-handler-slot verdicts by full companion path and type name.</summary>
        public Dictionary<string, bool> CustomHandlerSlots { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the on-disk generated-counterpart verdicts by full generated path.</summary>
        public Dictionary<string, bool> DiskCounterparts { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the on-disk contents read as fallback, by full path; a null value records a missing or unreadable file.</summary>
        public Dictionary<string, string?> DiskContents { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>The method and class declarations one generated file text carries, collected in one parse for the slot probes.</summary>
    private sealed class GeneratedProbe
    {
        /// <summary>Gets the method declarations in declaration order.</summary>
        public List<MethodDeclarationSyntax> Methods { get; init; } = [];

        /// <summary>Gets the class declarations in declaration order.</summary>
        public List<ClassDeclarationSyntax> Classes { get; init; } = [];
    }
}
