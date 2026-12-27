using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Agent;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Scaffold;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The <c>litespec sync</c> command: writes the pure data the records determine,
///     from the <c>generate</c> targets and the frontend clients of the consumer declaration.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class SyncCommand
{
    /// <summary>The usage text for the sync command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage: litespec sync [--root <consumer>] [--check] [--clients] [--verify] [--changed] [--module <module>] [--kind <kind>] [--scaffold <id> [--diff] [--no-tests]] [--help]

        Formats records, renders derived artifacts, writes all convention-derived sealed
        generated files for the project's stacks, persistence binding, and selected
        extensions, and updates AGENTS.md, .agents/rules/, and harness hooks.
        With --check it writes nothing and exits 1 when any file would change, when a hand-written file
        suppresses a generated file outside a sanctioned slot, or when the model bridge is stale.
        With --clients it also runs each configured client's OpenAPI export script and
        @hey-api/openapi-ts regeneration in its package folder, after the sync files
        are written. --clients cannot combine with --check, because regeneration writes files.
        With --verify it runs chunked 'fuse check <paths> --brief' over the generated C#
        files written by sync. --verify cannot combine with --check or --scaffold.
        With --scaffold <id> it writes the starter hand-owned files of one use case,
        aggregate, reaction, job, process, or screen record (skipping existing files).
        With --module <module> or --kind <kind> it writes only that module's or kind's
        files, deletes only files inside that filtered scope, and stands down the
        global orphan sweep, generated-region, frontend-record, and
        agent-file passes (the model bridge still verifies and refreshes), so other modules' and
        kinds' files stay untouched.

          --root       The consumer repository to read. Defaults to the working directory.
          --check      Write nothing; list each file that would change and exit 1 when any would.
          --clients    Run each configured OpenAPI export and client regeneration step.
          --verify     Run chunked 'fuse check --brief' over generated C# files written by sync.
          --changed    Sync only the single module whose records changed in git status (exits 0 when none changed; falls back to full sync when multiple modules changed).
          --module     Write only the named module's files (kebab-case or PascalCase).
          --kind       Write only the named sync kind's files.
          --scaffold   Scaffold hand-owned starter files for one record id.
          --diff       With --scaffold, print each file that would be created without writing.
          --no-tests   With --scaffold, omit starter test files.
          --help       Print this text and exit.

        Exit codes: 0 the files are written or --check found every file current, 1 a file would change with --check, the records cannot be read, a file cannot be written, a sync target is invalid (the valid targets are still written), a client step fails (the sync files are still written), or --verify reports compiler/analyzer errors, 2 the options are invalid or the project file is missing.
        """;

    /// <summary>Runs the sync command.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code: 0 written or current, 1 drift with --check, an unreadable record or a screen route that cannot render, 2 usage error or unreadable consumer.</returns>
    public static int Run(string[] args)
    {
        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        var parsed = CliArgs.Parse(
            args,
            ["--check", "--clients", "--verify", "--changed", "--diff", "--no-tests", "--verbose"],
            ["--root", "--scaffold", "--module", "--kind"],
            maxPositionals: 0);

        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        var moduleFilter = parsed.Value("--module");
        var kindFilter = parsed.Value("--kind");

        if (moduleFilter is { Length: 0 })
        {
            return CommandFailure.UsageError("Option --module needs a module name.", Usage, json: false);
        }

        if (kindFilter is { Length: 0 })
        {
            return CommandFailure.UsageError("Option --kind needs a sync kind.", Usage, json: false);
        }

        moduleFilter = string.IsNullOrWhiteSpace(moduleFilter) ? null : moduleFilter;
        kindFilter = string.IsNullOrWhiteSpace(kindFilter) ? null : kindFilter;
        var filtered = moduleFilter is not null || kindFilter is not null;

        var scaffoldId = parsed.Value("--scaffold");

        if (scaffoldId is not null)
        {
            if (scaffoldId.Length == 0)
            {
                return CommandFailure.UsageError("Option --scaffold needs a record id.", Usage, json: false);
            }

            if (parsed.Has("--check") || parsed.Has("--clients") || parsed.Has("--verify"))
            {
                return CommandFailure.UsageError("--scaffold cannot be combined with --check, --clients, or --verify.", Usage, json: false);
            }

            if (filtered)
            {
                return CommandFailure.UsageError("--scaffold cannot be combined with --module or --kind.", Usage, json: false);
            }

            var scaffoldArgs = new List<string> { scaffoldId };

            if (parsed.Value("--root") is { Length: > 0 } scaffoldRoot)
            {
                scaffoldArgs.Add("--root");
                scaffoldArgs.Add(scaffoldRoot);
            }

            if (parsed.Has("--diff"))
            {
                scaffoldArgs.Add("--diff");
            }

            if (parsed.Has("--no-tests"))
            {
                scaffoldArgs.Add("--no-tests");
            }

            return ScaffoldCommand.Run([.. scaffoldArgs]);
        }

        if (parsed.Has("--diff") || parsed.Has("--no-tests"))
        {
            return CommandFailure.UsageError("--diff and --no-tests require --scaffold <id>.", Usage, json: false);
        }

        if (parsed.Has("--check") && parsed.Has("--clients"))
        {
            return CommandFailure.UsageError(
                "--clients cannot be combined with --check, because client regeneration writes files.",
                Usage,
                json: false);
        }

        if (parsed.Has("--check") && parsed.Has("--verify"))
        {
            return CommandFailure.UsageError(
                "--verify cannot be combined with --check, because --verify checks files written during sync.",
                Usage,
                json: false);
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var check = parsed.Has("--check");
        var verbose = parsed.Has("--verbose");
        var changedOnly = parsed.Has("--changed");

        if (changedOnly && (moduleFilter is not null || scaffoldId is not null))
        {
            return CommandFailure.UsageError("--changed cannot be combined with --module or --scaffold.", Usage, json: false);
        }

        if (changedOnly)
        {
            var changedModules = ChangedModulesInGit(config.Root);
            if (changedModules.Count == 0)
            {
                // No module changed, so no scoped suppression discovery runs; the model
                // bridge still verifies (check) or refreshes (write), so a stale bridge
                // is caught on scoped pre-commit checks too.
                var changedBridgeModel = ModelBuilder.Build(config, forSync: true);
                var changedBridgeFile = ModelBridgeRenderer.BuildFile(changedBridgeModel);
                var changedBridgeStale = IsBridgeStale(config.Root, changedBridgeFile);

                if (check)
                {
                    if (changedBridgeStale)
                    {
                        CliHost.Out.WriteLine(PathText.Relative(config.Root, changedBridgeFile.AbsolutePath));
                        CliHost.Out.WriteLine("1 files would change.");
                        return 1;
                    }

                    CliHost.Out.WriteLine("0 files would change.");
                    return 0;
                }

                ModelBridgeRenderer.WriteIfChanged(changedBridgeModel);
                EnsureGitHooksActivated(config.Root);
                CliHost.Out.WriteLine("No changed module records; nothing to sync.");
                return 0;
            }

            if (changedModules.Count == 1)
            {
                moduleFilter = changedModules[0];
                filtered = true;
            }
        }

        var syncWatch = System.Diagnostics.Stopwatch.StartNew();
        var phaseStartMs = 0L;
        var modelPhaseMs = 0L;
        var planPhaseMs = 0L;
        var writePhaseMs = 0L;
        var (formattedFiles, formatInvalid) = changedOnly && filtered
            ? (new List<string>(), new List<string>())
            : RecordFormatter.Format(config, check);
        phaseStartMs = syncWatch.ElapsedMilliseconds;

        if (formatInvalid.Count > 0)
        {
            foreach (var file in formatInvalid)
            {
                CliHost.Error.WriteLine($"{file}: does not parse.");
            }

            CliHost.Out.WriteLine("0 files rewritten.");
            return 2;
        }

        if (string.Equals(kindFilter, "format", StringComparison.OrdinalIgnoreCase))
        {
            CliHost.Out.WriteLine(check
                ? $"{formattedFiles.Count} file(s) would be rewritten."
                : $"{formattedFiles.Count} file(s) rewritten.");
            return check && formattedFiles.Count > 0 ? 1 : 0;
        }

        var model = ModelBuilder.Build(config, onlyModule: moduleFilter, forSync: true);

        // A synced file must never be quietly short: when a record file
        // does not parse, sync writes nothing and names each invalid file instead.
        var invalid = model.Problems
            .Where(finding => finding.Code == "record-invalid" && IsParseFailure(finding))
            .Select(finding => PathText.Relative(config.Root, finding.Path))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        if (invalid.Count > 0)
        {
            foreach (var file in invalid)
            {
                CliHost.Error.WriteLine($"{file}: does not parse.");
            }

            CliHost.Out.WriteLine("0 files rewritten.");
            return 2;
        }

        modelPhaseMs = syncWatch.ElapsedMilliseconds - phaseStartMs;
        phaseStartMs = syncWatch.ElapsedMilliseconds;
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterModule: moduleFilter, FilterKind: kindFilter));

        // A filtered plan already stands the recursive orphan sweep down, but its
        // folder-level and legacy collectors can still name a file outside the
        // module: keep only deletions the module filter names, so a targeted sync
        // never deletes another module's generated files.
        if (!string.IsNullOrWhiteSpace(moduleFilter))
        {
            var scopedDeletions = plan.Deletions
                .Where(deleted => PathInModuleScope(deleted.AbsolutePath, moduleFilter))
                .ToList();

            if (scopedDeletions.Count != plan.Deletions.Count)
            {
                plan = plan with { Deletions = scopedDeletions };
            }
        }
        planPhaseMs = syncWatch.ElapsedMilliseconds - phaseStartMs;
        phaseStartMs = syncWatch.ElapsedMilliseconds;

        // A target error stops only that target: every file that rendered
        // cleanly is still written or reported, and the command exits 1.
        // Warnings are emitted once by WriteSummary at the end of the run.
        foreach (var targetError in plan.Errors)
        {
            CliHost.Error.WriteLine(targetError);
        }

        // Lock 2: a --check fails on every unauthorized hand-written suppressor
        // in the active scope, beside the file drift reported below.
        List<SyncAudit.SuppressedPair> unauthorizedSuppressors = [];
        var suppressionDiscoveryFailed = false;

        if (check)
        {
            (unauthorizedSuppressors, suppressionDiscoveryFailed) = UnauthorizedSuppressors(model, moduleFilter, kindFilter);

            foreach (var pair in unauthorizedSuppressors)
            {
                var recordText = pair.RecordId.Length > 0 ? pair.RecordId : "an unknown record";
                CliHost.Error.WriteLine(
                    $"error: Hand-written file '{PathText.Relative(config.Root, pair.SuppressorPath)}' suppresses generated file '{PathText.Relative(config.Root, pair.GeneratedPath)}' for record '{recordText}'. Remove the hand-written file so sync writes the generated file, or move its code into a sanctioned slot (a partial companion, or a use case declared customHandler: true).");
            }
        }

        var bridgeFile = ModelBridgeRenderer.BuildFile(model);
        var bridgeStale = IsBridgeStale(config.Root, bridgeFile);

        // The read-and-compare runs in parallel into a pre-sized status array;
        // the changed list is then taken in plan order, so the reported and
        // written order stays exactly the sequential pass's order.
        var isChanged = new bool[plan.Files.Count];
        Parallel.For(
            0,
            plan.Files.Count,
            index =>
            {
                var file = plan.Files[index];

                try
                {
                    isChanged[index] = !File.Exists(file.AbsolutePath)
                        || File.ReadAllText(file.AbsolutePath) != file.Content;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // An unreadable file counts as changed; the write below
                    // surfaces the real failure for that file.
                    isChanged[index] = true;
                }
            });
        var changed = plan.Files
            .Where((_, index) => isChanged[index])
            .ToList();

        if (!check)
        {
            foreach (var file in changed)
            {
                try
                {
                    if (Path.GetDirectoryName(file.AbsolutePath) is { Length: > 0 } folder)
                    {
                        Directory.CreateDirectory(folder);
                    }

                    File.WriteAllText(file.AbsolutePath, file.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    return CommandFailure.Fail($"Cannot write '{PathText.Relative(config.Root, file.AbsolutePath)}': {exception.Message}", json: false, code: 1);
                }
            }

            foreach (var deleted in plan.Deletions)
            {
                try
                {
                    File.Delete(deleted.AbsolutePath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    return CommandFailure.Fail($"Cannot delete '{PathText.Relative(config.Root, deleted.AbsolutePath)}': {exception.Message}", json: false, code: 1);
                }
            }

            PruneEmptyParents(plan.Deletions, config);

            // The model bridge refreshes in every write mode, filtered or not,
            // so a partial sync never leaves a stale Bridge v2 behind.
            ModelBridgeRenderer.WriteIfChanged(model);
            EnsureGitHooksActivated(config.Root);
        }

        // A filtered sync writes only its scope: the generated-region and
        // frontend-record passes rewrite record pages and frontend files for
        // every module and kind, so they stand down while filtered.
        IReadOnlyList<string> renderedRegions = filtered ? [] : GeneratedRegions.Render(model, check);
        IReadOnlyList<string> renderedFrontend = filtered ? [] : FrontendRecords.Write(model, check);
        writePhaseMs = syncWatch.ElapsedMilliseconds - phaseStartMs;
        var reported = new List<string>();
        reported.AddRange(formattedFiles);
        reported.AddRange(changed.Select(file => PathText.Relative(config.Root, file.AbsolutePath)));
        reported.AddRange(plan.Deletions.Select(deleted => PathText.Relative(config.Root, deleted.AbsolutePath)));
        reported.AddRange(renderedRegions);
        reported.AddRange(renderedFrontend);

        if (check && bridgeStale)
        {
            reported.Add(PathText.Relative(config.Root, bridgeFile.AbsolutePath));
        }

        foreach (var file in reported)
        {
            CliHost.Out.WriteLine(file);
        }

        var total = reported.Count;
        CliHost.Out.WriteLine(check ? $"{total} files would change." : $"{total} files rewritten.");
        PrintSyncSummary(plan);

        var exit = plan.Errors.Count > 0 || suppressionDiscoveryFailed || unauthorizedSuppressors.Count > 0 || (check && total > 0) ? 1 : 0;

        if (!filtered && LiteSpecHome.Root is not null && File.Exists(Path.Combine(config.Root, "AGENTS.md")))
        {
            string[] agentArgs = check
                ? ["sync", "--root", config.Root, "--check"]
                : ["sync", "--root", config.Root];
            var agentExit = AgentSyncCommand.Run(agentArgs);
            if (agentExit != 0 && exit == 0)
            {
                exit = agentExit;
            }
        }

        if (parsed.Has("--clients") && !RegenerateClients(config))
        {
            exit = 1;
        }

        if (parsed.Has("--verify"))
        {
            var writtenCsFiles = changed
                .Select(file => PathText.Relative(config.Root, file.AbsolutePath))
                .Concat(renderedRegions)
                .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();

            var verifyResult = SyncVerifyRunner.Verify(config.Root, writtenCsFiles);

            if (!string.IsNullOrWhiteSpace(verifyResult.Output))
            {
                CliHost.Out.WriteLine(verifyResult.Output.TrimEnd());
            }

            if (!string.IsNullOrWhiteSpace(verifyResult.Error))
            {
                CliHost.Error.WriteLine(verifyResult.Error.TrimEnd());
            }

            if (!verifyResult.Passed)
            {
                exit = 1;
            }
        }

        if (verbose)
        {
            CliHost.Error.WriteLine(
                $"[sync] model: {modelPhaseMs}ms, plan: {planPhaseMs}ms, write: {writePhaseMs}ms, total: {syncWatch.ElapsedMilliseconds}ms");
        }

        return exit;
    }

    /// <summary>Whether <paramref name="absolutePath"/> lies inside the module project or module folder the module filter names, matching module path segments rather than arbitrary substrings so a targeted sync never deletes another module's generated files.</summary>
    /// <param name="absolutePath">The absolute candidate file path.</param>
    /// <param name="moduleFilter">The module filter as passed on the command line.</param>
    /// <returns>True when the path belongs to the filtered module's own project or folder.</returns>
    private static bool PathInModuleScope(string absolutePath, string moduleFilter)
    {
        var pascal = SyncNaming.Pascal(moduleFilter);
        var kebab = moduleFilter.ToLowerInvariant();
        var segments = absolutePath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < segments.Length; i++)
        {
            var seg = segments[i];
            if (seg.Equals("Modules", StringComparison.OrdinalIgnoreCase) && i + 1 < segments.Length)
            {
                var modSeg = segments[i + 1];
                return modSeg.Equals(pascal, StringComparison.OrdinalIgnoreCase)
                    || modSeg.Equals(kebab, StringComparison.OrdinalIgnoreCase)
                    || modSeg.EndsWith("." + pascal, StringComparison.OrdinalIgnoreCase)
                    || modSeg.EndsWith("." + pascal + ".Contracts", StringComparison.OrdinalIgnoreCase);
            }
        }

        return segments.Any(seg =>
            seg.Equals(pascal, StringComparison.OrdinalIgnoreCase)
            || seg.Equals(kebab, StringComparison.OrdinalIgnoreCase)
            || seg.EndsWith("." + pascal, StringComparison.OrdinalIgnoreCase)
            || seg.EndsWith("." + pascal + ".Contracts", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Prints the bottom sync summary on the error stream when the plan has target
    ///     errors, non-blocking warnings, or orphan generated files the recursive sweep
    ///     stood down from deleting: the counts first, then each error, each warning, and
    ///     up to twenty skipped orphan paths. A clean plan prints nothing, so normal
    ///     clean output stays uncluttered.
    /// </summary>
    /// <param name="plan">The sync plan whose errors, warnings, and skipped orphans the summary reports.</param>
    private static void PrintSyncSummary(SyncPlan.Plan plan)
    {
        const int listedOrphans = 20;
        IReadOnlyList<string> skippedOrphans = plan.SkippedOrphans ?? [];

        if (plan.Errors.Count == 0 && plan.Warnings.Count == 0 && skippedOrphans.Count == 0)
        {
            return;
        }

        var parts = new List<string>();

        if (plan.Errors.Count > 0)
        {
            parts.Add($"{plan.Errors.Count} {(plan.Errors.Count == 1 ? "error" : "errors")}");
        }

        if (plan.Warnings.Count > 0)
        {
            parts.Add($"{plan.Warnings.Count} {(plan.Warnings.Count == 1 ? "warning" : "warnings")}");
        }

        if (skippedOrphans.Count > 0)
        {
            var noun = skippedOrphans.Count == 1 ? "file" : "files";
            parts.Add($"{skippedOrphans.Count} orphan generated {noun} not deleted (target errors stood down recursive sweep)");
        }

        CliHost.Error.WriteLine($"Summary: {string.Join(", ", parts)}.");

        foreach (var targetError in plan.Errors)
        {
            CliHost.Error.WriteLine(targetError);
        }

        foreach (var warning in plan.Warnings)
        {
            CliHost.Error.WriteLine($"warning: {warning}");
        }

        foreach (var orphan in skippedOrphans.Take(listedOrphans))
        {
            CliHost.Error.WriteLine(orphan);
        }

        if (skippedOrphans.Count > listedOrphans)
        {
            CliHost.Error.WriteLine($"... and {skippedOrphans.Count - listedOrphans} more");
        }
    }

    /// <summary>
    ///     Prunes the empty parent folders that deleting orphan generated files leaves
    ///     behind, walking up from each deleted file until a folder still holds something,
    ///     a configured root folder is reached, or the consumer root is reached. Configured
    ///     roots (the module folders, the tests folder, the sources folder, and the
    ///     <c>.litespec</c> folder) are never removed, and only empty folders are removed.
    /// </summary>
    /// <param name="deletions">The deleted files whose parent folders may now be empty.</param>
    /// <param name="config">The consumer declaration holding the configured root folders.</param>
    private static void PruneEmptyParents(IReadOnlyList<SyncPlan.DeletedFile> deletions, ConsumerConfig config)
    {
        var root = Path.GetFullPath(config.Root);
        var protectedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };
        var protectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Modules",
            "tests",
            "src",
            ".litespec",
        };

        void Protect(string? folder)
        {
            if (!string.IsNullOrWhiteSpace(folder))
            {
                protectedFolders.Add(Path.GetFullPath(folder));
            }
        }

        foreach (var folder in config.ModulesRoots)
        {
            Protect(folder);
        }

        foreach (var folder in config.WebApiRoots)
        {
            Protect(folder);
        }

        foreach (var folder in config.WorkerRoots)
        {
            Protect(folder);
        }

        foreach (var folder in config.TestRoots)
        {
            Protect(folder);
        }

        Protect(config.KernelRoot);
        Protect(config.PlatformRoot);
        Protect(Path.Combine(root, ".litespec", "proof", "withheld"));

        foreach (var deleted in deletions)
        {
            for (var folder = Path.GetDirectoryName(Path.GetFullPath(deleted.AbsolutePath));
                 folder is { Length: > 0 };
                 folder = Path.GetDirectoryName(folder))
            {
                var full = Path.GetFullPath(folder);

                if (protectedFolders.Contains(full)
                    || protectedNames.Contains(Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))))
                {
                    break;
                }

                if (!Directory.Exists(full))
                {
                    continue;
                }

                try
                {
                    if (Directory.EnumerateFileSystemEntries(full).Any())
                    {
                        break;
                    }

                    Directory.Delete(full, recursive: false);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    break;
                }
            }
        }
    }

    /// <summary>
    ///     Runs each configured client's OpenAPI export and regeneration steps in
    ///     its package folder: the package export script when one is configured
    ///     (<c>api:export</c>, <c>openapi:export</c>, or <c>export:openapi</c>),
    ///     then the <c>api:codegen</c> script, or <c>openapi-ts</c> against the
    ///     package <c>openapi.config.ts</c> when the package declares no script.
    /// </summary>
    /// <param name="config">The consumer declaration holding the frontend clients.</param>
    /// <returns>True when every configured client regenerated; otherwise false.</returns>
    private static bool RegenerateClients(ConsumerConfig config)
    {
        var packages = ClientPackages(config);

        if (packages.Count == 0)
        {
            CliHost.Error.WriteLine(
                "No configured frontend client to regenerate: name a frontend client contract and generated folder in the project file.");
            return false;
        }

        var regenerated = true;
        foreach (var package in packages)
        {
            var relative = PathText.Relative(config.Root, package);
            var scripts = ReadScripts(package, relative, ref regenerated);

            if (scripts is null)
            {
                continue;
            }

            var exportScript = ExportScriptOf(scripts);
            if (exportScript is not null
                && !RunStep(package, relative, "pnpm", ["run", exportScript], ref regenerated))
            {
                continue;
            }

            if (scripts.Contains("api:codegen"))
            {
                RunStep(package, relative, "pnpm", ["run", "api:codegen"], ref regenerated);
            }
            else if (File.Exists(Path.Combine(package, "openapi.config.ts")))
            {
                RunStep(package, relative, "pnpm", ["exec", "openapi-ts", "-c", "openapi.config.ts"], ref regenerated);
            }
            else
            {
                CliHost.Error.WriteLine(
                    $"Cannot regenerate the client in '{relative}': no api:codegen script and no openapi.config.ts configure the @hey-api/openapi-ts generator there.");
                regenerated = false;
            }
        }

        return regenerated;
    }

    /// <summary>The package folders holding a configured client, in path order, without duplicates.</summary>
    /// <param name="config">The consumer declaration holding the frontend clients.</param>
    /// <returns>The client package folders.</returns>
    private static List<string> ClientPackages(ConsumerConfig config)
    {
        var seeds = new List<string>();

        foreach (var frontend in config.Frontends)
        {
            if (frontend.Client is { } client)
            {
                seeds.Add(Path.GetDirectoryName(client.Contract) ?? client.Contract);
                seeds.Add(client.Generated);
            }
        }

        if (config.ContractPath is { } contract)
        {
            seeds.Add(Path.GetDirectoryName(contract) ?? contract);
        }

        if (config.ApiClientSrc.Length > 0)
        {
            seeds.Add(config.ApiClientSrc);
        }

        var packages = new List<string>();
        foreach (var seed in seeds)
        {
            if (PackageOf(seed, config.Root) is { } package
                && !packages.Contains(package, StringComparer.Ordinal))
            {
                packages.Add(package);
            }
        }

        packages.Sort(StringComparer.Ordinal);
        return packages;
    }

    /// <summary>
    ///     The folder holding <c>openapi.config.ts</c> at or above a seed folder,
    ///     up to and including the consumer root, or null when none holds one.
    /// </summary>
    /// <param name="seed">The folder to start from: a contract folder, a generated folder, or the client sources.</param>
    /// <param name="root">The consumer root the walk stops at.</param>
    /// <returns>The package folder, or null.</returns>
    private static string? PackageOf(string seed, string root)
    {
        for (var folder = Path.GetFullPath(seed); ; folder = Path.GetDirectoryName(folder) ?? folder)
        {
            if (File.Exists(Path.Combine(folder, "openapi.config.ts")))
            {
                return folder;
            }

            if (string.Equals(folder, Path.GetFullPath(root), StringComparison.Ordinal)
                || Path.GetDirectoryName(folder) is null)
            {
                return null;
            }
        }
    }

    /// <summary>The script names a package folder declares, or null when its package file cannot be read.</summary>
    /// <param name="package">The client package folder.</param>
    /// <param name="relative">The package folder relative to the consumer root, for messages.</param>
    /// <param name="regenerated">Set false when the package file cannot be read.</param>
    /// <returns>The script names, or null.</returns>
    private static HashSet<string>? ReadScripts(string package, string relative, ref bool regenerated)
    {
        var file = Path.Combine(package, "package.json");
        var scripts = new HashSet<string>(StringComparer.Ordinal);

        if (!File.Exists(file))
        {
            return scripts;
        }

        try
        {
            if (JsonNode.Parse(File.ReadAllText(file)) is JsonObject document
                && document["scripts"] is JsonObject declared)
            {
                foreach (var pair in declared)
                {
                    scripts.Add(pair.Key);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        {
            CliHost.Error.WriteLine($"Cannot read '{relative}/package.json': {exception.Message}");
            regenerated = false;
            return null;
        }

        return scripts;
    }

    /// <summary>The configured OpenAPI export script name, or null when the package declares none.</summary>
    /// <param name="scripts">The script names the package declares.</param>
    /// <returns>The export script name, or null.</returns>
    private static string? ExportScriptOf(HashSet<string> scripts)
    {
        foreach (var candidate in new[] { "api:export", "openapi:export", "export:openapi" })
        {
            if (scripts.Contains(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Runs one client step in its package folder and reports the outcome.</summary>
    /// <param name="package">The client package folder.</param>
    /// <param name="relative">The package folder relative to the consumer root, for messages.</param>
    /// <param name="file">The program to run.</param>
    /// <param name="args">The program arguments, in order.</param>
    /// <param name="regenerated">Set false when the step fails.</param>
    /// <returns>True when the step exits 0; otherwise false.</returns>
    private static bool RunStep(
        string package, string relative, string file, IReadOnlyList<string> args, ref bool regenerated)
    {
        var result = ProcessRunner.Capture(file, args, package, TimeSpan.FromMinutes(5));
        var command = file + " " + string.Join(" ", args);

        if (result.Status == 0)
        {
            CliHost.Out.WriteLine($"{relative}: ran {command}.");
            return true;
        }

        var detail = result.Error.Trim().Length > 0 ? result.Error.Trim() : result.Stdout.Trim();
        CliHost.Error.WriteLine(detail.Length > 0
            ? $"Cannot regenerate the client in '{relative}': {command} failed: {TailOf(detail)}"
            : $"Cannot regenerate the client in '{relative}': {command} failed.");
        regenerated = false;
        return false;
    }

    /// <summary>The last lines of a step failure, kept short enough for one message.</summary>
    /// <param name="detail">The captured failure text.</param>
    /// <returns>The last three non-empty lines.</returns>
    private static string TailOf(string detail)
    {
        var lines = detail.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .TakeLast(3)
            .ToList();
        return string.Join(" ", lines);
    }

    /// <summary>Whether the finding reports a file the reader could not read, rather than a record the file holds.</summary>
    /// <param name="finding">The record-invalid finding.</param>
    /// <returns>True when the file does not parse.</returns>
    private static bool IsParseFailure(Finding finding) =>
        finding.Message.Contains("could not be read", StringComparison.Ordinal)
        || finding.Message.StartsWith("The glossary is not YAML", StringComparison.Ordinal);

    /// <summary>
    ///     Discovers the unauthorized suppressed pairs in the active sync scope for Lock 2:
    ///     every verified pair whose hand-written suppressor stands outside a sanctioned slot.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="moduleFilter">The module filter as passed on the command line, or null for every module.</param>
    /// <param name="kindFilter">The kind filter as passed on the command line, or null for every kind.</param>
    /// <returns>The unauthorized pairs in generated path order, and whether discovery failed.</returns>
    private static (List<SyncAudit.SuppressedPair> Unauthorized, bool DiscoveryFailed) UnauthorizedSuppressors(
        ProjectModel model, string? moduleFilter, string? kindFilter)
    {
        try
        {
            var report = SyncAudit.Build(
                model,
                new SyncPlan.SyncBuildOptions(FilterModule: moduleFilter, FilterKind: kindFilter),
                includeAccurateContents: false);
            var unauthorized = report.Suppressed
                .Where(pair => !SyncAudit.IsSanctionedSuppressor(pair, model))
                .OrderBy(pair => pair.GeneratedPath, StringComparer.Ordinal)
                .ToList();
            return (unauthorized, false);
        }
        catch (InvalidOperationException exception)
        {
            CliHost.Error.WriteLine($"error: Suppression discovery failed: {exception.Message}");
            return ([], true);
        }
    }

    /// <summary>Whether the model bridge file on disk differs from the rendered bridge, or is missing while the <c>.litespec</c> folder stands.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="bridgeFile">The rendered model bridge file.</param>
    /// <returns>True when the bridge is stale.</returns>
    private static bool IsBridgeStale(string root, SyncPlan.SyncedFile bridgeFile)
    {
        if (!Directory.Exists(Path.Combine(root, ".litespec")))
        {
            return false;
        }

        try
        {
            return !File.Exists(bridgeFile.AbsolutePath)
                || File.ReadAllText(bridgeFile.AbsolutePath) != bridgeFile.Content;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>
    ///     Activates the consumer <c>.githooks</c> folder during a write-mode sync when the
    ///     folder and a <c>.git</c> entry stand and <c>core.hooksPath</c> is unset: runs
    ///     <c>git config core.hooksPath .githooks</c> best-effort, never failing the sync
    ///     when <c>git</c> is unavailable.
    /// </summary>
    /// <param name="root">The consumer repository root.</param>
    private static void EnsureGitHooksActivated(string root)
    {
        if (!Directory.Exists(Path.Combine(root, ".githooks")))
        {
            return;
        }

        if (!Directory.Exists(Path.Combine(root, ".git")) && !File.Exists(Path.Combine(root, ".git")))
        {
            return;
        }

        try
        {
            var current = ProcessRunner.Capture(
                "git", ["config", "--get", "core.hooksPath"], root, TimeSpan.FromSeconds(15));

            if (current.Status == 0 && current.Stdout.Trim().Length > 0)
            {
                return;
            }

            ProcessRunner.Capture(
                "git", ["config", "core.hooksPath", ".githooks"], root, TimeSpan.FromSeconds(15));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Best-effort activation: a sync in a folder git cannot serve still
            // writes every file; the next sync retries.
        }
    }

    /// <summary>Reads changed module record folders from <c>git status --porcelain</c>.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <returns>The distinct changed module names under behavior/modules/, sorted ordinally.</returns>
    private static List<string> ChangedModulesInGit(string root)
    {
        var status = ProcessRunner.Capture("git", ["status", "--porcelain", "--untracked-files=all"], root, TimeSpan.FromSeconds(15));
        if (status.Status != 0)
        {
            return [];
        }

        var modules = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        const string marker = "/behavior/modules/";
        foreach (var rawLine in status.Stdout.Split('\n'))
        {
            if (rawLine.Length < 4)
            {
                continue;
            }

            var path = rawLine[3..].Trim().Trim('"').Replace('\\', '/');
            var arrow = path.IndexOf(" -> ", StringComparison.Ordinal);
            if (arrow >= 0)
            {
                path = path[(arrow + 4)..];
            }

            var idx = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                continue;
            }

            var rest = path[(idx + marker.Length)..];
            var slash = rest.IndexOf('/');
            if (slash > 0)
            {
                modules.Add(rest[..slash]);
            }
        }

        return [.. modules];
    }
}
