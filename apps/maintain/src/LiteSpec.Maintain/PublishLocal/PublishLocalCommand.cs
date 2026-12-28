using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using LiteSpec.CommandLine;
using LiteSpec.Standards;

namespace LiteSpec.Maintain.PublishLocal;

/// <summary>
///     The <c>litespec-maintain publish-local</c> command: builds the frontend reader bundle,
///     packs the checkout's CLI, analyzers, and npm packages at one dev version into a local
///     feed, moves a consumer onto that build, and restores its tool and its npm package,
///     or pins the consumer to a CI-published dev version instead of packing locally.
/// </summary>
/// <follows>litespec/core/release#run-one-litespec-build</follows>
static class PublishLocalCommand
{
    /// <summary>The command's usage text.</summary>
    public const string Usage = """
        Usage: litespec-maintain publish-local --consumer <path> [--consumer <path> ...] [--feed <dir>] [--from-ci <run>] [--fast] [--sync-reviewed] [--help]

        Hands the current checkout's CLI and analyzers to one or more consumers without waiting for
        NuGet: it builds the frontend reader bundle the tool embeds, then packs
        LiteSpec.Cli and LiteSpec.Analyzers at one dev version, the manifest
        release with a -dev.<yyyyMMddHHmmss> suffix in UTC, into the feed, points each
        consumer's nuget.config at its feed, moves the tool manifest and every central
        package file declaring a LiteSpec package to that version, and runs
        dotnet tool restore in each consumer. It also moves reviewedLiteSpecVersion in
        each consumer's .litespec/project.yaml to the release base version when the
        stated version names an older release base, or when --sync-reviewed is passed,
        and it never writes a dev version there. The CLI packs are the top-level tool
        package, the framework-dependent package, and the native package of the
        machine the command runs on, which is what the restore installs. It also packs
        @litespec/eslint-plugin with pnpm pack at the same dev
        version into <feed>/npm, rewrites every consumer package.json naming it or
        @litespec/ui-audit, and every pnpm-workspace.yaml overrides entry pinning either
        of them, to a file: tarball path relative
        to that package, and runs
        pnpm install --no-frozen-lockfile in each consumer that names it. Building the reader first
        keeps a stale bundle out of the tool package; a failed reader build stops
        the run before the first pack.

        --consumer repeats. One pack serves every consumer named: the command packs once
        into the first consumer's feed, or into the one feed --feed names, copies the
        packed packages to each additional consumer's own feed, pins every consumer to
        the one version, and restores the consumers together, in parallel when two or
        more are named. Naming the same consumer twice publishes to it once.

        When pnpm is not on the PATH and corepack is, the command runs pnpm through
        corepack instead. At the end of a run the command prints the elapsed
        milliseconds of each phase: fe-reader, nuget-pack, npm-pack, consumer-restore,
        and total.

        With --fast, the command still builds the frontend reader, then packs the
        analyzers, the top-level tool package
        pointing at the framework-dependent runtime only, and the framework-dependent
        tool package, skipping the native package of the machine. A fast run builds the
        analyzers and the CLI once without the build analyzers, packs every package from
        that one build, and packs the npm package beside the NuGet packages. A fast run
        still pins every consumer exactly as a full run does, and dotnet
        tool restore installs the framework-dependent package without needing a native
        package in the feed.

        With --from-ci <run>, the command builds and packs nothing: it pins every consumer to the
        manifest release with a -dev.<run> suffix, the build the dev-feed workflow
        published to GitHub Packages, leaving the feed and the NuGet config alone,
        and runs dotnet tool restore in each consumer. The reviewed version sync still
        applies. The restore needs the repository's GitHub Packages source, which the
        consumer's CI carries in a CI-only NuGet config.

          --consumer    The consumer folder holding .litespec/project.yaml. Repeatable:
                        name several folders, each with its own --consumer, to publish
                        to all of them with one pack. Required.
          --feed        The package feed folder. Defaults to .agents/local-feed under
                        the first consumer; a relative path resolves under the first
                        consumer. One --feed serves every consumer named. With no
                        --feed and several consumers, each additional consumer takes
                        its packed packages in its own .agents/local-feed. Cannot be
                        combined with --from-ci.
          --from-ci     The CI run number whose published build the consumers take,
                        instead of a locally packed one.
          --fast        Pack only the framework-dependent tool package and the
                        analyzers, skipping the native package of the machine.
                        Cannot be combined with --from-ci.
          --sync-reviewed
                        Move reviewedLiteSpecVersion in each consumer's
                        .litespec/project.yaml to the release base version even when
                        the stated version is not older. The base version is written,
                        never the dev version of the run.
          --help        Print this text and exit.

        Exit codes: 0 published, 1 a publish step failed, 2 usage error or unreadable input.
        """;

    /// <summary>The minutes one pack may run before the command stops it.</summary>
    const int PackTimeoutMinutes = 10;

    /// <summary>The minutes one npm pack may run before the command stops it.</summary>
    const int NpmPackTimeoutMinutes = 10;

    /// <summary>The minutes the tool restore may run before the command stops it.</summary>
    const int RestoreTimeoutMinutes = 5;

    /// <summary>The minutes the npm install may run before the command stops it.</summary>
    const int NpmInstallTimeoutMinutes = 5;

    /// <summary>The minutes the frontend reader build may run before the command stops it.</summary>
    const int ReaderBuildTimeoutMinutes = 10;

