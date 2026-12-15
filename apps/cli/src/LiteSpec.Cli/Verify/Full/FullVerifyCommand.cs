using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Explore;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Consumer;
using LiteSpec.Cli.Model.Diff;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Verify.Adversarial;
using LiteSpec.Cli.Verify.Persistence;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Cli.Verify.Production;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Verify.Full
{
    /// <summary>
    ///     The <c>litespec verify --full</c> command: runs the configured backend tests, the model
    ///     check, the sync check, the persistence compatibility check, the withheld proofs, the
    ///     scenario probes, the adversarial probes, the UI audit and the filmstrip command in
    ///     order, continuing through every stage, and writes one summary report. A stage a project
    ///     does not configure does not appear in the report. With --factory, no --skip-* flag is
    ///     accepted and an unconfigured verify.tests, an unconfigured verify.withheld beside
    ///     money-risk rules, or zero scenario probes beside HTTP endpoints fails its stage. The
    ///     model check also runs the proof drift findings against the merge base automatically.
    ///     With --release, the command is the release sign-off: the full factory run, then the
    ///     persistence compatibility check, the production smoke, and the API explore walk.
    /// </summary>
    /// <follows>litespec/core/release#report-verification-exactly</follows>
    /// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
    internal static class FullVerifyCommand
    {
        /// <summary>The usage text for the full verification command, printed on help and on usage errors.</summary>
        public const string Usage = """
            Usage: litespec verify --full [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--adversarial] [--allow-empty] [--factory] [--skip-ui] [--skip-filmstrip] [--skip-tests] [--skip-persistence] [--skip-withheld] [--format json] [--help]
                   litespec verify full [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--adversarial] [--allow-empty] [--factory] [--skip-ui] [--skip-filmstrip] [--skip-tests] [--skip-persistence] [--skip-withheld] [--format json] [--help]
                   litespec verify --release [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--format json] [--help]
                   litespec verify release [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--format json] [--help]

            Runs every verification stage in order and writes one report: the backend tests
            when verify.tests names them, the model check, the sync check, the persistence
            compatibility check when verify.persistence names a harness, the withheld proofs
            when verify.withheld names them, the scenario probes, the adversarial probes, the
            UI audit and the filmstrip command. A stage a project does not configure does not
            appear in the report. A stage that fails does not stop the later stages.

              --root            The consumer repository to read. Defaults to the working directory.
              --base-url        The API host address. Overrides verify.baseUrl of the project file.
              --ui-url          The web UI host address. Overrides verify.uiBaseUrl of the project file.
              --concurrency     Concurrent browser targets for the UI audit. Defaults to half the processor count, between four and sixteen.
              --adversarial     Accepted beside --full. The full run already runs the adversarial stage, so this records that stage explicitly.
              --allow-empty     Accepted beside --full. Stages with nothing to run record skipped, so an empty project still passes its configured stages.
              --factory         Strict factory mode. No --skip-* flag is accepted, verify.tests must be configured, verify.withheld must be configured when money-risk rules exist, and scenario probes must exist when HTTP endpoints exist.
              --release         Release sign-off. Runs the full factory verification, then the persistence compatibility check, the production smoke, and the API explore walk in order. No --skip-* flag is accepted, --allow-empty is refused when a prior release tag exists, and an unconfigured persistence harness, production block, or base address fails its stage.
              --skip-ui         Skip the UI audit stage.
              --skip-filmstrip  Skip the filmstrip stage.
              --skip-tests      Skip the backend-tests stage even when verify.tests names a command.
              --skip-persistence Skip the persistence-compat stage even when verify.persistence names a harness.
              --skip-withheld   Skip the withheld-proofs stage even when verify.withheld names a command.
              --format          json prints the report as JSON; text is the default.
              --help            Print this text and exit.

            Exit codes: 0 every stage that ran passed, 1 a stage failed, 2 the options are invalid or the project file is missing.
            """;

        /// <summary>The stage name of the backend tests.</summary>
        private const string BackendTestsStage = "backend-tests";

        /// <summary>The stage name of the persistence compatibility check.</summary>
        private const string PersistenceCompatStage = "persistence-compat";

        /// <summary>The stage name of the withheld proofs.</summary>
        private const string WithheldProofsStage = "withheld-proofs";

        /// <summary>The stage name of the model check.</summary>
        private const string ModelCheckStage = "model-check";

        /// <summary>The stage name of the sync check.</summary>
        private const string SyncCheckStage = "sync-check";

        /// <summary>The stage name of the scenario probes.</summary>
        private const string ScenarioProbesStage = "scenario-probes";

        /// <summary>The stage name of the adversarial probes.</summary>
        private const string AdversarialProbesStage = "adversarial-probes";

        /// <summary>The stage name of the UI audit.</summary>
        private const string UiAuditStage = "ui-audit";

        /// <summary>The stage name of the filmstrip command.</summary>
        private const string FilmstripStage = "filmstrip";

        /// <summary>The stage name of the production smoke.</summary>
        private const string ProductionSmokeStage = "production-smoke";

        /// <summary>The stage name of the API explore walk.</summary>
        private const string ApiExploreStage = "api-explore";

        /// <summary>The longest time the filmstrip command may run.</summary>
        private static readonly TimeSpan FilmstripTimeout = TimeSpan.FromMinutes(10);

        /// <summary>The longest time the backend-tests command may run.</summary>
        private static readonly TimeSpan BackendTestsTimeout = TimeSpan.FromMinutes(10);

        /// <summary>The longest time the withheld-proofs command may run.</summary>
        private static readonly TimeSpan WithheldProofsTimeout = TimeSpan.FromMinutes(5);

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
                ["--full", "--release", "--skip-ui", "--skip-filmstrip", "--skip-tests", "--skip-persistence", "--skip-withheld", "--adversarial", "--allow-empty", "--factory"],
                ["--root", "--base-url", "--ui-url", "--concurrency", "--format"],
                maxPositionals: 1);
            var json = parsed.Json;

            // A usage error exits 2 even when --help is also passed, so every usage
            // check runs before the help text is honoured.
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

            foreach (var option in new[] { "--base-url", "--ui-url", "--concurrency" })
            {
                if (parsed.Value(option) is { Length: 0 })
                {
                    return CommandFailure.UsageError($"Option {option} needs a value.", Usage, json);
                }
            }

            var (requestedConcurrency, concurrencyError) = AuditOptions.ParseConcurrency(parsed.Value("--concurrency"));

            if (concurrencyError is not null)
            {
                return CommandFailure.UsageError(concurrencyError, Usage, json);
            }

            var release = parsed.Has("--release")
                || (parsed.Positionals.Count > 0 && parsed.Positionals[0] == "release");
            var factory = parsed.Has("--factory") || release;

            if (factory)
            {
                foreach (var skip in new[] { "--skip-ui", "--skip-filmstrip", "--skip-tests", "--skip-persistence", "--skip-withheld" })
                {
                    if (parsed.Has(skip))
                    {
                        return CommandFailure.UsageError(
                            release
                                ? $"--release cannot be combined with {skip}: a release sign-off runs every stage and skips none."
                                : $"--factory cannot be combined with {skip}: factory mode runs every stage and skips none.",
                            Usage,
                            json);
                    }
                }
            }

            if (parsed.Help)
            {
                CliHost.Out.WriteLine(Usage);
                return 0;
            }

            var concurrency = requestedConcurrency > 0
                ? requestedConcurrency
                : AuditOptions.DefaultConcurrency();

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

            var uiUrl = parsed.Value("--ui-url") ?? config.Verify.UiBaseUrl;

            if (!string.IsNullOrWhiteSpace(uiUrl) && !IsHttpAddress(uiUrl))
            {
                return CommandFailure.UsageError($"UI address '{uiUrl}' is no absolute HTTP address.", Usage, json);
            }

            var skipUi = parsed.Has("--skip-ui");
            var skipFilmstrip = parsed.Has("--skip-filmstrip");
            var skipTests = parsed.Has("--skip-tests");
            var skipPersistence = parsed.Has("--skip-persistence");
            var skipWithheld = parsed.Has("--skip-withheld");
            var stages = new List<FullVerifyReport.StageResult>();

            // The backend tests run before the model builds, so the test outcomes the build
            // reads for the model check are this run's, not an earlier run's.
            if (!string.IsNullOrWhiteSpace(config.Verify.Tests))
            {
                stages.Add(RunStage(BackendTestsStage, () => BackendTests(config, skipTests)));
            }
            else if (factory)
            {
                stages.Add(new FullVerifyReport.StageResult(
                    BackendTestsStage,
                    FullVerifyReport.Failed,
                    0,
                    1,
                    "Factory mode requires a verify.tests command in .litespec/project.yaml; none is configured."));
            }

            var model = ModelBuilder.Build(config);
            var probes = ProbeCollector.Collect(model, null, out _);

            // Start the independent offline stages while the in-process model and sync
            // checks and the network probes run, then record their results in their exact
            // report slots. The persistence-compat lines are captured on its own task and
            // replayed as one block, so no stage output interleaves with another.
            var persistenceTask = config.Verify.Persistence is not null && !release
                ? Task.Run(() => PersistenceCompatStageResult(config, skipPersistence))
                : null;
            var withheldTask = !string.IsNullOrWhiteSpace(config.Verify.Withheld)
                ? Task.Run(() => RunStage(WithheldProofsStage, () => WithheldProofs(config, skipWithheld)))
                : null;

            stages.Add(RunStage(ModelCheckStage, () => ModelCheck(model, config)));
            stages.Add(RunStage(SyncCheckStage, () => SyncCheck(model)));

            // Resolve the verify values once and share them with the scenario probes and
            // the UI audit, so verify.valuesFrom does not run again for either stage. A
            // failed resolution stays unresolved here: the scenario probes still report
            // it as before, and the UI audit falls back to verify.values as before.
            IReadOnlyDictionary<string, string>? sharedValues = null;
            string? sharedValuesBaseUrl = null;

            if (!string.IsNullOrWhiteSpace(baseUrl)
                && (config.Verify.Values.Count > 0 || !string.IsNullOrWhiteSpace(config.Verify.ValuesFrom))
                && (probes.Count > 0 || (!skipUi && !string.IsNullOrWhiteSpace(uiUrl))))
            {
                try
                {
                    sharedValues = VerifyValues.Of(config, baseUrl);
                    sharedValuesBaseUrl = baseUrl;
                }
                catch (ProbeUnreachableException)
                {
                    sharedValues = null;
                    sharedValuesBaseUrl = null;
                }
            }

            var scenarioProbesResult = RunStage(
                ScenarioProbesStage, () => ScenarioProbes(config, probes, baseUrl, json, sharedValues, factory, HasHttpEndpoints(model)));
            var adversarialProbesResult = RunStage(
                AdversarialProbesStage, () => AdversarialProbes(config, probes, baseUrl, json));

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

            if (withheldTask is not null)
            {
                stages.Add(withheldTask.GetAwaiter().GetResult());
            }
            else if (factory && HasMoneyRisk(model))
            {
                stages.Add(new FullVerifyReport.StageResult(
                    WithheldProofsStage,
                    FullVerifyReport.Failed,
                    0,
                    1,
                    "Factory mode requires a verify.withheld command in .litespec/project.yaml because money-risk rules exist; none is configured."));
            }

            stages.Add(scenarioProbesResult);
            stages.Add(adversarialProbesResult);

            // Run the read-only filmstrip child process concurrently with the UI audit browser
            // pool so both browser sweeps overlap on multi-core hosts, then append in order.
            var filmstripTask = !skipFilmstrip && !string.IsNullOrWhiteSpace(config.Verify.Filmstrip)
                ? Task.Run(() => RunStage(FilmstripStage, () => Filmstrip(config, skipFilmstrip)))
                : null;
            stages.Add(RunStage(UiAuditStage, () => UiAudit(model, config, uiUrl, concurrency, skipUi, json, sharedValues, sharedValuesBaseUrl)));
            stages.Add(filmstripTask is not null
                ? filmstripTask.GetAwaiter().GetResult()
                : RunStage(FilmstripStage, () => Filmstrip(config, skipFilmstrip)));

            if (release)
            {
                if (config.Verify.Persistence is not null)
                {
                    var (persistenceResult, persistenceStdout, persistenceStderr) =
                        PersistenceCompatStageResult(config, skipPersistence: false);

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
                stages.Add(RunStage(ApiExploreStage, () => ApiExplore(config, baseUrl, json)));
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

            // Level R findings are prose quality for a person: model check reports them, never blocks on them.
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

        /// <summary>The API explore stage of a release sign-off: the running-API walk at the base address, or failed when none is configured.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="baseUrl">The API host address, or null when none is configured.</param>
        /// <param name="json">Whether the report goes to standard output as JSON, so the walk lines stay off it.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) ApiExplore(
            ConsumerConfig config, string? baseUrl, bool json)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                return (FullVerifyReport.Failed, 1, "Release sign-off needs a base address: pass --base-url or set verify.baseUrl in .litespec/project.yaml.");
            }

            var args = new List<string>
            {
                "explore",
                "--base-url", baseUrl,
                "--out", Path.Combine(config.Root, ".litespec", "explore"),
            };

            if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && !uri.IsLoopback)
            {
                args.Add("--allow-remote");
            }

            var exit = RunSubcommand(
                config.Root,
                () => ApiCommand.Run(args.ToArray()),
                json);

            return exit switch
            {
                0 => (FullVerifyReport.Passed, 0, $"API explore found no server fault at {baseUrl}."),
                2 => (FullVerifyReport.Failed, 1, "API explore did not run: the explore command reported a usage error."),
                _ => (FullVerifyReport.Failed, 1, $"API explore exited with {exit}."),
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
        /// <summary>The backend-tests stage: the configured test command under a bounded timeout, or skipped by --skip-tests.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="skipTests">Whether --skip-tests was passed.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) BackendTests(ConsumerConfig config, bool skipTests)
        {
            if (skipTests)
            {
                return (FullVerifyReport.Skipped, 0, "Skipped by --skip-tests.");
            }

            return ConfigCommandStage(config.Verify.Tests!, config.Root, BackendTestsTimeout, "Backend tests command passed.", "Backend tests");
        }

        /// <summary>The persistence-compat stage as a timed stage result with the output its subcommand captured.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="skipPersistence">Whether --skip-persistence was passed.</param>
        /// <returns>The stage result and the captured standard output and standard error.</returns>
        private static (FullVerifyReport.StageResult Result, string Stdout, string Stderr) PersistenceCompatStageResult(
            ConsumerConfig config, bool skipPersistence) =>
            RunStageCaptured(PersistenceCompatStage, () => PersistenceCompatCaptured(config, skipPersistence));

        /// <summary>The persistence-compat stage: the persistence compatibility command over the configured harness, or skipped by --skip-persistence. Its lines are captured, never written, so the stage can run beside the probe stages.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="skipPersistence">Whether --skip-persistence was passed.</param>
        /// <returns>The stage status, blocking count and detail, with the captured standard output and standard error.</returns>
        private static ((string Status, int BlockingCount, string Detail) Stage, string Stdout, string Stderr) PersistenceCompatCaptured(
            ConsumerConfig config, bool skipPersistence)
        {
            if (skipPersistence)
            {
                return ((FullVerifyReport.Skipped, 0, "Skipped by --skip-persistence."), string.Empty, string.Empty);
            }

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

        /// <summary>The withheld-proofs stage: the configured held-back proof command under a bounded timeout, or skipped by --skip-withheld.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="skipWithheld">Whether --skip-withheld was passed.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) WithheldProofs(ConsumerConfig config, bool skipWithheld)
        {
            if (skipWithheld)
            {
                return (FullVerifyReport.Skipped, 0, "Skipped by --skip-withheld.");
            }

            return ConfigCommandStage(config.Verify.Withheld!, config.Root, WithheldProofsTimeout, "Withheld proofs command passed.", "Withheld proofs");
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

        /// <summary>The scenario probes stage: every probe against the running product, or skipped with its reason.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="probes">The scenario probes the model holds.</param>
        /// <param name="baseUrl">The API host address, or null when none is configured.</param>
        /// <param name="json">Whether the report goes to standard output as JSON, so the probe lines stay off it.</param>
        /// <param name="preResolvedValues">The verify values the full run already resolved, or null when the probe command resolves them itself.</param>
        /// <param name="factory">Whether --factory was passed.</param>
        /// <param name="hasHttpEndpoints">Whether any use case declares an HTTP endpoint.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) ScenarioProbes(
            ConsumerConfig config, IReadOnlyList<ProbeCase> probes, string? baseUrl, bool json, IReadOnlyDictionary<string, string>? preResolvedValues, bool factory, bool hasHttpEndpoints)
        {
            if (probes.Count == 0)
            {
                if (factory && hasHttpEndpoints)
                {
                    return (FullVerifyReport.Failed, 1, "Factory mode requires scenario probes when HTTP endpoints exist; 0 probes were collected.");
                }

                return (FullVerifyReport.Skipped, 0, "No scenario probes exist.");
            }

            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                return (FullVerifyReport.Skipped, 0, "No base address: pass --base-url or set verify.baseUrl in .litespec/project.yaml.");
            }

            var report = Path.Combine(config.Root, ".litespec", "verify", "report.json");
            DeleteIfPresent(report);
            var exit = RunSubcommand(
                config.Root,
                () => VerifyCommand.Run(["--root", config.Root, "--base-url", baseUrl], preResolvedValues),
                json);

            if (exit == 0)
            {
                return (FullVerifyReport.Passed, 0, $"All {probes.Count} scenario probes passed.");
            }

            var blocking = Math.Max(CountFindings(report), 1);
            var detail = exit == 2
                ? "Scenario probes did not run: the probe command reported a usage error."
                : $"{blocking} probe findings across {probes.Count} scenario probes.";

            return (FullVerifyReport.Failed, blocking, detail);
        }

        /// <summary>The adversarial probes stage: the hostile matrices over every probe, or skipped with its reason.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="probes">The scenario probes the model holds.</param>
        /// <param name="baseUrl">The API host address, or null when none is configured.</param>
        /// <param name="json">Whether the report goes to standard output as JSON, so the replay lines stay off it.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) AdversarialProbes(
            ConsumerConfig config, IReadOnlyList<ProbeCase> probes, string? baseUrl, bool json)
        {
            if (probes.Count == 0)
            {
                return (FullVerifyReport.Skipped, 0, "No scenario probes exist.");
            }

            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                return (FullVerifyReport.Skipped, 0, "No base address: pass --base-url or set verify.baseUrl in .litespec/project.yaml.");
            }

            var report = Path.Combine(config.Root, ".litespec", "verify", "adversarial.json");
            DeleteIfPresent(report);
            var exit = RunSubcommand(
                config.Root,
                () => AdversarialCommand.Run(["--adversarial", "--root", config.Root, "--base-url", baseUrl]),
                json);

            if (exit == 0)
            {
                return (FullVerifyReport.Passed, 0, $"All {probes.Count} probes held against the adversarial matrices.");
            }

            var blocking = Math.Max(CountFindings(report), 1);
            var detail = exit == 2
                ? "Adversarial probes did not run: the adversarial command reported a usage error."
                : $"{blocking} adversarial findings across {probes.Count} probes.";

            return (FullVerifyReport.Failed, blocking, detail);
        }

        /// <summary>The UI audit stage: the browser audit at the requested concurrency, or skipped with its reason.</summary>
        /// <param name="model">The built project model holding the screen records.</param>
        /// <param name="config">The consumer configuration of the project.</param>
        /// <param name="uiUrl">The web UI host address, or null when none is configured.</param>
        /// <param name="concurrency">How many browser targets the audit runs at once.</param>
        /// <param name="skipUi">Whether --skip-ui was passed.</param>
        /// <param name="json">Whether the report goes to standard output as JSON, so the audit lines stay off it.</param>
        /// <param name="sharedValues">The verify values the full run already resolved for its base address, or null when none were resolved.</param>
        /// <param name="sharedValuesBaseUrl">The base address the shared values were resolved for, or null when none were resolved.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) UiAudit(
            ProjectModel model, ConsumerConfig config, string? uiUrl, int concurrency, bool skipUi, bool json,
            IReadOnlyDictionary<string, string>? sharedValues, string? sharedValuesBaseUrl)
        {
            if (skipUi)
            {
                return (FullVerifyReport.Skipped, 0, "Skipped by --skip-ui.");
            }

            if (string.IsNullOrWhiteSpace(uiUrl))
            {
                return (FullVerifyReport.Skipped, 0, "No UI address: pass --ui-url or set verify.uiBaseUrl in .litespec/project.yaml.");
            }

            var (routes, routeWarnings) = AuditRoutes.CollectWithWarnings(model.Records, model.Records);
            IReadOnlyDictionary<string, string>? verifyValues = null;
            var auditBaseUrl = config.Verify.BaseUrl ?? uiUrl;
            var canReuseSharedValues = sharedValues is not null
                && string.Equals(auditBaseUrl, sharedValuesBaseUrl, StringComparison.Ordinal);

            if (canReuseSharedValues)
            {
                verifyValues = sharedValues;
            }

            if (routeWarnings.Count > 0
                && config.Verify.Ui?.Routes is null
                && (config.Verify.Values.Count > 0 || !string.IsNullOrWhiteSpace(config.Verify.ValuesFrom)))
            {
                if (!canReuseSharedValues)
                {
                    try
                    {
                        verifyValues = VerifyValues.Of(config, auditBaseUrl);
                    }
                    catch (ProbeUnreachableException exception)
                    {
                        CliHost.Error.WriteLine($"warning: {exception.Message} Falling back to verify.values for route parameters.");
                        verifyValues = config.Verify.Values;
                    }
                }

                (routes, routeWarnings) = AuditRoutes.CollectWithWarnings(model.Records, model.Records, verifyValues);
            }

            var warningDetail = routeWarnings.Count == 0
                ? string.Empty
                : $" {routeWarnings.Count} parameterized {(routeWarnings.Count == 1 ? "route was" : "routes were")} not audited; see the warnings above.";

            if (routes.Count == 0 && config.Verify.Ui?.Routes is null)
            {
                // The audit command prints these warnings when it runs, so print them here only on the path that skips it.
                foreach (var warning in routeWarnings)
                {
                    CliHost.Error.WriteLine($"warning: {warning}");
                }

                return (FullVerifyReport.Skipped, 0, $"No browser routes exist.{warningDetail}");
            }

            var auditArgs = new List<string>
            {
                "--root", config.Root,
                "--base-url", uiUrl,
                "--concurrency", concurrency.ToString(CultureInfo.InvariantCulture),
                "--out", Path.Combine(config.Root, ".litespec", "verify", "ui-audit"),
            };

            if (config.Verify.Ui is { } ui)
            {
                if (ui.States.Count > 0)
                {
                    auditArgs.Add("--states");
                    auditArgs.Add(string.Join(",", ui.States));
                }

                if (ui.StorageState is { Length: > 0 } storageState)
                {
                    auditArgs.Add("--storage-state");
                    auditArgs.Add(ConsumerPath(config.Root, storageState));
                }

                if (ui.Widths.Count > 0)
                {
                    auditArgs.Add("--widths");
                    auditArgs.Add(string.Join(",", ui.Widths.Select(width => width.ToString(CultureInfo.InvariantCulture))));
                }

                if (ui.Schemes.Count > 0)
                {
                    auditArgs.Add("--schemes");
                    auditArgs.Add(string.Join(",", ui.Schemes));
                }

                if (ui.Routes is { Length: > 0 } routesFile)
                {
                    auditArgs.Add("--routes");
                    auditArgs.Add(ConsumerPath(config.Root, routesFile));
                }
            }

            var exit = RunSubcommand(
                config.Root,
                () => AuditCommand.Run(auditArgs.ToArray(), verifyValues),
                json);

            if (exit != 0)
            {
                return (FullVerifyReport.Failed, 1, $"UI audit exited with {exit}.{warningDetail}");
            }

            return routes.Count > 0
                ? (FullVerifyReport.Passed, 0, $"UI audit passed across {routes.Count} routes.{warningDetail}")
                : (FullVerifyReport.Passed, 0, $"UI audit passed.{warningDetail}");
        }

        /// <summary>The filmstrip stage: the consumer filmstrip command under a bounded timeout, or skipped with its reason.</summary>
        /// <param name="config">The consumer configuration holding the verify block.</param>
        /// <param name="skipFilmstrip">Whether --skip-filmstrip was passed.</param>
        /// <returns>The stage status, blocking count and detail.</returns>
        private static (string Status, int BlockingCount, string Detail) Filmstrip(ConsumerConfig config, bool skipFilmstrip)
        {
            if (skipFilmstrip)
            {
                return (FullVerifyReport.Skipped, 0, "Skipped by --skip-filmstrip.");
            }

            if (string.IsNullOrWhiteSpace(config.Verify.Filmstrip))
            {
                return (FullVerifyReport.Skipped, 0, "No verify.filmstrip command is configured in .litespec/project.yaml.");
            }

            var result = ShellCommand.Run(config.Verify.Filmstrip, config.Root, FilmstripTimeout);

            if (result.Status == 0 && !result.TimedOut)
            {
                return (FullVerifyReport.Passed, 0, "Filmstrip command passed.");
            }

            string detail;

            if (result.TimedOut)
            {
                detail = $"Filmstrip command did not finish within {FilmstripTimeout.TotalMinutes:0} minutes.";
            }
            else
            {
                var error = result.Error.Trim().Split('\n')[0].Trim();
                detail = error.Length == 0
                    ? $"Filmstrip command exited with {result.Status}."
                    : $"Filmstrip command exited with {result.Status}: {error}";
            }

            return (FullVerifyReport.Failed, 1, detail);
        }
        /// <summary>Whether the model holds a money-risk rule, use case or permission, or a use case input or output of type money.</summary>
        /// <param name="model">The built project model.</param>
        /// <returns>True when any money-risk fact exists, so factory mode requires a verify.withheld command.</returns>
        private static bool HasMoneyRisk(ProjectModel model)
        {
            foreach (var record in model.Records)
            {
                if (record.Derived)
                {
                    continue;
                }

                if ((string.Equals(record.Type, RecordTypes.Rule, StringComparison.Ordinal)
                        || string.Equals(record.Type, RecordTypes.UseCase, StringComparison.Ordinal)
                        || string.Equals(record.Type, RecordTypes.Permission, StringComparison.Ordinal))
                    && string.Equals(record.Field(RecordFields.Risk), "money", StringComparison.Ordinal))
                {
                    return true;
                }

                if (!string.Equals(record.Type, RecordTypes.UseCase, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var field in new[] { RecordFields.Inputs, RecordFields.Outputs })
                {
                    foreach (var entry in record.Objects(field))
                    {
                        if (entry.ValueKind == JsonValueKind.Object
                            && entry.TryGetProperty(RecordFields.Type, out var type)
                            && type.ValueKind == JsonValueKind.String
                            && string.Equals(type.GetString(), "money", StringComparison.Ordinal))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>Whether any use case declares an HTTP endpoint with a route or a method.</summary>
        /// <param name="model">The built project model.</param>
        /// <returns>True when one use case carries an http object naming a route or a method.</returns>
        private static bool HasHttpEndpoints(ProjectModel model)
        {
            foreach (var record in model.Records)
            {
                if (record.Derived
                    || !string.Equals(record.Type, RecordTypes.UseCase, StringComparison.Ordinal)
                    || record.Raw.ValueKind != JsonValueKind.Object
                    || !record.Raw.TryGetProperty(RecordFields.Http, out var http)
                    || http.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                foreach (var field in new[] { RecordFields.Route, RecordFields.Method })
                {
                    if (http.TryGetProperty(field, out var value)
                        && value.ValueKind == JsonValueKind.String
                        && value.GetString() is { Length: > 0 })
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        ///     Runs one stage subcommand. In JSON output the subcommand lines stay off standard
        ///     output: the delegate runs with captured writers, so standard output holds the one
        ///     JSON report this command prints while preserving any pre-resolved values. In text
        ///     output the subcommand runs as itself and its lines stand.
        /// </summary>
        /// <param name="root">The consumer root, the working directory of the captured run.</param>
        /// <param name="run">The subcommand body.</param>
        /// <param name="captureOutput">Whether to capture the subcommand output.</param>
        /// <returns>The subcommand exit code.</returns>
        private static int RunSubcommand(string root, Func<int> run, bool captureOutput)
        {
            if (!captureOutput)
            {
                return run();
            }

            return RunSubcommandCaptured(root, run).Exit;
        }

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

        /// <summary>Resolves a <c>verify.ui</c> path against the consumer root when it is not already absolute.</summary>
        /// <param name="root">The consumer root.</param>
        /// <param name="path">The configured path.</param>
        /// <returns>The absolute path.</returns>
        private static string ConsumerPath(string root, string path) =>
            Path.IsPathFullyQualified(path) ? path : Path.GetFullPath(Path.Combine(root, path));

        /// <summary>Whether the value is an absolute HTTP or HTTPS address.</summary>
        /// <param name="value">The address to read.</param>
        /// <returns>True when the value parses as an absolute HTTP or HTTPS address.</returns>
        private static bool IsHttpAddress(string value) =>
            Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

        /// <summary>Deletes a report file from an earlier run, so its findings never count for this run; an absent file stays absent.</summary>
        /// <param name="path">The absolute report path.</param>
        private static void DeleteIfPresent(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                // The run writes a fresh report over any file this delete could not remove.
            }
        }

        /// <summary>Counts the findings of one subcommand report, or 1 when the report holds none readable.</summary>
        /// <param name="reportPath">The absolute subcommand report path.</param>
        /// <returns>The finding count, or 1 when the report is missing or unreadable.</returns>
        private static int CountFindings(string reportPath)
        {
            try
            {
                var report = JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();
                return report["findings"]?.AsArray().Count ?? 1;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException or JsonException)
            {
                return 1;
            }
        }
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
