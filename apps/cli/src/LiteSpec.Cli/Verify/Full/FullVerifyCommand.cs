using System.Diagnostics;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Consumer;
using LiteSpec.Cli.Model.Diff;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Verify.Persistence;
using LiteSpec.Cli.Verify.Production;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Verify.Full
{
    /// <summary>
    ///     The <c>litespec verify --full</c> command: runs the configured verification tests, the
    ///     model check, the sync check, and the persistence compatibility check in order,
    ///     continuing through every stage, and writes one summary report. With <c>--release</c>,
    ///     the command also runs the production smoke check.
    /// </summary>
    /// <follows>litespec/core/release#report-verification-exactly</follows>
    /// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
    internal static class FullVerifyCommand
    {
        /// <summary>The usage text for the full verification command, printed on help and on usage errors.</summary>
        public const string Usage = """
            Usage: litespec verify --full [--root <consumer>] [--base-url <url>] [--allow-empty] [--format json] [--help]
                   litespec verify full [--root <consumer>] [--base-url <url>] [--allow-empty] [--format json] [--help]
                   litespec verify --release [--root <consumer>] [--base-url <url>] [--format json] [--help]
                   litespec verify release [--root <consumer>] [--base-url <url>] [--format json] [--help]

            Runs the verification stages in order and writes one report: the verification tests
            when verify.tests names them, the model check, the sync check, and the persistence
            compatibility check when verify.persistence names a harness. With --release, also
            runs the production smoke check. A stage that fails does not stop the later stages.

              --root            The consumer repository to read. Defaults to the working directory.
              --base-url        The API host address forwarded to production smoke. Overrides verify.baseUrl.
              --allow-empty     Accepted beside --full; refused under --release when a prior release tag exists.
              --release         Release sign-off. Runs full verification plus persistence compatibility and production smoke.
              --format          json prints the report as JSON; text is the default.
              --help            Print this text and exit.

            Exit codes: 0 every stage that ran passed, 1 a stage failed, 2 the options are invalid or the project file is missing.
            """;

        /// <summary>The stage name of the backend verification tests.</summary>
        private const string BackendTestsStage = "backend-tests";

        /// <summary>The stage name of the persistence compatibility check.</summary>
        private const string PersistenceCompatStage = "persistence-compat";

        /// <summary>The stage name of the model check.</summary>
        private const string ModelCheckStage = "model-check";

        /// <summary>The stage name of the sync check.</summary>
        private const string SyncCheckStage = "sync-check";

        /// <summary>The stage name of the production smoke.</summary>
        private const string ProductionSmokeStage = "production-smoke";

        /// <summary>The longest time the backend-tests command may run.</summary>
        private static readonly TimeSpan BackendTestsTimeout = TimeSpan.FromMinutes(10);

        /// <summary>Runs the full verification command.</summary>
        /// <param name="args">The command arguments.</param>
        /// <returns>The exit code: 0 every stage that ran passed, 1 a stage failed, 2 a usage or configuration error.</returns>
        public static int Run(string[] args)
        {
            if (args is ["--help"] or ["-h"] or ["help"])
            {
                CliHost.Out.WriteLine(Usage);
                return 0;
            }

            var parsed = CliArgs.Parse(
                args,
                ["--full", "--release", "--allow-empty", "--factory"],
                ["--root", "--base-url", "--format"],
                maxPositionals: 1);
            var json = parsed.Json;

            if (parsed.Error is { } error)
            {
                return CommandFailure.UsageError(error, Usage, json);
            }

            if (parsed.Positionals.Count > 0 && parsed.Positionals[0] is not ("full" or "release"))
            {
                return CommandFailure.UsageError($"Unexpected argument '{parsed.Positionals[0]}'.", Usage, json);
            }

            if (parsed.FormatError is { } formatError)
            {
                return CommandFailure.UsageError(formatError, Usage, json);
            }

            if (parsed.Value("--base-url") is { Length: 0 })
            {
                return CommandFailure.UsageError("Option --base-url needs a value.", Usage, json);
            }

            var release = parsed.Has("--release")
                || (parsed.Positionals.Count > 0 && parsed.Positionals[0] == "release");

            if (parsed.Help)
            {
                CliHost.Out.WriteLine(Usage);
                return 0;
            }

            var config = ConsumerRoot.Open(parsed.Value("--root"), json, out var openExit);

            if (config is null)
            {
                return openExit;
            }

            if (release && parsed.Has("--allow-empty") && HasReleaseTag(config.Root))
            {
                return CommandFailure.UsageError(
                    "--allow-empty is refused for a release sign-off because a prior release tag exists: the persistence compatibility check must prove the stored snapshots of that release.",
                    Usage,
                    json);
            }

            var baseUrl = parsed.Value("--base-url") ?? config.Verify.BaseUrl;

            if (!string.IsNullOrWhiteSpace(baseUrl) && !IsHttpAddress(baseUrl))
            {
                return CommandFailure.UsageError($"Base address '{baseUrl}' is no absolute HTTP address.", Usage, json);
            }

            var stages = new List<FullVerifyReport.StageResult>();

            if (!string.IsNullOrWhiteSpace(config.Verify.Tests))
            {
                stages.Add(RunStage(BackendTestsStage, () => BackendTests(config)));
            }
            else
            {
                stages.Add(new FullVerifyReport.StageResult(
                    BackendTestsStage,
                    FullVerifyReport.Skipped,
                    0,
                    0,
                    "No verify.tests command is configured in .litespec/project.yaml."));
            }

            var model = ModelBuilder.Build(config);

            var persistenceTask = config.Verify.Persistence is not null && !release
                ? Task.Run(() => PersistenceCompatStageResult(config))
                : null;

            stages.Add(RunStage(ModelCheckStage, () => ModelCheck(model, config)));
            stages.Add(RunStage(SyncCheckStage, () => SyncCheck(model)));

            if (persistenceTask is not null)
            {
                var (persistenceResult, persistenceStdout, persistenceStderr) = persistenceTask.GetAwaiter().GetResult();

                if (!json)
                {
                    if (persistenceStdout.Length > 0)
                    {
                        CliHost.Out.Write(persistenceStdout);
                    }

                    if (persistenceStderr.Length > 0)
                    {
                        CliHost.Error.Write(persistenceStderr);
                    }
                }

                stages.Add(persistenceResult);
            }
            else if (!release)
            {
                stages.Add(new FullVerifyReport.StageResult(
                    PersistenceCompatStage,
                    FullVerifyReport.Skipped,
                    0,
                    0,
                    "No verify.persistence harness is configured in .litespec/project.yaml."));
            }

            if (release)
            {
                if (config.Verify.Persistence is not null)
                {
                    var (persistenceResult, persistenceStdout, persistenceStderr) =
                        PersistenceCompatStageResult(config);

                    if (!json)
                    {
                        if (persistenceStdout.Length > 0)
                        {
                            CliHost.Out.Write(persistenceStdout);
                        }

                        if (persistenceStderr.Length > 0)
                        {
                            CliHost.Error.Write(persistenceStderr);
                        }
                    }

                    stages.Add(persistenceResult);
                }
                else
                {
                    stages.Add(new FullVerifyReport.StageResult(
                        PersistenceCompatStage,
                        FullVerifyReport.Failed,
                        0,
                        1,
                        "Release sign-off requires a verify.persistence harness in .litespec/project.yaml; none is configured."));
                }

                stages.Add(RunStage(ProductionSmokeStage, () => ProductionSmoke(config, parsed.Value("--base-url"), json)));
            }

            var reportPath = FullVerifyReport.Write(config, stages);

            if (json)
            {
                CliHost.Out.WriteLine(CliJson.Serialize(FullVerifyReport.AsJson(stages)));
            }
            else
            {
                foreach (var stage in stages)
                {
                    CliHost.Out.WriteLine($"{stage.Name}: {stage.Status} ({stage.DurationMs} ms) {stage.Detail}");
                }

                var failed = stages.Count(stage => stage.Status == FullVerifyReport.Failed);
                CliHost.Out.WriteLine(failed == 0
                    ? $"Full verification passed across {stages.Count} stages."
                    : $"{failed} of {stages.Count} stages failed.");
                CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, reportPath)}.");
            }

            return FullVerifyReport.ExitCode(stages);
        }

        /// <summary>Runs one stage under a timer, turning a thrown failure into a failed stage so the later stages still run.</summary>
        /// <param name="name">The stage name.</param>
        /// <param name="run">The stage body: its status, blocking count and detail.</param>
        /// <returns>The stage result with its measured duration.</returns>
        private static FullVerifyReport.StageResult RunStage(
            string name, Func<(string Status, int BlockingCount, string Detail)> run)
        {
            var watch = Stopwatch.StartNew();
            string status;
            int blockingCount;
            string detail;

            try
            {
                (status, blockingCount, detail) = run();
            }
            catch (FailFast fail)
            {
                status = FullVerifyReport.Failed;
                blockingCount = 1;
                detail = fail.Message;
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or JsonException)
            {
                status = FullVerifyReport.Failed;
                blockingCount = 1;
                detail = exception.Message;
            }

            watch.Stop();
            return new FullVerifyReport.StageResult(name, status, watch.ElapsedMilliseconds, blockingCount, detail);
        }

        /// <summary>The model check stage: the built model and its collected findings, failing on any open blocking finding or proof drift finding against the merge base.</summary>
        /// <param name="model">The built project model.</param>
        /// <param name="config">The consumer configuration of the project.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) ModelCheck(ProjectModel model, ConsumerConfig config)
        {
            var (findings, _) = ModelCommand.Collect(model, config.Root);
            findings.RemoveAll(finding => finding.Tier == "R");
            var blocking = findings.Count(finding =>
                ModelCommand.Decide(model, config, finding, release: false).Outcome == Outcome.Blocking);
            var (driftCount, driftNote) = ProofDrift(model, config);
            var total = blocking + driftCount;

            if (total == 0)
            {
                return (FullVerifyReport.Passed, 0, "0 open blocking findings");
            }

            var detail = driftNote.Length == 0
                ? $"{blocking} open blocking findings"
                : blocking > 0
                    ? $"{blocking} open blocking findings; {driftNote}"
                    : driftNote;
            return (FullVerifyReport.Failed, total, detail);
        }

        /// <summary>The automatic proof drift findings of a full run: proof-hash-drift and scenario-expectation-drift against the merge base.</summary>
        /// <param name="model">The built project model of the working tree.</param>
        /// <param name="config">The consumer configuration of the project.</param>
        /// <returns>The blocking drift count and its detail note; zero and empty when no merge base can be found.</returns>
        private static (int Count, string Note) ProofDrift(ProjectModel model, ConsumerConfig config)
        {
            var mergeBase = MergeBaseOf(config.Root);

            if (mergeBase is null)
            {
                return (0, "");
            }

            try
            {
                using var checkout = DiffBase.Load(config, mergeBase);
                var drift = ProofChanges.Find(checkout.Model, model)
                    .Where(finding => config.Layers.Covers(finding.Code, config.Extensions))
                    .ToList();

                if (drift.Count == 0)
                {
                    return (0, "");
                }

                var codes = string.Join(", ", drift.Select(finding => finding.Code).Distinct(StringComparer.Ordinal));
                var noun = drift.Count == 1 ? "finding" : "findings";
                return (drift.Count, $"{drift.Count} proof drift {noun} against the merge base ({codes})");
            }
            catch (Exception exception) when (exception is InvalidOperationException or FailFast)
            {
                return (1, $"the proof drift check could not build the merge base model: {exception.Message}");
            }
        }

        /// <summary>The merge base commit of HEAD with the upstream or main branch, or null when the consumer holds no such history.</summary>
        /// <param name="root">The consumer root git runs in.</param>
        /// <returns>The merge base commit, or null.</returns>
        private static string? MergeBaseOf(string root)
        {
            foreach (var candidate in new[] { "@{upstream}", "origin/main", "main", "origin/master", "master" })
            {
                var result = ProcessRunner.Git(root, "merge-base", "HEAD", candidate);

                if (result.Status == 0 && result.Stdout.Trim() is { Length: > 0 } commit)
                {
                    return commit;
                }
            }

            return null;
        }

        /// <summary>Whether the consumer repository holds at least one git tag.</summary>
        /// <param name="root">The consumer root git runs in.</param>
        /// <returns>True when a release tag exists.</returns>
        private static bool HasReleaseTag(string root)
        {
            var tags = ProcessRunner.Git(root, "tag", "--sort=-creatordate");
            return tags.Status == 0
                && tags.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length > 0;
        }

        /// <summary>The production smoke stage of a release sign-off: the production smoke command, or failed when no production block is configured.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="explicitBaseUrl">The --base-url the caller passed, forwarded so the smoke probes the running host; null to boot the production configuration.</param>
        /// <param name="json">Whether the report goes to standard output as JSON, so the smoke lines stay off it.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) ProductionSmoke(
            ConsumerConfig config, string? explicitBaseUrl, bool json)
        {
            if (config.Verify.Production is null)
            {
                return (FullVerifyReport.Failed, 1, "Release sign-off requires a verify.production block in .litespec/project.yaml; none is configured.");
            }

            var args = new List<string> { "--root", config.Root };

            if (explicitBaseUrl is not null)
            {
                args.Add("--base-url");
                args.Add(explicitBaseUrl);
            }

            var exit = RunSubcommand(
                config.Root,
                () => ProductionSmokeCommand.Run(args.ToArray()),
                json);

            return exit switch
            {
                0 => (FullVerifyReport.Passed, 0, "Production smoke passed."),
                2 => (FullVerifyReport.Failed, 1, "Production smoke did not run: the smoke command reported a usage error."),
                _ => (FullVerifyReport.Failed, 1, $"Production smoke exited with {exit}."),
            };
        }

        /// <summary>The sync check stage: the sync plan and its file checks, failing on any sync drift or target error.</summary>
        /// <param name="model">The built project model holding the sync targets.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) SyncCheck(ProjectModel model)
        {
            SyncPlan.Plan plan;

            try
            {
                plan = SyncPlan.Build(model);
            }
            catch (InvalidOperationException exception)
            {
                return (FullVerifyReport.Failed, 1, $"Sync plan cannot render the records: {exception.Message}");
            }

            var findings = new List<Finding>();
            SyncFileChecks.Run(model, findings);
            var drift = findings.Count(finding => finding.Code == "sync-drift");
            var blocking = drift + plan.Errors.Count;

            if (blocking == 0)
            {
                return (FullVerifyReport.Passed, 0, "0 sync drift findings");
            }

            var detail = $"{drift} sync drift findings";

            if (plan.Errors.Count > 0)
            {
                detail += $"; {plan.Errors[0]}";
            }

            return (FullVerifyReport.Failed, blocking, detail);
        }

        /// <summary>The backend-tests stage: the configured test command under a bounded timeout.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) BackendTests(ConsumerConfig config) =>
            ConfigCommandStage(config.Verify.Tests!, config.Root, BackendTestsTimeout, "Backend tests command passed.", "Backend tests");

        /// <summary>The persistence-compat stage as a timed stage result with the output its subcommand captured.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <returns>The stage result and the captured standard output and standard error.</returns>
        private static (FullVerifyReport.StageResult Result, string Stdout, string Stderr) PersistenceCompatStageResult(
            ConsumerConfig config) =>
            RunStageCaptured(PersistenceCompatStage, () => PersistenceCompatCaptured(config));

        /// <summary>The persistence-compat stage: the persistence compatibility command over the configured harness.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <returns>The stage status, blocking count and detail, with the captured standard output and standard error.</returns>
        private static ((string Status, int BlockingCount, string Detail) Stage, string Stdout, string Stderr) PersistenceCompatCaptured(
            ConsumerConfig config)
        {
            var (exit, stdout, stderr) = RunSubcommandCaptured(
                config.Root,
                () => PersistenceCompatCommand.Run(["--root", config.Root]));

            return (exit == 0
                ? (FullVerifyReport.Passed, 0, "Persistence compatibility passed.")
                : (FullVerifyReport.Failed, 1, $"Persistence compatibility exited with {exit}."),
                stdout, stderr);
        }

        /// <summary>Runs one stage under a timer, turning a thrown failure into a failed stage, and keeps the output the stage body captured.</summary>
        /// <param name="name">The stage name.</param>
        /// <param name="run">The stage body: its status, blocking count and detail, with its captured output.</param>
        /// <returns>The stage result with its measured duration, and the captured output.</returns>
        private static (FullVerifyReport.StageResult Result, string Stdout, string Stderr) RunStageCaptured(
            string name, Func<((string Status, int BlockingCount, string Detail) Stage, string Stdout, string Stderr)> run)
        {
            var watch = Stopwatch.StartNew();
            (string Status, int BlockingCount, string Detail) stage;
            var stdout = string.Empty;
            var stderr = string.Empty;

            try
            {
                (stage, stdout, stderr) = run();
            }
            catch (FailFast fail)
            {
                stage = (FullVerifyReport.Failed, 1, fail.Message);
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or JsonException)
            {
                stage = (FullVerifyReport.Failed, 1, exception.Message);
            }

            watch.Stop();
            return (new FullVerifyReport.StageResult(name, stage.Status, watch.ElapsedMilliseconds, stage.BlockingCount, stage.Detail), stdout, stderr);
        }

        /// <summary>Runs one configured shell command stage under its timeout and reads its pass or failure from the run.</summary>
        /// <param name="command">The configured shell command.</param>
        /// <param name="root">The consumer root the command runs in.</param>
        /// <param name="timeout">The longest time the command may run.</param>
        /// <param name="passedDetail">The detail a passing run reports.</param>
        /// <param name="name">The stage display name a failing detail opens with.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) ConfigCommandStage(
            string command, string root, TimeSpan timeout, string passedDetail, string name)
        {
            var result = ShellCommand.Run(command, root, timeout);

            if (result.Status == 0 && !result.TimedOut)
            {
                return (FullVerifyReport.Passed, 0, passedDetail);
            }

            string detail;

            if (result.TimedOut)
            {
                detail = $"{name} command did not finish within {timeout.TotalMinutes:0} minutes.";
            }
            else
            {
                var error = result.Error.Trim().Split('\n')[0].Trim();
                detail = error.Length == 0
                    ? $"{name} command exited with {result.Status}."
                    : $"{name} command exited with {result.Status}: {error}";
            }

            return (FullVerifyReport.Failed, 1, detail);
        }

        /// <summary>Runs one stage subcommand, capturing output in JSON mode.</summary>
        /// <param name="root">The consumer root, the working directory of the captured run.</param>
        /// <param name="run">The subcommand body.</param>
        /// <param name="captureOutput">Whether to capture the subcommand output.</param>
        /// <returns>The subcommand exit code.</returns>
        private static int RunSubcommand(string root, Func<int> run, bool captureOutput) =>
            captureOutput ? RunSubcommandCaptured(root, run).Exit : run();

        /// <summary>Runs one stage subcommand with captured writers, so its output never reaches the shared console.</summary>
        /// <param name="root">The consumer root, the working directory of the captured run.</param>
        /// <param name="run">The subcommand body.</param>
        /// <returns>The subcommand exit code and its captured standard output and standard error.</returns>
        private static (int Exit, string Stdout, string Stderr) RunSubcommandCaptured(string root, Func<int> run)
        {
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            var captured = new CliRun(
                TextWriter.Synchronized(stdout),
                TextWriter.Synchronized(stderr),
                root,
                new Dictionary<string, string>(StringComparer.Ordinal));

            var exit = CliHost.Run(captured, run);
            return (exit, stdout.ToString(), stderr.ToString());
        }

        /// <summary>Whether the value is an absolute HTTP or HTTPS address.</summary>
        /// <param name="value">The address to read.</param>
        /// <returns>True when the value parses as an absolute HTTP or HTTPS address.</returns>
        private static bool IsHttpAddress(string value) =>
            Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}

namespace LiteSpec.Cli
{
#pragma warning disable SA1402 // The partial entry seam lives beside its command in this file by the wave contract.
    /// <summary>The full verification dispatch linked from the CLI entry.</summary>
    static partial class CliEntry
    {
        /// <summary>Runs the full verification orchestrator when linked.</summary>
        /// <param name="args">The full-verify command arguments.</param>
        /// <param name="exitCode">The exit code populated by the linked implementation.</param>
        static partial void RunFullVerify(string[] args, ref int? exitCode) =>
            exitCode = LiteSpec.Cli.Verify.Full.FullVerifyCommand.Run(args);
    }
#pragma warning restore SA1402
}