    /// <summary>Runs the command and returns its exit code.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code: 0 published, 1 a publish step failed, 2 usage error or unreadable input.</returns>
    public static int Run(string[] args)
    {
        var totalWatch = Stopwatch.StartNew();

        // --consumer repeats: one pack serves every consumer named, so the values come out here and the shared parser never sees a repeat.
        var (consumerOptions, remainingArgs, consumerError) = PublishLocal.ExtractConsumers(args);
        var parsed = CliArgs.Parse([.. remainingArgs], ["--fast", "--sync-reviewed"], ["--feed", "--from-ci"]);

        if (parsed.Error is not null)
        {
            Console.Error.WriteLine(parsed.Error);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        if (consumerError is not null)
        {
            Console.Error.WriteLine(consumerError);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        if (parsed.Help)
        {
            Console.WriteLine(Usage);
            return 0;
        }

        if (consumerOptions.Count == 0)
        {
            Console.Error.WriteLine("Missing --consumer; name the consumer folder holding .litespec/project.yaml.");
            Console.Error.WriteLine(Usage);
            return 2;
        }

        if (consumerOptions.Any(option => option.Length == 0))
        {
            Console.Error.WriteLine("Option --consumer needs a value.");
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var feedOption = parsed.Value("--feed");

        if (feedOption is not null && feedOption.Length == 0)
        {
            Console.Error.WriteLine("Option --feed needs a value.");
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var runOption = parsed.Value("--from-ci");

        if (runOption is not null && runOption.Length == 0)
        {
            Console.Error.WriteLine("Option --from-ci needs a value.");
            Console.Error.WriteLine(Usage);
            return 2;
        }

        if (runOption is not null && !PublishLocal.IsRunNumber(runOption))
        {
            Console.Error.WriteLine($"Option --from-ci needs a CI run number, not '{runOption}'.");
            Console.Error.WriteLine(Usage);
            return 2;
        }

        if (runOption is not null && feedOption is not null)
        {
            Console.Error.WriteLine("Options --feed and --from-ci cannot be combined: a CI build restores from GitHub Packages, not a local feed.");
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var fast = parsed.Has("--fast");
        var syncReviewed = parsed.Has("--sync-reviewed");

        if (fast && runOption is not null)
        {
            Console.Error.WriteLine("Options --fast and --from-ci cannot be combined: a CI build packs nothing, so there is nothing to skip.");
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var fromCi = runOption is not null;
        var consumers = new List<string>();
        var seenConsumers = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        foreach (var consumerOption in consumerOptions)
        {
            string consumer;

            try
            {
                consumer = Path.GetFullPath(consumerOption);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                Console.Error.WriteLine($"Invalid consumer '{consumerOption}'.");
                Console.Error.WriteLine(Usage);
                return 2;
            }

            if (!Directory.Exists(consumer))
            {
                Console.Error.WriteLine($"Consumer '{consumer}' does not exist.");
                Console.Error.WriteLine(Usage);
                return 2;
            }

            if (!File.Exists(Path.Combine(consumer, ".litespec", "project.yaml")))
            {
                Console.Error.WriteLine($"Consumer '{consumer}' holds no .litespec/project.yaml.");
                Console.Error.WriteLine(Usage);
                return 2;
            }

            // Naming the same consumer twice publishes to it once.
            if (seenConsumers.Add(consumer))
            {
                consumers.Add(consumer);
            }
        }

        // A CI build restores from GitHub Packages, so --from-ci names no feed. One explicit feed serves every consumer; with none, each consumer keeps its own default feed and the pack lands in the first one.
        string? sharedFeed = null;

        if (!fromCi && feedOption is not null)
        {
            try
            {
                sharedFeed = Path.GetFullPath(Path.IsPathRooted(feedOption) ? feedOption : Path.Combine(consumers[0], feedOption));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                Console.Error.WriteLine($"Invalid feed '{feedOption}'.");
                Console.Error.WriteLine(Usage);
                return 2;
            }
        }

        var feeds = consumers.Select(consumer => fromCi ? "" : sharedFeed ?? Path.Combine(consumer, ".agents", "local-feed")).ToList();
        var feed = feeds[0];

        string root;

        try
        {
            root = LiteSpecHome.RequireRoot();
        }
        catch (InvalidOperationException exception)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var cliProject = Path.Combine(root, "apps", "cli", "src", "LiteSpec.Cli", "LiteSpec.Cli.csproj");
        var analyzersProject = Path.Combine(root, "apps", "analyzers", "src", "LiteSpec.Analyzers", "LiteSpec.Analyzers.csproj");
        var codeFixesProject = Path.Combine(root, "apps", "analyzers", "src", "LiteSpec.Analyzers.CodeFixes", "LiteSpec.Analyzers.CodeFixes.csproj");
        var publishSolution = Path.Combine(root, "LiteSpec.Publish.slnf");

        if (!File.Exists(cliProject) || !File.Exists(analyzersProject))
        {
            Console.Error.WriteLine($"Root '{root}' holds no CLI and analyzers projects to pack.");
            Console.Error.WriteLine(Usage);
            return 2;
        }

        string baseVersion;

        try
        {
            baseVersion = LiteSpecHome.ReadManifest(root)["version"]?.GetValue<string>() ?? "";
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or LiteSpec.Model.JsonTextException)
        {
            Console.Error.WriteLine($"Cannot read the release version: {exception.Message}");
            return 2;
        }

        if (baseVersion.Length == 0)
        {
            Console.Error.WriteLine("The LiteSpec release holds no readable version.");
            return 2;
        }

        var version = fromCi
            ? PublishLocal.CiDevVersion(baseVersion, runOption!)
            : PublishLocal.DevVersion(baseVersion, DateTime.UtcNow);

        // Every consumer file is read and rewritten in memory before the first pack runs, including the
        // project file and every direct package reference, so a broken manifest or config fails fast
        // instead of after minutes of packing, and one invocation moves every pin file together.
        var plans = new List<ConsumerPlan>();

        for (var index = 0; index < consumers.Count; index++)
        {
            var consumer = consumers[index];
            var consumerFeed = feeds[index];
            var plan = new ConsumerPlan { Consumer = consumer, Feed = consumerFeed };
            string? toolsText;
            string? configText;
            string toolsNew;
            string configNew;
            bool toolsChanged;
            bool configChanged;

            try
            {
                toolsText = ReadIfExists(Path.Combine(consumer, ".config", "dotnet-tools.json"));
                (toolsNew, toolsChanged) = PublishLocal.SetToolVersion(toolsText, version);

                if (fromCi)
                {
                    configText = null;
                    configNew = "";
                    configChanged = false;
                }
                else
                {
                    configText = ReadIfExists(NuGetConfig(consumer));
                    (configNew, configChanged) = PublishLocal.EnsureFeedSource(configText, PublishLocal.FeedValueFor(consumerFeed, consumer));
                }
            }
            catch (InvalidOperationException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 2;
            }

            plan.ToolsText = toolsText;
            plan.ConfigText = configText;
            plan.ToolsNew = toolsNew;
            plan.ConfigNew = configNew;
            plan.ToolsChanged = toolsChanged;
            plan.ConfigChanged = configChanged;

            var projectFile = Path.Combine(consumer, ".litespec", "project.yaml");
            string projectText;

            try
            {
                projectText = File.ReadAllText(projectFile);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot read '{projectFile}': {exception.Message}");
                return 2;
            }

            var (projectNew, projectChanged) = PublishLocal.SetReviewedVersion(projectText, baseVersion, syncReviewed);
            plan.ProjectText = projectText;
            plan.ProjectNew = projectNew;
            plan.ProjectChanged = projectChanged;
            plan.ReviewedCurrent = PublishLocal.ReviewedVersionIn(projectText);

            foreach (var file in CentralFiles(consumer))
            {
                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"Cannot read '{file}': {exception.Message}");
                    return 2;
                }

                if (PublishLocal.LiteSpecPackageVersionIn(text) is null)
                {
                    continue;
                }

                var (updated, changed) = PublishLocal.SetLiteSpecPackageVersions(text, version);

                if (changed > 0)
                {
                    plan.CentralNew[file] = updated;
                }
                else
                {
                    plan.CentralCurrent.Add(file);
                }
            }

            // Direct LiteSpec package references are read in this same pass, so the write phase holds every new text.
            plan.DirectNew.AddRange(PublishLocal.PinLiteSpecReferences(consumer, version));

            // The npm tarball paths are known before the first pack runs, so a broken
            // package.json fails fast instead of after minutes of packing.
            if (!fromCi)
            {
                var npmFeed = PublishNpm.NpmFeedFor(consumerFeed);
                var tarballsByPackage = new Dictionary<string, string>(StringComparer.Ordinal);

                foreach (var package in PublishNpm.PackageNames)
                {
                    tarballsByPackage[package] = PublishNpm.TarballPath(npmFeed, package, version);
                }

                var packsUiAudit = PublishNpm.PackageNames.Contains(PublishLocal.UiAuditPackage, StringComparer.Ordinal);
                if (packsUiAudit)
                {
                    tarballsByPackage[PublishLocal.UiAuditPackage] = PublishNpm.TarballPath(npmFeed, PublishLocal.UiAuditPackage, version);
                }

                try
                {
                    foreach (var file in PublishNpm.NpmPackageFiles(consumer))
                    {
                        string text;

                        try
                        {
                            text = File.ReadAllText(file);
                        }
                        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                        {
                            Console.Error.WriteLine($"Cannot read '{file}': {exception.Message}");
                            return 2;
                        }

                        if (!PublishNpm.NamesNpmPackage(text) && !(packsUiAudit && PublishLocal.NamesUiAuditPackage(text)))
                        {
                            continue;
                        }

                        var packageDir = Path.GetDirectoryName(file)!;
                        var (npmUpdated, npmChanged) = PublishNpm.SetNpmReferences(text, packageDir, tarballsByPackage);

                        if (npmChanged)
                        {
                            plan.NpmNew[file] = npmUpdated;
                        }
                        else
                        {
                            plan.NpmCurrent.Add(file);
                        }
                    }

                    // A workspace overrides entry pins the same tarball from the consumer root, so it takes the new path too; a consumer with no workspace file or no such entry is left alone.
                    var workspaceFile = Path.Combine(consumer, PublishNpm.WorkspaceFile);
                    var workspaceText = ReadIfExists(workspaceFile);

                    if (workspaceText is not null)
                    {
                        var (workspaceUpdated, workspaceChanged) = PublishNpm.SetWorkspaceReferences(workspaceText, consumer, tarballsByPackage);
                        var uiAuditChanged = false;

                        if (packsUiAudit)
                        {
                            var (workspaceNext, changed) = PublishLocal.SetUiAuditWorkspaceReferences(
                                workspaceUpdated,
                                consumer,
                                tarballsByPackage[PublishLocal.UiAuditPackage]);
                            uiAuditChanged = changed;

                            if (uiAuditChanged)
                            {
                                workspaceUpdated = workspaceNext;
                            }
                        }

                        if (workspaceChanged || uiAuditChanged)
                        {
                            plan.NpmNew[workspaceFile] = workspaceUpdated;
                        }
                        else if (PublishNpm.NamesWorkspaceOverride(workspaceText) || (packsUiAudit && PublishLocal.NamesUiAuditWorkspaceOverride(workspaceText)))
                        {
                            plan.NpmCurrent.Add(workspaceFile);
                        }
                    }
                }
                catch (InvalidOperationException exception)
                {
                    Console.Error.WriteLine(exception.Message);
                    return 2;
                }
            }

            plans.Add(plan);
        }

        var pnpmLaunch = ResolvePnpm();
        long feReaderMs = 0;
        long nugetPackMs = 0;
        long npmPackMs = 0;
        long consumerRestoreMs = 0;
        var restoreWatch = new Stopwatch();

        void PrintTimings()
        {
            Console.WriteLine(PublishLocal.FormatTimings(feReaderMs, nugetPackMs, npmPackMs, consumerRestoreMs, totalWatch.ElapsedMilliseconds));
        }
        var packedNuget = new List<string>();
        var packedNpm = new List<string>();

        foreach (var plan in plans)
        {
            Console.WriteLine($"Consumer: {plan.Consumer}");
        }

        // A CI build is already packed and published; the command only pins the consumers to it.
        if (fromCi)
        {
            Console.WriteLine($"Version: {version}");
            Console.WriteLine($"Build: the dev-feed workflow run {runOption}.");
        }
        else
        {
            var shownFeeds = new HashSet<string>(StringComparer.Ordinal);

            foreach (var plan in plans)
            {
                if (shownFeeds.Add(plan.Feed))
                {
                    Console.WriteLine($"Feed: {plan.Feed}");
                }
            }

            Console.WriteLine($"Version: {version}");

            if (fast)
            {
                Console.WriteLine("Fast run: packs the framework-dependent tool and the analyzers, skipping the native package.");
            }
        }

        if (!fromCi)
        {
            try
            {
                Directory.CreateDirectory(feed);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot create the feed '{feed}': {exception.Message}");
                PrintTimings();
                return 1;
            }

            var packs = PublishLocal.Packs(fast, RuntimeInformation.RuntimeIdentifier);

            // The restore installs the native package of its own machine, so a full run holds this machine's build too.
            // Every pack restores at the dev version, and a runtime pack adds runtime assets, which rewrites the
            // committed lock files. Their bytes are held aside and written back after the packs, leaving the checkout
            // exactly as it was.
            var locks = SnapshotLockFiles(root);

            // The tool package embeds the reader bundle, so the reader builds from its sources before the CLI build copies
            // it and a stale bundle never reaches the feed; PackNuGet awaits the reader lane after the code fixes build and
            // before the CLI build, so the bundle build overlaps that build instead of running first on its own. The npm
            // lane stamps and packs different files beside the whole NuGet lane, and each lane keeps its own elapsed time.
            var readerWatch = Stopwatch.StartNew();
            long readerMs = 0;
            var readerTask = Task.Run(() =>
            {
                var failure = BuildReader(root, pnpmLaunch);
                readerMs = readerWatch.ElapsedMilliseconds;
                return failure;
            });
            var bookTask = Task.Run(() => BuildBook(root, pnpmLaunch));
            var npmWatch = Stopwatch.StartNew();
            long npmMs = 0;
            var npmTask = Task.Run(() =>
            {
                var failure = PackNpmLane(root, feed, version, pnpmLaunch);
                npmMs = npmWatch.ElapsedMilliseconds;
                return failure;
            });
            var nugetWatch = Stopwatch.StartNew();
            string? packFailure;

            try
            {
                packFailure = PackNuGet(root, packs, version, feed, cliProject, analyzersProject, codeFixesProject, publishSolution, fast, readerTask, bookTask);
            }
            finally
            {
                RestoreLockFiles(locks);
            }

            nugetPackMs = nugetWatch.ElapsedMilliseconds;

            // An early PackNuGet failure returns before its reader await, so the reader lane is observed here either way;
            // the npm lane is always awaited, so its stamped package files are given back before the run ends.
            _ = readerTask.GetAwaiter().GetResult();
            _ = bookTask.GetAwaiter().GetResult();
            feReaderMs = readerMs;
            var npmFailure = npmTask.GetAwaiter().GetResult();
            npmPackMs = npmMs;

            if (packFailure is not null)
            {
                Console.Error.WriteLine(packFailure);
                PrintTimings();
                return 1;
            }

            if (npmFailure is not null)
            {
                Console.Error.WriteLine(npmFailure);
                PrintTimings();
                return 1;
            }
            // The packed names carry this run's version, so a repack over a feed holding the same version still copies to the other consumers.
            packedNuget = FeedPackages(feed).Where(name => name.Contains(version, StringComparison.Ordinal)).OrderBy(name => name, StringComparer.Ordinal).ToList();

            foreach (var package in packedNuget)
            {
                Console.WriteLine($"Packed {package}.");
            }

            // A fast run still packs the npm package at the same dev version; its lane already ran beside the NuGet lane above.
            var npmFeedDir = PublishNpm.NpmFeedFor(feed);
            packedNpm = NpmPackages(npmFeedDir).Where(name => name.Contains(version, StringComparison.Ordinal)).OrderBy(name => name, StringComparer.Ordinal).ToList();

            foreach (var package in packedNpm)
            {
                Console.WriteLine($"Packed {package}.");
            }

            // One pack serves every consumer: copy this run's packages into each additional consumer's own feed, so its restore finds them there.
            foreach (var plan in plans)
            {
                if (string.Equals(plan.Feed, feed, StringComparison.Ordinal))
                {
                    continue;
                }

                try
                {
                    var copied = PublishLocal.CopyFeedPackages(feed, plan.Feed, packedNuget, packedNpm);

                    if (copied.Count > 0)
                    {
                        Console.WriteLine($"Copied {copied.Count} packed package(s) to the feed for {plan.Consumer}.");
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    Console.Error.WriteLine($"Cannot copy the packed packages to the feed '{plan.Feed}': {exception.Message}");
                    PrintTimings();
                    return 1;
                }
            }
        }

        restoreWatch.Start();

        foreach (var plan in plans)
        {
            var consumer = plan.Consumer;

            // A CI build restores from GitHub Packages, so --from-ci leaves the NuGet config alone.
            if (!fromCi && !WriteIfChanged(consumer, NuGetConfig(consumer), plan.ConfigText, plan.ConfigNew, plan.ConfigChanged, "the feed source", out var configError))
            {
                Console.Error.WriteLine(configError);
                PrintTimings();
                return 1;
            }

            if (!WriteIfChanged(
                consumer,
                Path.Combine(consumer, ".config", "dotnet-tools.json"),
                plan.ToolsText, plan.ToolsNew, plan.ToolsChanged, "the tool manifest", out var toolsError))
            {
                Console.Error.WriteLine(toolsError);
                PrintTimings();
                return 1;
            }

            foreach (var (file, updated) in plan.CentralNew.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                try
                {
                    File.WriteAllText(file, updated);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"Cannot write '{file}': {exception.Message}");
                    PrintTimings();
                    return 1;
                }

                Console.WriteLine($"Set LiteSpec packages {version} in {Relative(consumer, file)}.");
            }

            foreach (var file in plan.CentralCurrent.OrderBy(path => path, StringComparer.Ordinal))
            {
                Console.WriteLine($"{Relative(consumer, file)} already states LiteSpec packages {version}.");
            }

            if (plan.CentralNew.Count == 0 && plan.CentralCurrent.Count == 0)
            {
                Console.WriteLine("No Directory.Packages.props under the consumer declares a LiteSpec package; left alone.");
            }

            foreach (var (file, updated, changed) in plan.DirectNew)
            {
                if (changed == 0 || plan.CentralNew.ContainsKey(file))
                {
                    continue;
                }

                try
                {
                    File.WriteAllText(file, updated);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"Cannot write '{file}': {exception.Message}");
                    PrintTimings();
                    return 1;
                }

                Console.WriteLine($"Set LiteSpec packages {version} in {Relative(consumer, file)}.");
            }

            foreach (var (file, pinned) in DirectAnalyzerPins(consumer, version))
            {
                Console.WriteLine($"{Relative(consumer, file)} still references LiteSpec.Analyzers {pinned}; move it to {version}.");
            }

            if (!fromCi)
            {
                foreach (var (file, updated) in plan.NpmNew.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                {
                    try
                    {
                        File.WriteAllText(file, updated);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        Console.Error.WriteLine($"Cannot write '{file}': {exception.Message}");
                        PrintTimings();
                        return 1;
                    }

                    Console.WriteLine($"Set LiteSpec npm packages {version} in {Relative(consumer, file)}.");
                }

                foreach (var file in plan.NpmCurrent.OrderBy(path => path, StringComparer.Ordinal))
                {
                    Console.WriteLine($"{Relative(consumer, file)} already states LiteSpec npm packages {version}.");
                }

                if (plan.NpmNew.Count == 0 && plan.NpmCurrent.Count == 0)
                {
                    Console.WriteLine("No package.json under the consumer names a LiteSpec npm package; left alone.");
                }
            }

            if (plan.ReviewedCurrent is null)
            {
                Console.WriteLine("No reviewedLiteSpecVersion in .litespec/project.yaml; left alone.");
            }
            else if (!WriteIfChanged(
                         consumer,
                         Path.Combine(consumer, ".litespec", "project.yaml"),
                         plan.ProjectText, plan.ProjectNew, plan.ProjectChanged, "reviewedLiteSpecVersion", out var projectError))
            {
                Console.Error.WriteLine(projectError);
                PrintTimings();
                return 1;
            }

            if (fromCi)
            {
                Console.WriteLine($"The consumer restores {version} from GitHub Packages: its CI carries the feed source in a CI-only NuGet config, as docs/maintain/publish-local.md describes.");
            }
        }

        // One consumer restores alone, as a single-consumer run always has. Two or more restore together, so the restores overlap instead of waiting one after another.
        List<string> restoreErrors;

        if (plans.Count == 1)
        {
            restoreErrors = RestoreConsumer(plans[0], version, fromCi, pnpmLaunch);
        }
        else
        {
            var tasks = plans.Select(plan => Task.Run(() => RestoreConsumer(plan, version, fromCi, pnpmLaunch))).ToArray();
            Task.WhenAll(tasks).GetAwaiter().GetResult();
            restoreErrors = tasks.SelectMany(task => task.Result).ToList();
        }

        consumerRestoreMs = restoreWatch.ElapsedMilliseconds;

        if (restoreErrors.Count > 0)
        {
            foreach (var error in restoreErrors)
            {
                Console.Error.WriteLine(error);
            }

            PrintTimings();
            return 1;
        }

        PrintTimings();
        return 0;
    }

    /// <summary>The consumer's NuGet config: the existing spelling, or the lowercase name when neither exists.</summary>
    /// <param name="consumer">The absolute consumer folder.</param>
    /// <returns>The absolute config path.</returns>
    static string NuGetConfig(string consumer)
    {
        var lower = Path.Combine(consumer, "nuget.config");

        if (File.Exists(lower))
        {
            return lower;
        }

        var upper = Path.Combine(consumer, "NuGet.config");

        return File.Exists(upper) ? upper : lower;
    }

    /// <summary>Reads a file, or null when it is absent.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <returns>The file text, or null when the file does not exist.</returns>
    static string? ReadIfExists(string file)
    {
        try
        {
            return File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"Cannot read '{file}': {exception.Message}", exception);
        }
    }

    /// <summary>Every central package file under the consumer.</summary>
    /// <param name="consumer">The absolute consumer folder.</param>
    /// <returns>The absolute paths of the files found; folders that cannot be read are skipped.</returns>
    static List<string> CentralFiles(string consumer)
    {
        return SourceTree.Files(consumer, static name => name.Equals("Directory.Packages.props", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Every project under the consumer that references the analyzers directly at another version.</summary>
    /// <param name="consumer">The absolute consumer folder.</param>
    /// <param name="version">The dev version the command publishes.</param>
    /// <returns>The project path with its pinned version, in path order.</returns>
    static List<(string File, string Pinned)> DirectAnalyzerPins(string consumer, string version)
    {
        var pins = new List<(string File, string Pinned)>();

        foreach (var project in SourceTree.Files(consumer, static name => name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)))
        {
            string text;

            try
            {
                text = File.ReadAllText(project);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (PublishLocal.AnalyzerVersionIn(text) is { } pinned && pinned != version)
            {
                pins.Add((project, pinned));
            }
        }

        return pins;
    }

    /// <summary>Reads the bytes of every package lock file under the root, so the native pack can give them back.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <returns>Each lock file with the bytes it held; a file that cannot be read is left out.</returns>
    static List<(string File, byte[] Bytes)> SnapshotLockFiles(string root)
    {
        var snapshot = new List<(string File, byte[] Bytes)>();

        foreach (var file in LockFiles(root))
        {
            try
            {
                snapshot.Add((file, File.ReadAllBytes(file)));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot read the lock file '{file}': {exception.Message}");
            }
        }

        return snapshot;
    }

    /// <summary>Writes the held lock file bytes back.</summary>
    /// <param name="snapshot">The snapshot the native pack ran with.</param>
    static void RestoreLockFiles(List<(string File, byte[] Bytes)> snapshot)
    {
        foreach (var (file, bytes) in snapshot)
        {
            try
            {
                File.WriteAllBytes(file, bytes);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot restore the lock file '{file}': {exception.Message}");
            }
        }
    }

    /// <summary>Every package lock file under the root.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <returns>The absolute paths of the files found; folders that cannot be read are skipped.</returns>
    static List<string> LockFiles(string root)
    {
        return SourceTree.Files(root, static name => name.Equals("packages.lock.json", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Packs every NuGet package of the run into the feed.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <param name="packs">The packs a run performs, in run order.</param>
    /// <param name="version">The dev version to pack.</param>
    /// <param name="feed">The absolute feed folder.</param>
    /// <param name="cliProject">The absolute CLI project path.</param>
    /// <param name="analyzersProject">The absolute analyzers project path.</param>
    /// <param name="codeFixesProject">The absolute code fixes project path.</param>
    /// <param name="publishSolution">The absolute publish solution filter path holding the analyzers and code fixes projects; the code fixes project stands in when the file is absent.</param>
    /// <param name="fast">True for a fast run, which builds once without the build analyzers and then packs without building or restoring again.</param>
    /// <param name="readerTask">The frontend reader build running beside this lane; it is awaited before the CLI build copies its bundle.</param>
    /// <param name="bookTask">The book client build running beside this lane; it is awaited before the CLI build embeds its bundle.</param>
    /// <returns>The failure message, or null when every pack succeeded.</returns>
    static string? PackNuGet(
        string root,
        IReadOnlyList<PublishPack> packs,
        string version,
        string feed,
        string cliProject,
        string analyzersProject,
        string codeFixesProject,
        string publishSolution,
        bool fast,
        Task<string?> readerTask,
        Task<string?> bookTask)
    {
        // A fast run is the local dev-loop flag: its builds skip the build analyzers, which report style findings the
        // package contents do not carry, while a full run keeps every analyzer at Release quality.
        string[] fastBuild = fast ? ["-p:RunAnalyzersDuringBuild=false"] : [];

        // The code fixes build builds the analyzers graph once, so the analyzers pack below only gathers its outputs while the CLI packs run beside it.
        // A fast run builds that graph through the publish solution, which holds the analyzers and code fixes projects and restores them in one pass.
        var analyzersTarget = fast && File.Exists(publishSolution) ? publishSolution : codeFixesProject;

        if (Build(root, analyzersTarget, version, fastBuild) is { } buildFailure)
        {
            return buildFailure;
        }

        // The CLI build copies the frontend reader bundle, so the reader lane finishes here, after building beside the
        // code fixes build above and before any CLI restore, build or pack: a stale bundle never reaches the feed.
        if (readerTask.GetAwaiter().GetResult() is { } readerFailure)
        {
            return readerFailure;
        }

        // The CLI build embeds the book client bundle, so the book lane finishes here too.
        if (bookTask.GetAwaiter().GetResult() is { } bookFailure)
        {
            return bookFailure;
        }

        if (fast)
        {
            // One CLI build for the any runtime compiles the CLI once; the framework-dependent pack below gathers its
            // publish output from that build without building or restoring again, exactly as the top-level pack gathers
            // the restored assets.
            if (Build(root, cliProject, version, ["--runtime", "any", "-p:PublishAot=false", "-p:RunAnalyzersDuringBuild=false"]) is { } cliBuildFailure)
            {
                return cliBuildFailure;
            }
        }
        else
        {
            // The top-level CLI pack packs from the restored assets without building, so the CLI restore runs here, before the packs.
            if (Restore(root, cliProject, version) is { } restoreFailure)
            {
                return restoreFailure;
            }
        }

        var analyzers = packs.FirstOrDefault(pack => pack.Project == PublishPackProject.Analyzers);

        // The analyzers pack builds the code fixes beside itself through a nested build, and a NoBuild property would
        // flow into that nested build and fail it, so a fast pack turns NoBuild back off and lets both builds find the
        // outputs of the one build above already current.
        IReadOnlyList<string> analyzersExtra = analyzers is null ? [] : fast ? [.. analyzers.Extra, "-p:NoBuild=false"] : analyzers.Extra;
        Task<string?>? analyzersTask = analyzers is null
            ? null
            : Task.Run(() => Pack(root, analyzersProject, version, feed, analyzersExtra, noBuild: fast, noRestore: true));
        string? cliFailure = null;

        // The CLI packs share the one CLI project, so they stay in order on this lane; the top-level pack among them packs without building or restoring, and a fast run packs every CLI package that way from the one build above.
        foreach (var pack in packs.Where(pack => pack.Project == PublishPackProject.Cli))
        {
            var packsWithoutBuild = IsTopLevelPack(pack) || fast;
            cliFailure = Pack(root, cliProject, version, feed, pack.Extra, noBuild: packsWithoutBuild, noRestore: packsWithoutBuild);

            if (cliFailure is not null)
            {
                break;
            }
        }

        return cliFailure ?? analyzersTask?.GetAwaiter().GetResult();
    }

    /// <summary>Whether a pack is the top-level tool package, which packs from the restored assets alone.</summary>
    /// <param name="pack">The pack to test.</param>
    /// <returns>True when the pack carries the top-level tool flag.</returns>
    static bool IsTopLevelPack(PublishPack pack) => pack.Extra.Contains("-p:TopLevelToolPackage=true");

    /// <summary>Builds one project in Release at the dev version.</summary>
    /// <param name="root">The LiteSpec repository root the command builds from.</param>
    /// <param name="project">The absolute project path.</param>
    /// <param name="version">The dev version the build carries.</param>
    /// <param name="extra">The extra build settings, such as skipping the build analyzers on a fast run.</param>
    /// <returns>The failure message, or null when the build succeeded.</returns>
    static string? Build(string root, string project, string version, IReadOnlyList<string>? extra = null)
    {
        var args = new List<string> { "build", project, "--configuration", "Release", "-p:Version=" + version };

        if (extra is not null)
        {
            args.AddRange(extra);
        }

        var built = Run("dotnet", args, root, TimeSpan.FromMinutes(PackTimeoutMinutes));

        if (built.TimedOut)
        {
            return $"dotnet build {Path.GetFileName(project)} did not finish in {PackTimeoutMinutes} minutes.";
        }

        if (built.Status != 0)
        {
            return $"dotnet build {Path.GetFileName(project)} failed:{LastLine(built)}";
        }

        return null;
    }

    /// <summary>Restores one project at the dev version.</summary>
    /// <param name="root">The LiteSpec repository root the command restores from.</param>
    /// <param name="project">The absolute project path.</param>
    /// <param name="version">The dev version the restore carries.</param>
    /// <returns>The failure message, or null when the restore succeeded.</returns>
    static string? Restore(string root, string project, string version)
    {
        var restored = Run("dotnet", ["restore", project, "-p:Version=" + version], root, TimeSpan.FromMinutes(PackTimeoutMinutes));

        if (restored.TimedOut)
        {
            return $"dotnet restore {Path.GetFileName(project)} did not finish in {PackTimeoutMinutes} minutes.";
        }

        if (restored.Status != 0)
        {
            return $"dotnet restore {Path.GetFileName(project)} failed:{LastLine(restored)}";
        }

        return null;
    }

    /// <summary>Packs one project into the feed at the dev version.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <param name="project">The absolute project path.</param>
    /// <param name="version">The dev version to pack.</param>
    /// <param name="feed">The absolute feed folder.</param>
    /// <param name="extra">The extra pack settings, such as the top-level tool flag.</param>
    /// <param name="noBuild">Whether the pack skips the build and packs the outputs already built.</param>
    /// <param name="noRestore">Whether the pack skips the restore and uses the assets already restored.</param>
    /// <returns>The failure message, or null when the pack succeeded.</returns>
    static string? Pack(string root, string project, string version, string feed, IReadOnlyList<string> extra, bool noBuild = false, bool noRestore = false)
    {
        var args = new List<string> { "pack", project, "--configuration", "Release", "-p:Version=" + version, "--output", feed };

        if (noBuild)
        {
            args.Add("--no-build");
        }

        if (noRestore)
        {
            args.Add("--no-restore");
        }

        args.AddRange(extra);
        var packed = Run("dotnet", args, root, TimeSpan.FromMinutes(PackTimeoutMinutes));

        if (packed.TimedOut)
        {
            return $"dotnet pack {Path.GetFileName(project)} did not finish in {PackTimeoutMinutes} minutes.";
        }

        if (packed.Status != 0)
        {
            return $"dotnet pack {Path.GetFileName(project)} failed:{LastLine(packed)}";
        }

        return null;
    }

    /// <summary>Builds the frontend reader bundle the tool package embeds, from its sources.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <param name="pnpmLaunch">The launch that runs pnpm for the build.</param>
    /// <returns>The failure message, or null when the build succeeded.</returns>
    static string? BuildReader(string root, PnpmLaunch pnpmLaunch)
    {
        var folder = Path.Combine(root, "apps", "cli", "fe-reader");
        Console.WriteLine("Building the frontend reader...");
        var built = RunPnpm(pnpmLaunch, ["build"], folder, TimeSpan.FromMinutes(ReaderBuildTimeoutMinutes));

        if (built.TimedOut)
        {
            return $"pnpm build in '{folder}' did not finish in {ReaderBuildTimeoutMinutes} minutes.";
        }

        if (built.Status != 0)
        {
            return $"The frontend reader build failed:{LastLine(built)}";
        }

        Console.WriteLine("Built the frontend reader.");
        return null;
    }

    /// <summary>Builds the book client bundle the tool package embeds, from its sources.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <param name="pnpmLaunch">The launch that runs pnpm for the build.</param>
    /// <returns>The failure message, or null when the build succeeded.</returns>
    internal static string? BuildBook(string root, PnpmLaunch pnpmLaunch)
    {
        var folder = Path.Combine(root, "apps", "cli", "book");
        if (!Directory.Exists(folder))
        {
            return null;
        }

        Console.WriteLine("Building the book client...");
        var built = RunPnpm(pnpmLaunch, ["build"], folder, TimeSpan.FromMinutes(ReaderBuildTimeoutMinutes));

        if (built.TimedOut)
        {
            return $"pnpm build in '{folder}' did not finish in {ReaderBuildTimeoutMinutes} minutes.";
        }

        if (built.Status != 0)
        {
            return $"The book client build failed:{LastLine(built)}";
        }

        Console.WriteLine("Built the book client.");
        return null;
    }

    /// <summary>Packs one npm package into the npm feed at the stamped dev version.</summary>
    /// <param name="packageDir">The absolute npm package folder.</param>
    /// <param name="npmFeed">The absolute npm feed folder.</param>
    /// <param name="pnpmLaunch">The launch that runs pnpm for the pack.</param>
    /// <returns>The failure message, or null when the pack succeeded.</returns>
    static string? PackNpm(string packageDir, string npmFeed, PnpmLaunch pnpmLaunch)
    {
        var packed = RunPnpm(pnpmLaunch, ["pack", "--pack-destination", npmFeed], packageDir, TimeSpan.FromMinutes(NpmPackTimeoutMinutes));

        if (packed.TimedOut)
        {
            return $"pnpm pack {Path.GetFileName(packageDir)} did not finish in {NpmPackTimeoutMinutes} minutes.";
        }

        if (packed.Status != 0)
        {
            return $"pnpm pack {Path.GetFileName(packageDir)} failed:{LastLine(packed)}";
        }

        return null;
    }

    /// <summary>Packs every npm package of the run into the npm feed at the stamped dev version, giving each package file its held bytes back afterwards.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <param name="feed">The absolute feed folder holding the npm feed.</param>
    /// <param name="version">The dev version each package stamps.</param>
    /// <param name="pnpmLaunch">The launch that runs pnpm for the packs.</param>
    /// <returns>The failure message, or null when every pack succeeded.</returns>
    static string? PackNpmLane(string root, string feed, string version, PnpmLaunch pnpmLaunch)
    {
        var npmFeedDir = PublishNpm.NpmFeedFor(feed);

        try
        {
            Directory.CreateDirectory(npmFeedDir);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"Cannot create the npm feed '{npmFeedDir}': {exception.Message}";
        }

        var npmSnapshots = SnapshotNpmPackageFiles(root);

        try
        {
            foreach (var package in PublishNpm.PackageNames)
            {
                var packageDir = PublishNpm.PackageDirectory(root, package);
                var packageFile = Path.Combine(packageDir, "package.json");
                string packageText;

                try
                {
                    packageText = File.ReadAllText(packageFile);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    return $"Cannot read '{packageFile}': {exception.Message}";
                }

                string stamped;

                try
                {
                    (stamped, _) = PublishNpm.SetPackageVersion(packageText, version);
                }
                catch (InvalidOperationException exception)
                {
                    return exception.Message;
                }

                try
                {
                    File.WriteAllText(packageFile, stamped);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    return $"Cannot write '{packageFile}': {exception.Message}";
                }

                if (PackNpm(packageDir, npmFeedDir, pnpmLaunch) is { } npmFailure)
                {
                    return npmFailure;
                }
            }
        }
        finally
        {
            RestoreNpmPackageFiles(npmSnapshots);
        }

        return null;
    }

    /// <summary>The tarball file names the npm feed holds.</summary>
    /// <param name="npmFeed">The absolute npm feed folder.</param>
    /// <returns>The file names of the tarballs in the feed.</returns>
    static HashSet<string> NpmPackages(string npmFeed)
    {
        try
        {
            return Directory.GetFiles(npmFeed, "*.tgz").Select(Path.GetFileName).OfType<string>().ToHashSet(StringComparer.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Reads the bytes of every npm package.json under the root, so the pack can give them back.</summary>
    /// <param name="root">The LiteSpec repository root the command packs from.</param>
    /// <returns>Each package.json with the bytes it held; a file that cannot be read is left out.</returns>
    static List<(string File, byte[] Bytes)> SnapshotNpmPackageFiles(string root)
    {
        var snapshot = new List<(string File, byte[] Bytes)>();

        foreach (var package in PublishNpm.PackageNames)
        {
            var file = Path.Combine(PublishNpm.PackageDirectory(root, package), "package.json");

            try
            {
                snapshot.Add((file, File.ReadAllBytes(file)));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot read the package file '{file}': {exception.Message}");
            }
        }

        return snapshot;
    }

    /// <summary>Writes the held package.json bytes back.</summary>
    /// <param name="snapshot">The snapshot the npm pack ran with.</param>
    static void RestoreNpmPackageFiles(List<(string File, byte[] Bytes)> snapshot)
    {
        foreach (var (file, bytes) in snapshot)
        {
            try
            {
                File.WriteAllBytes(file, bytes);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot restore the package file '{file}': {exception.Message}");
            }
        }
    }

    /// <summary>The package file names the feed holds.</summary>
    /// <param name="feed">The absolute feed folder.</param>
    /// <returns>The file names of the packages in the feed.</returns>
    static HashSet<string> FeedPackages(string feed)
    {
        try
        {
            return Directory.GetFiles(feed, "*.nupkg").Select(Path.GetFileName).OfType<string>().ToHashSet(StringComparer.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Writes a consumer file when its new text differs, creating its folder, and prints what changed.</summary>
    /// <param name="consumer">The absolute consumer folder.</param>
    /// <param name="file">The absolute file path.</param>
    /// <param name="oldText">The text the file held, or null when it was absent.</param>
    /// <param name="newText">The text the file takes.</param>
    /// <param name="changed">Whether the new text differs.</param>
    /// <param name="what">What the file holds: the feed source or the tool manifest.</param>
    /// <param name="error">The failure message when the write fails.</param>
    /// <returns>True when the file was written or already current; false when the write failed.</returns>
    static bool WriteIfChanged(string consumer, string file, string? oldText, string newText, bool changed, string what, out string error)
    {
        error = "";
        var display = Relative(consumer, file);

        if (!changed)
        {
            Console.WriteLine($"{display} is already current.");
            return true;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, newText);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = $"Cannot write '{file}': {exception.Message}";
            return false;
        }

        Console.WriteLine(oldText is null ? $"Created {display} with {what}." : $"Updated {what} in {display}.");

        return true;
    }

    /// <summary>The path of a consumer file relative to the consumer, with forward-slash segments.</summary>
    /// <param name="consumer">The absolute consumer folder.</param>
    /// <param name="file">The absolute file path.</param>
    /// <returns>The relative path, or the absolute path when it sits outside the consumer.</returns>
    static string Relative(string consumer, string file)
    {
        var relative = Path.GetRelativePath(consumer, file);

        return Path.IsPathRooted(relative) ? file : relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    /// <summary>The last informative line a failed program wrote, for the failure message.</summary>
    /// <param name="run">The captured run.</param>
    /// <returns>The last non-empty error or output line, or the exit status when the program wrote nothing.</returns>
    static string LastLine(RunResult run)
    {
        var detail = run.Stderr.Split('\n').Select(line => line.Trim()).LastOrDefault(line => line.Length > 0)
            ?? run.Stdout.Split('\n').Select(line => line.Trim()).LastOrDefault(line => line.Length > 0);

        return detail is null ? $" the program exited {run.Status}." : $" {detail}";
    }

    /// <summary>
    ///     Finds the file that starts a program named without an extension. On Windows a package
    ///     manager such as pnpm installs only a <c>.cmd</c> shim, which starting the bare name
    ///     without a shell does not find, so the PATH is searched with each PATHEXT extension.
    /// </summary>
    /// <param name="file">The program name or full path.</param>
    /// <returns>The first matching file on the PATH on Windows, or the name unchanged.</returns>
    static string ProgramOnPath(string file)
    {
        if (!OperatingSystem.IsWindows() || Path.HasExtension(file) || Path.IsPathRooted(file))
        {
            return file;
        }

        var extensions = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD")
            .Split(';', StringSplitOptions.RemoveEmptyEntries);
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        foreach (var folder in folders)
        {
            foreach (var extension in extensions)
            {
                var candidate = Path.Combine(folder.Trim('"'), file + extension.ToLowerInvariant());

                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return file;
    }

    /// <summary>Runs a program without a shell and captures what it writes.</summary>
    /// <param name="file">The program to start, found on the PATH when it is not a full path.</param>
    /// <param name="args">The arguments, passed one by one without a shell.</param>
    /// <param name="workdir">The folder the program runs in.</param>
    /// <param name="timeout">The longest time the program may run.</param>
    /// <returns>The exit status with the captured output and error text. A timeout and a missing program report status 1.</returns>
    static RunResult Run(string file, IReadOnlyList<string> args, string workdir, TimeSpan timeout)
    {
        var start = new ProcessStartInfo(ProgramOnPath(file))
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workdir,
        };

        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        try
        {
            using var process = Process.Start(start)!;
            var output = new StringBuilder();
            var stdout = Task.Run(() =>
            {
                int read;
                var buffer = new char[4096];

                while ((read = process.StandardOutput.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Append(buffer, 0, read);
                }
            });
            var stderr = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(timeout) || !stdout.Wait(timeout))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // The process exited between the wait and the kill.
                }

                return new RunResult(1, output.ToString(), "", TimedOut: true);
            }

            return new RunResult(process.ExitCode, output.ToString(), stderr.GetAwaiter().GetResult());
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return new RunResult(1, "", $"{file} is not available: {exception.Message}");
        }
    }

    /// <summary>The launch that runs pnpm on this machine: pnpm itself, or corepack running pnpm when pnpm is not on the PATH.</summary>
    /// <returns>The program and the arguments that stand before the pnpm arguments.</returns>
    static PnpmLaunch ResolvePnpm()
    {
        var folders = PublishLocal.PathFolders(Environment.GetEnvironmentVariable("PATH"));

        return PublishLocal.PnpmLaunch(
            PublishLocal.IsOnPath("pnpm", folders),
            PublishLocal.IsOnPath("corepack", folders));
    }

    /// <summary>Runs pnpm through its launch, corepack standing in when pnpm is not on the PATH.</summary>
    /// <param name="launch">The pnpm launch: the program and the arguments before the pnpm arguments.</param>
    /// <param name="args">The pnpm arguments.</param>
    /// <param name="workdir">The folder pnpm runs in.</param>
    /// <param name="timeout">The longest time pnpm may run.</param>
    /// <returns>The exit status with the captured output and error text.</returns>
    static RunResult RunPnpm(PnpmLaunch launch, IReadOnlyList<string> args, string workdir, TimeSpan timeout)
    {
        var all = new List<string>(launch.Prefix);
        all.AddRange(args);

        return Run(launch.File, all, workdir, timeout);
    }

    /// <summary>Restores one consumer: its tool from the feed, then its LiteSpec npm packages when it names them.</summary>
    /// <param name="plan">Everything the pin phase read and rewrote for the consumer.</param>
    /// <param name="version">The dev version the consumer restores.</param>
    /// <param name="fromCi">Whether the consumer restores a CI build from GitHub Packages.</param>
    /// <param name="pnpmLaunch">The launch that runs pnpm for the npm install.</param>
    /// <returns>The failure messages to print, empty when the consumer restored.</returns>
    static List<string> RestoreConsumer(ConsumerPlan plan, string version, bool fromCi, PnpmLaunch pnpmLaunch)
    {
        var errors = new List<string>();
        var restore = Run("dotnet", ["tool", "restore"], plan.Consumer, TimeSpan.FromMinutes(RestoreTimeoutMinutes));

        if (restore.TimedOut)
        {
            errors.Add($"dotnet tool restore did not finish in {RestoreTimeoutMinutes} minutes.");
            return errors;
        }

        if (restore.Status != 0)
        {
            errors.Add($"dotnet tool restore failed in '{plan.Consumer}':{LastLine(restore)}");

            if (fromCi)
            {
                errors.Add("A CI build restores from GitHub Packages: the machine needs that source in its NuGet config.");
            }

            return errors;
        }

        Console.WriteLine($"Restored LiteSpec.Cli {version} in the consumer.");

        if (!fromCi && (plan.NpmNew.Count > 0 || plan.NpmCurrent.Count > 0))
        {
            var install = RunPnpm(pnpmLaunch, ["install", "--no-frozen-lockfile"], plan.Consumer, TimeSpan.FromMinutes(NpmInstallTimeoutMinutes));

            if (install.TimedOut)
            {
                errors.Add($"pnpm install did not finish in {NpmInstallTimeoutMinutes} minutes.");
                return errors;
            }

            if (install.Status != 0)
            {
                errors.Add($"pnpm install failed in '{plan.Consumer}':{LastLine(install)}");
                return errors;
            }

            Console.WriteLine($"Installed LiteSpec npm packages {version} in the consumer.");

            var clearedCaches = PublishNpm.ClearEslintCaches(plan.Consumer, plan.NpmNew.Keys.Concat(plan.NpmCurrent));

            if (clearedCaches.Count > 0)
            {
                Console.WriteLine($"Cleared {clearedCaches.Count} stale .eslintcache file(s) in the consumer.");
            }
        }

        return errors;
    }

    /// <summary>Everything one consumer needs from the read phase to the restore: its feed, its held file texts, and its rewrites.</summary>
    sealed class ConsumerPlan
    {
        /// <summary>Gets or sets the absolute consumer folder.</summary>
        public string Consumer { get; set; } = "";

        /// <summary>Gets or sets the absolute feed folder the consumer restores from; empty for a CI build.</summary>
        public string Feed { get; set; } = "";

        /// <summary>Gets or sets the tool manifest text the consumer held, or null when it held none.</summary>
        public string? ToolsText { get; set; }

        /// <summary>Gets or sets the NuGet config text the consumer held, or null when it held none.</summary>
        public string? ConfigText { get; set; }

        /// <summary>Gets or sets the tool manifest text at the published version.</summary>
        public string ToolsNew { get; set; } = "";

        /// <summary>Gets or sets the NuGet config text naming the feed.</summary>
        public string ConfigNew { get; set; } = "";

        /// <summary>Gets or sets a value indicating whether the tool manifest changes.</summary>
        public bool ToolsChanged { get; set; }

        /// <summary>Gets or sets a value indicating whether the NuGet config changes.</summary>
        public bool ConfigChanged { get; set; }

        /// <summary>Gets the central package files to rewrite, each with its new text.</summary>
        public Dictionary<string, string> CentralNew { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the central package files that already state the published version.</summary>
        public List<string> CentralCurrent { get; } = [];

        /// <summary>Gets the consumer package files to rewrite, each with its new text.</summary>
        public Dictionary<string, string> NpmNew { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the consumer package files that already state the published npm packages.</summary>
        public List<string> NpmCurrent { get; } = [];

        /// <summary>Gets or sets the project file text the consumer held.</summary>
        public string ProjectText { get; set; } = "";

        /// <summary>Gets or sets the project file text at the release base reviewed version.</summary>
        public string ProjectNew { get; set; } = "";

        /// <summary>Gets or sets a value indicating whether the reviewed version changes.</summary>
        public bool ProjectChanged { get; set; }

        /// <summary>Gets or sets the reviewed version the consumer stated, or null when it states none.</summary>
        public string? ReviewedCurrent { get; set; }

        /// <summary>Gets the direct LiteSpec package references to rewrite, each read in the planning pass.</summary>
        public List<(string File, string Text, int Changed)> DirectNew { get; } = [];
    }

    /// <summary>What a captured program left behind: its exit status with its output and error text.</summary>
    /// <param name="Status">The exit status; 1 when the program timed out or could not start.</param>
    /// <param name="Stdout">The text the program wrote to standard output.</param>
    /// <param name="Stderr">The text the program wrote to standard error, or the runner's own message.</param>
    /// <param name="TimedOut">Whether the runner killed the program for running past its timeout.</param>
    sealed record RunResult(int Status, string Stdout, string Stderr, bool TimedOut = false);
}
