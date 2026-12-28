using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Consumer;
using LiteSpec.Cli.Model.Diff;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Serve;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model;

/// <summary>
///     The <c>litespec model</c> command: check, review, format, render, query and edges a consumer's project model.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
static partial class ModelCommand
{
    /// <summary>The usage text for the model command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage:
          litespec check --root <consumer> [--format json] [--release] [--since <ref>] [--changed [<ref>]] [--module <module>] [--only-paths <paths...>] [--record-proof] [--group-by root-cause] [--brief] [--baseline <path>] [--tier <G|S|P>] [--no-semantic-compile] [--verbose]
          litespec check --review --root <consumer> [--intent] [--format json]
          litespec record query --root <consumer> <id>
          litespec record query --root <consumer> --search <text>
          litespec record query --root <consumer> --list <type> [--module <module>]
          litespec record edges --root <consumer> [--module <module>]
          litespec check --help

        Exit codes: 0 no open blocking finding, 1 an open blocking finding or no record with the id, 2 usage error or a record file that does not parse, 3 no open blocking finding but the inspection is incomplete.
        """;

    /// <summary>Runs the model command: check, review, format, render, query or edges.</summary>
    /// <param name="args">The command arguments, the subcommand first.</param>
    /// <returns>The exit code: 0 for success, 1 for a blocking finding or a missing record, 2 for a usage error, 3 for success with an incomplete inspection.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0 || args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        var command = args[0];

        // --only-paths takes any number of paths, which the option parser reads as one
        // value, so the check arguments split them out before parsing.
        var onlyPaths = (Paths: (IReadOnlyList<string>)[], Error: (string?)null);
        var changedOption = (Present: false, Base: "HEAD", Error: (string?)null);
        var checkOptions = new ModelOptions.CheckFormattingOptions(null, false, null, null, false);
        string? checkOptionsError = null;
        var checkArgs = args[1..];

        if (command == "check")
        {
            var split = ModelOptions.SplitOnlyPaths(args[1..]);
            onlyPaths = (split.Paths, split.Error);

            // --changed takes an optional base, which the option parser cannot express
            // as a flag or a required option, so it splits out before parsing too.
            var changedSplit = ModelOptions.SplitChanged(split.Remaining);
            changedOption = (changedSplit.Present, changedSplit.Base, changedSplit.Error);

            // The v7 check flags split out before parsing too, so --group-by, --brief,
            // --baseline and --tier reach the output shaping below instead of failing
            // as unknown options. --no-semantic-compile splits out here as well; the
            // semantic reader slice wires it into the model build.
            var checkSplit = ModelOptions.SplitCheckOptions(changedSplit.Remaining);
            checkOptions = checkSplit.Options;
            checkOptionsError = checkSplit.Error;
            checkArgs = checkSplit.Remaining;
        }

        var parsed = CliArgs.Parse(
            checkArgs,
            command switch
            {
                "check" => ["--release", "--record-proof", "--verbose", "--changed"],
                "review" => ["--intent"],
                "format" => ["--check"],
                _ => [],
            },
            command switch
            {
                "check" => ["--root", "--format", "--since", "--module"],
                "review" => ["--root", "--format"],
                "query" => ["--root", "--search", "--list", "--module"],
                "edges" => ["--root", "--module"],
                _ => ["--root"],
            },
            maxPositionals: command switch
            {
                "query" => 1,
                _ => 0,
            });

        // Only check and review take --format, so every other subcommand fails in text.
        var json = parsed.Json;

        // A usage error is reported before --help is honoured, so an unsupported --format value fails here too.
        var usageError = onlyPaths.Error ?? changedOption.Error ?? checkOptionsError ?? parsed.Error ?? parsed.FormatError;

        if (parsed.Help && usageError is null)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (usageError is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json);
        }

        var collectTimings = command == "check" && parsed.Has("--verbose") && !json;
        var openStart = collectTimings ? Stopwatch.GetTimestamp() : 0;
        var config = ConsumerRoot.Open(parsed.Value("--root"), json, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var configMs = collectTimings ? ModelBuilder.ElapsedMs(openStart, Stopwatch.GetTimestamp()) : 0;

        var root = config.Root;

        switch (command)
        {
            case "check":
            {
                // A module check reads only that module's backend projects, so a sibling
                // edit that left another module unparsable does not fail the run.
                var verbose = parsed.Has("--verbose");

                // A plain check first asks a live serve session for this root over the warm
                // IPC endpoint: the session answers from its published snapshot with the
                // exact output and exit code this command would print cold. The flags that
                // need a local build or a base comparison (--verbose timings, --since,
                // --baseline, --record-proof) never take the warm path, and when no session
                // answers the check falls through silently to the cold path below.
                if (!verbose
                    && parsed.Value("--since") is null
                    && checkOptions.BaselinePath is null
                    && !parsed.Has("--record-proof"))
                {
                    var warmArgs = new JsonObject
                    {
                        ["release"] = parsed.Has("--release"),
                        ["format"] = json ? "json" : "text",
                        ["changed"] = changedOption.Present,
                        ["changedBase"] = changedOption.Base,
                        ["module"] = parsed.Value("--module"),
                        ["tier"] = checkOptions.Tier,
                        ["brief"] = checkOptions.Brief,
                        ["groupBy"] = checkOptions.GroupBy,
                        ["noSemanticCompile"] = checkOptions.NoSemanticCompile,
                    };
                    var onlyPathArray = new JsonArray();

                    foreach (var onlyPath in onlyPaths.Paths)
                    {
                        if (JsonValue.Create(onlyPath) is JsonNode onlyPathNode)
                        {
                            onlyPathArray.Add(onlyPathNode);
                        }
                    }

                    warmArgs["onlyPaths"] = onlyPathArray;

                    if (ServeIpcServer.TryWarmCheck(config.Root, warmArgs, out var warmExit, out var warmOutput))
                    {
                        if (warmOutput.Length > 0)
                        {
                            CliHost.Out.WriteLine(warmOutput);
                        }

                        return warmExit;
                    }
                }

                // Fast pre-build stat cache: when no inputs in scope changed on disk,
                // replay the exact output and exit code without running RecordReader or Roslyn.
                string? fastCacheScopeKey = null;
                string? fastCacheSignature = null;
                if (!verbose
                    && parsed.Value("--since") is null
                    && checkOptions.BaselinePath is null
                    && !parsed.Has("--record-proof")
                    && !changedOption.Present)
                {
                    (fastCacheScopeKey, fastCacheSignature) = FastCheckCache.ComputeKeyAndSignature(
                        config,
                        parsed.Value("--module"),
                        onlyPaths.Paths,
                        parsed.Has("--release"),
                        json,
                        checkOptions.Tier,
                        checkOptions.Brief,
                        checkOptions.GroupBy,
                        checkOptions.NoSemanticCompile);

                    if (FastCheckCache.TryRead(config.Root, fastCacheScopeKey, fastCacheSignature, out var cachedExit, out var cachedOutput))
                    {
                        if (cachedOutput.Length > 0)
                        {
                            CliHost.Out.Write(cachedOutput);
                        }

                        return cachedExit;
                    }
                }

                // A baseline file demotes the findings it names, like a --since base
                // that already holds them: the check fails only on a finding the
                // baseline lacks. The file is read before the model builds, so a
                // missing or ill-shaped baseline fails fast as a usage error.
                HashSet<(string Code, string Subject, string Message, string Path, int Line)>? fileBaseline = null;
                var baselineExcludedBanned = 0;
                var baselineWaiverDates = BaselineWaiverDates(DateOnly.FromDateTime(DateTime.UtcNow));

                if (checkOptions.BaselinePath is { } baselinePath)
                {
                    string baselineText;

                    try
                    {
                        baselineText = File.ReadAllText(ModelOptions.Rooted(config, baselinePath));
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        return CommandFailure.UsageError($"Option --baseline file '{baselinePath}' could not be read.", Usage, json);
                    }

                    var (baselineKeys, baselineError) = CheckOutputFormatter.ParseBaseline(baselineText, config.Root);

                    if (baselineError is not null)
                    {
                        return CommandFailure.UsageError($"Option --baseline file '{baselinePath}' is not a baseline: {baselineError}", Usage, json);
                    }

                    // A baseline entry holds a finding the way a gap waiver does, so it never
                    // holds a lasting-banned family: those findings stay open and blocking
                    // however the baseline file names them, and the count excluded is printed.
                    (fileBaseline, baselineExcludedBanned) = ExcludeLastingBannedBaselineKeys(baselineKeys);
                }

                // The consumer pass reads only files from disk and never the model, so it
                // starts beside the model build and finishes while the checks run.
                var consumerRun = new ConsumerRun(root);
                consumerRun.Verbose = verbose;
                var consumerPass = Task.Run(consumerRun.Execute);

                // --changed scopes the checks that read a changed-file scope: the changed
                // files are the working tree diff against the base, plus untracked files,
                // and the scope is recorded on the model before any check runs.
                HashSet<string>? changedFiles = null;

                if (changedOption.Present)
                {
                    var (files, changedError) = ReviewGit.ChangedFiles(root, changedOption.Base);

                    if (files is null)
                    {
                        return CommandFailure.UsageError(changedError, Usage, json);
                    }

                    changedFiles = files;
                }

                var model = ModelBuilder.Build(
                    config,
                    parsed.Value("--module") is { Length: > 0 } readModule ? readModule : null,
                    collectTimings,
                    forSync: false,
                    noSemanticCompile: checkOptions.NoSemanticCompile,
                    changedFiles: changedFiles);

                if (onlyPaths.Paths.Count > 0 && model.OnlyModule is null)
                {
                    var (inferredModule, dotnetOnly) = InferSyncScopeFromOnlyPaths(config, onlyPaths.Paths);
                    model.SyncFilterModule = inferredModule;
                    model.SyncDotnetOnly = dotnetOnly;
                }

                if (changedFiles is not null)
                {
                    ModelBuilder.SetChangedFiles(model, changedFiles);
                }
                List<Finding> findings;
                IReadOnlyList<Finding> covered;

                try
                {
                    (findings, covered) = Collect(model, consumerRun, consumerPass, collectTimings);
                }
                catch (FailFast fail)
                {
                    return CommandFailure.Fail(fail.Message, json, fail.Code);
                }

                var timings = collectTimings ? ModelBuilder.TimingsOf(model) : null;

                if (timings is not null)
                {
                    timings.ConfigMs = configMs;
                }

                // Level R findings are prose quality for a person: model review reports them, never the check.
                // A --tier stage scopes the run to its cumulative levels instead, so stage
                // P is the one check scope that also reports level R findings.
                findings.RemoveAll(finding => !CheckOutputFormatter.InTierStage(checkOptions.Tier, finding.Tier));
                covered = covered.Where(finding => CheckOutputFormatter.InTierStage(checkOptions.Tier, finding.Tier)).ToList();

                var release = parsed.Has("--release");
                var recordProof = parsed.Has("--record-proof");
                var sinceRef = parsed.Value("--since");
                HashSet<(string Code, string Subject, string Message)>? sinceBaseline = null;
                string? baseError = null;
                var newFindings = 0;
                IReadOnlyList<Finding> breaks = [];
                IReadOnlyList<Finding> proofDrift = [];

                if (sinceRef is not null)
                {
                    if (sinceRef.Length == 0)
                    {
                        return CommandFailure.UsageError("Option --since needs a value.", Usage, json);
                    }

                    // The base is checked like the working tree, so every finding the change
                    // introduced is one the base lacks, however far its subject sits from the
                    // changed files. When the base cannot be built or checked, every finding
                    // blocks and the output says why.
                    try
                    {
                        using var checkout = DiffBase.Load(config, sinceRef);
                        var (baseStanding, _) = Collect(checkout.Model, checkout.Model.Config.Root);
                        baseStanding.RemoveAll(finding => !CheckOutputFormatter.InTierStage(checkOptions.Tier, finding.Tier));
                        sinceBaseline = baseStanding.Select(SinceKey).ToHashSet();
                        newFindings = findings.Count(finding => !sinceBaseline.Contains(SinceKey(finding)));
                        breaks = ContractBreaks.Find(checkout.Model, model);
                        proofDrift = ProofChanges.Find(checkout.Model, model);
                    }
                    catch (InvalidOperationException exception)
                    {
                        baseError = exception.Message;
                    }
                    catch (FailFast fail)
                    {
                        baseError = fail.Message;
                    }
                }

                // A finding the base already holds is existing debt: it reports with the
                // unchanged mark instead of blocking. A finding the baseline file names
                // reports with the baselined mark instead, whether it would block or
                // already reports. Without either, every finding blocks.
                if (fileBaseline is not null)
                {
                    newFindings = findings.Count(finding =>
                        !(sinceBaseline?.Contains(SinceKey(finding)) ?? false)
                        && !fileBaseline.Contains(CheckOutputFormatter.BaselineKey(finding)));
                }

                // --since break and proof-drift findings stand only inside the --tier
                // stage that holds their level, like every other finding, so a stage G
                // run never blocks on a level S break. A baseline that names one demotes
                // it like any other finding, and the new-findings count includes every
                // scoped break the base and the baseline lack.
                var scopedBreaks = breaks
                    .Where(finding => CheckOutputFormatter.InTierStage(checkOptions.Tier, finding.Tier)
                        && config.Layers.Covers(finding.Code, config.Extensions))
                    .ToList();
                var scopedProofDrift = proofDrift
                    .Where(finding => CheckOutputFormatter.InTierStage(checkOptions.Tier, finding.Tier)
                        && config.Layers.Covers(finding.Code, config.Extensions))
                    .ToList();
                newFindings += scopedBreaks.Concat(scopedProofDrift).Count(finding =>
                    !(sinceBaseline?.Contains(SinceKey(finding)) ?? false)
                    && !(fileBaseline?.Contains(CheckOutputFormatter.BaselineKey(finding)) ?? false));

                var shown = findings
                    .Select(finding => (Finding: finding, Severity: Decide(model, config, finding, release)))
                    .Select(entry => sinceBaseline is not null
                        && entry.Severity.Outcome == Outcome.Blocking
                        && sinceBaseline.Contains(SinceKey(entry.Finding))
                            ? (entry.Finding, Severity: new Severity(Outcome.Reported), Demoted: true, Baselined: false)
                            : fileBaseline is not null
                                && entry.Severity.Outcome != Outcome.Covered
                                && fileBaseline.Contains(CheckOutputFormatter.BaselineKey(entry.Finding))
                                ? (entry.Finding, Severity: entry.Severity.Outcome == Outcome.Blocking ? new Severity(Outcome.Reported) : entry.Severity, Demoted: false, Baselined: true)
                                : (entry.Finding, entry.Severity, Demoted: false, Baselined: false))
                    .ToList();

                // A breaking contract change is the point of --since, so the base
                // comparison never demotes it to reported, and a proving test changed
                // without its scenario blocks the same way. Both run only when the layer
                // claims cover their code, like every finding. A baseline that names one
                // demotes it to reported with the baselined mark.
                foreach (var scoped in scopedBreaks.Concat(scopedProofDrift))
                {
                    var severity = Decide(model, config, scoped, release);
                    var baselined = fileBaseline is not null
                        && severity.Outcome != Outcome.Covered
                        && fileBaseline.Contains(CheckOutputFormatter.BaselineKey(scoped));
                    shown.Add((scoped, baselined && severity.Outcome == Outcome.Blocking ? new Severity(Outcome.Reported) : severity, false, baselined));
                }

                // A module check prints only the findings on that module's records and files,
                // and the exit code below follows those findings alone.
                if (parsed.Value("--module") is { } onlyModule)
                {
                    if (onlyModule.Length == 0)
                    {
                        return CommandFailure.UsageError("Option --module needs a value.", Usage, json);
                    }

                    var known = KnownModules(model);

                    if (!known.Contains(onlyModule))
                    {
                        return CommandFailure.UsageError(UnknownModule(onlyModule, known), Usage, json);
                    }

                    shown = shown.Where(entry => InModule(model, config, entry.Finding, onlyModule)).ToList();
                    covered = covered.Where(finding => InModule(model, config, finding, onlyModule)).ToList();
                }

                // A scoped check prints only the findings on the named paths and their
                // records, and the exit code below follows those findings alone.
                if (onlyPaths.Paths.Count > 0)
                {
                    var roots = onlyPaths.Paths.Select(path => ModelOptions.Rooted(config, path)).ToList();
                    shown = shown.Where(entry => ModelOptions.InOnlyPaths(model, config, entry.Finding, roots)).ToList();
                    covered = covered.Where(finding => ModelOptions.InOnlyPaths(model, config, finding, roots)).ToList();
                }

                // A release drift makes every other finding suspect: the installed tool reads the project
                // against a release the project never reviewed. The drift finding prints first, so no one
                // starts fixing findings that may not apply.
                shown = shown
                    .OrderByDescending(entry => entry.Finding.Code == "release-drift")
                    .ToList();

                var incomplete = IncompleteLine(MissingReaders(config, shown), NotBlocking(shown));

                // The total spans the whole check, including any --since base
                // build and check above, so it is stamped here, not before --since.
                if (timings is not null)
                {
                    timings.TotalMs = ModelBuilder.ElapsedMs(openStart, Stopwatch.GetTimestamp());
                }

                var groups = checkOptions.GroupBy is "root-cause"
                    ? CheckOutputFormatter.GroupByRootCause(shown)
                    : null;

                StringWriter? capturedOut = fastCacheScopeKey is not null ? new StringWriter() : null;
                TextWriter checkOut = capturedOut ?? CliHost.Out;

                if (json)
                {
                    var payload = new JsonObject();

                    if (sinceRef is not null)
                    {
                        payload["scope"] = "since";
                        payload["since"] = sinceRef;

                        if (baseError is not null)
                        {
                            payload["baseError"] = baseError;
                        }
                        else
                        {
                            payload["newFindings"] = newFindings;
                        }
                    }

                    if (checkOptions.BaselinePath is not null)
                    {
                        payload["baseline"] = checkOptions.BaselinePath;
                        payload["baselineExcludedBanned"] = baselineExcludedBanned;
                        payload["baselineWaiverKind"] = BaselineWaiverKind;
                        payload["baselineCreated"] = baselineWaiverDates.Created;
                        payload["baselineExpiresOn"] = baselineWaiverDates.ExpiresOn;

                        if (baseError is null)
                        {
                            payload["newFindings"] = newFindings;
                        }
                    }

                    if (checkOptions.Tier is not null)
                    {
                        payload["tier"] = checkOptions.Tier;
                    }

                    payload["findings"] = new JsonArray([.. shown.Select(entry => (JsonNode?)AsJson(config, entry.Finding, entry.Severity, entry.Demoted, entry.Baselined, checkOptions.Brief && groups is null))]);

                    if (groups is not null)
                    {
                        payload["groups"] = new JsonArray([.. groups.Select(group => (JsonNode?)CheckOutputFormatter.GroupJson(config, group, checkOptions.Brief))]);
                    }
                    payload["covered"] = new JsonArray([.. covered.Select(finding => (JsonNode?)AsCoveredJson(config, finding, checkOptions.Brief))]);
                    payload["backendReader"] = model.BackendReaderMode;

                    if (model.SemanticUnavailableReason is { Length: > 0 } unavailable)
                    {
                        payload["backendReaderNote"] = unavailable;
                    }

                    checkOut.WriteLine(CliJson.Serialize(payload));
                }
                else
                {
                    if (sinceRef is not null)
                    {
                        checkOut.WriteLine(baseError is not null
                            ? $"Since {sinceRef}: {Stopped(baseError)} {(fileBaseline is not null ? "Every finding not in the baseline blocks." : "Every finding blocks.")}"
                            : $"Since {sinceRef}: {newFindings} new findings.");
                    }

                    if (checkOptions.BaselinePath is not null)
                    {
                        checkOut.WriteLine($"Baseline {checkOptions.BaselinePath}: {newFindings} new findings, {shown.Count(entry => entry.Baselined)} baselined. Excluded {baselineExcludedBanned} lasting-banned findings from the baseline (baseline waivers: kind {BaselineWaiverKind}, created {baselineWaiverDates.Created}, expiresOn {baselineWaiverDates.ExpiresOn}).");
                    }

                    // Each finding prints once. The open blocking findings come first, so the lines
                    // that fail the run lead the output however many reported findings follow.
                    var blocking = shown.Where(entry => entry.Severity.Outcome == Outcome.Blocking).ToList();

                    if (groups is { Count: > 0 })
                    {
                        checkOut.WriteLine("Findings by root cause:");

                        foreach (var group in groups)
                        {
                            foreach (var line in CheckOutputFormatter.GroupTextLines(config, group, checkOptions.Brief))
                            {
                                checkOut.WriteLine(line);
                            }
                        }
                    }
                    else if (groups is null)
                    {
                        foreach (var entry in shown.Where(entry => entry.Severity.Outcome == Outcome.Blocking)
                                     .Concat(shown.Where(entry => entry.Severity.Outcome != Outcome.Blocking)))
                        {
                            checkOut.WriteLine(FindingLine(config, entry.Finding, entry.Demoted, entry.Baselined));

                            if (checkOptions.Brief)
                            {
                                checkOut.WriteLine(CheckOutputFormatter.BriefText(config, entry.Finding));
                            }
                        }
                    }

                    foreach (var finding in covered)
                    {
                        checkOut.WriteLine($"{PathText.Relative(config.Root, finding.Path)}:{finding.Line} [covered {finding.Tier}] [{finding.Code}] {finding.Message}");

                        if (checkOptions.Brief)
                        {
                            checkOut.WriteLine(CheckOutputFormatter.BriefText(config, finding));
                        }
                    }

                    if (groups is null && shown.Count > 0)
                    {
                        checkOut.WriteLine();
                        checkOut.WriteLine("Findings by code:");

                        foreach (var group in shown
                            .GroupBy(entry => (entry.Finding.Code, entry.Finding.Tier))
                            .Select(group => (group.Key.Code, group.Key.Tier, Count: group.Count()))
                            .OrderBy(group => LevelRank(group.Tier))
                            .ThenByDescending(group => group.Count)
                            .ThenBy(group => group.Code, StringComparer.Ordinal))
                        {
                            checkOut.WriteLine($"  {group.Count,6}  {group.Code} (level {group.Tier})");
                        }
                    }

                    checkOut.WriteLine(model.BackendSemantics is { } semantics
                        ? $"Backend reader: {model.BackendReaderMode} ({semantics.ReferenceSummary})."
                        : model.SemanticUnavailableReason is { Length: > 0 } reason
                            ? $"Backend reader: {model.BackendReaderMode} (semantic unavailable: {reason})."
                            : $"Backend reader: {model.BackendReaderMode}.");
                    checkOut.WriteLine($"{shown.Count} findings, {blocking.Count} blocking, {covered.Count} covered.");

                    if (incomplete is not null)
                    {
                        checkOut.WriteLine(incomplete);
                    }

                    if (verbose && timings is not null)
                    {
                        foreach (var line in TimingLines(timings))
                        {
                            checkOut.WriteLine(line);
                        }
                    }
                }

                // The check writes the proof ledger only on --record-proof, after the
                // findings are printed: a plain check reads the project and writes nothing.
                if (recordProof)
                {
                    model.Ledger.Save(config);
                }

                var exitCode = shown.Any(entry => entry.Severity.Outcome == Outcome.Blocking)
                    ? 1
                    : (incomplete is not null ? 3 : 0);

                if (capturedOut is not null && fastCacheScopeKey is not null && fastCacheSignature is not null)
                {
                    var rendered = capturedOut.ToString();
                    if (rendered.Length > 0)
                    {
                        CliHost.Out.Write(rendered);
                    }

                    FastCheckCache.Write(config.Root, fastCacheScopeKey, fastCacheSignature, exitCode, rendered);
                }

                return exitCode;
            }

            case "review":
            {
                var intentOnly = parsed.Has("--intent");
                var model = ModelBuilder.Build(config);
                var intentAdvisories = LiteSpec.Cli.Model.Checks.Review.IntentProvenanceReview.Evaluate(model, root)
                    .Select(advisory => (advisory.Id, advisory.File, advisory.Reason))
                    .ToList();

                if (intentOnly)
                {
                    if (json)
                    {
                        var payload = new JsonObject
                        {
                            ["intentProvenance"] = IntentProvenanceJson(intentAdvisories),
                        };

                        CliHost.Out.WriteLine(CliJson.Serialize(payload));
                    }
                    else
                    {
                        CliHost.Out.WriteLine($"Intent provenance advisories ({intentAdvisories.Count}):");

                        foreach (var advisory in intentAdvisories)
                        {
                            CliHost.Out.WriteLine($"- {advisory.File} [{advisory.Id}] {advisory.Reason}");
                        }

                        CliHost.Out.WriteLine($"{intentAdvisories.Count} intent provenance advisories, 0 blocking.");
                    }

                    return 0;
                }

                List<Finding> findings;
                IReadOnlyList<Finding> covered;

                try
                {
                    (findings, covered) = Collect(model, root);
                }
                catch (FailFast fail)
                {
                    return CommandFailure.Fail(fail.Message, json, fail.Code);
                }

                // Review reports the level R findings the check sets aside: prose quality only a person can weigh.
                var shown = findings
                    .Where(finding => finding.Tier == "R")
                    .Select(finding => (Finding: finding, Severity: Decide(model, config, finding, release: false)))
                    .ToList();
                covered = covered.Where(finding => finding.Tier == "R").ToList();

                if (json)
                {
                    var payload = new JsonObject
                    {
                        ["findings"] = new JsonArray([.. shown.Select(entry => (JsonNode?)AsJson(config, entry.Finding, entry.Severity))]),
                        ["covered"] = new JsonArray([.. covered.Select(finding => (JsonNode?)AsCoveredJson(config, finding))]),
                        ["intentProvenance"] = IntentProvenanceJson(intentAdvisories),
                    };

                    CliHost.Out.WriteLine(CliJson.Serialize(payload));
                }
                else
                {
                    foreach (var entry in shown)
                    {
                        CliHost.Out.WriteLine(FindingLine(config, entry.Finding, false));
                    }

                    foreach (var finding in covered)
                    {
                        CliHost.Out.WriteLine($"{PathText.Relative(config.Root, finding.Path)}:{finding.Line} [covered {finding.Tier}] [{finding.Code}] {finding.Message}");
                    }

                    if (shown.Count > 0)
                    {
                        CliHost.Out.WriteLine();
                        CliHost.Out.WriteLine("Findings by code:");

                        foreach (var group in shown
                            .GroupBy(entry => (entry.Finding.Code, entry.Finding.Tier))
                            .Select(group => (group.Key.Code, group.Key.Tier, Count: group.Count()))
                            .OrderBy(group => LevelRank(group.Tier))
                            .ThenByDescending(group => group.Count)
                            .ThenBy(group => group.Code, StringComparer.Ordinal))
                        {
                            CliHost.Out.WriteLine($"  {group.Count,6}  {group.Code} (level {group.Tier})");
                        }
                    }

                    CliHost.Out.WriteLine($"{shown.Count} findings, 0 blocking, {covered.Count} covered.");
                }

                // Review never blocks: its findings are prose quality for a person, not defects.
                return 0;
            }

            case "format":
            {
                var check = parsed.Has("--check");
                var (changed, invalid) = RecordFormatter.Format(config, check);

                foreach (var file in invalid)
                {
                    CliHost.Error.WriteLine($"{file}: does not parse.");
                }

                foreach (var file in changed)
                {
                    CliHost.Out.WriteLine(file);
                }

                if (check)
                {
                    CliHost.Out.WriteLine($"{changed.Count} files would change.");
                }
                else
                {
                    CliHost.Out.WriteLine($"{changed.Count} files rewritten.");
                }

                if (invalid.Count > 0)
                {
                    return 2;
                }

                return check && changed.Count > 0 ? 1 : 0;
            }

            case "render":
            {
                var model = ModelBuilder.Build(config);

                // A rendered identifier list must never be quietly short: when a record file
                // does not parse, render writes nothing and names each invalid file instead.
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

                // Render writes the derived record outputs: fenced regions in
                // explanation files and the records file each web frontend imports.
                // Consumer AGENTS.md and .agents/rules/ are owned exclusively by litespec sync.
                var changed = GeneratedRegions.Render(model)
                    .Concat(FrontendRecords.Write(model))
                    .ToList();

                foreach (var file in changed)
                {
                    CliHost.Out.WriteLine(file);
                }

                CliHost.Out.WriteLine($"{changed.Count} files rewritten.");
                return 0;
            }

            case "query":
            {
                var search = parsed.Value("--search");
                var list = parsed.Value("--list");
                var queryModule = parsed.Value("--module");
                var modes = parsed.Positionals.Count + (search is null ? 0 : 1) + (list is null ? 0 : 1);

                if (modes == 0)
                {
                    return CommandFailure.UsageError("Query needs an id, --search <text> or --list <type>.", Usage, json);
                }

                if (modes > 1)
                {
                    return CommandFailure.UsageError("Query takes one of <id>, --search <text> or --list <type>.", Usage, json);
                }

                if (search is not null && search.Length == 0)
                {
                    return CommandFailure.UsageError("Option --search needs a value.", Usage, json);
                }

                if (list is not null && list.Length == 0)
                {
                    return CommandFailure.UsageError("Option --list needs a value.", Usage, json);
                }

                if (queryModule is not null && list is null)
                {
                    return CommandFailure.UsageError("Option --module needs --list.", Usage, json);
                }

                if (queryModule is not null && queryModule.Length == 0)
                {
                    return CommandFailure.UsageError("Option --module needs a value.", Usage, json);
                }

                var model = ModelBuilder.Build(config);

                if (search is not null)
                {
                    foreach (var record in RecordQuery.Search(model, search))
                    {
                        CliHost.Out.WriteLine(RecordQuery.Line(model, record));
                    }

                    return 0;
                }

                if (list is not null)
                {
                    if (!RecordTypes.All.Contains(list))
                    {
                        return CommandFailure.UsageError(
                            $"Unknown record type '{list}'. Use one of: {string.Join(", ", RecordTypes.All.OrderBy(name => name, StringComparer.Ordinal))}.",
                            Usage,
                            json);
                    }

                    if (queryModule is not null)
                    {
                        var known = KnownModules(model);

                        if (!known.Contains(queryModule))
                        {
                            return CommandFailure.UsageError(UnknownModule(queryModule, known), Usage, json);
                        }
                    }

                    foreach (var record in RecordQuery.List(model, list, queryModule))
                    {
                        CliHost.Out.WriteLine(RecordQuery.Line(model, record));
                    }

                    return 0;
                }

                var id = parsed.Positionals[0];
                var answer = RecordQuery.Query(model, id);

                if (answer is null)
                {
                    return CommandFailure.Fail($"No record holds '{id}'.", json, 1);
                }

                CliHost.Out.WriteLine(answer);
                return 0;
            }

            case "edges":
            {
                var edgeModule = parsed.Value("--module");

                if (edgeModule is not null && edgeModule.Length == 0)
                {
                    return CommandFailure.UsageError("Option --module needs a value.", Usage, json);
                }

                var model = ModelBuilder.Build(config);

                if (edgeModule is not null)
                {
                    var known = KnownModules(model);

                    if (!known.Contains(edgeModule))
                    {
                        return CommandFailure.UsageError(UnknownModule(edgeModule, known), Usage, json);
                    }
                }

                foreach (var line in ModelEdges.Lines(model, edgeModule))
                {
                    CliHost.Out.WriteLine(line);
                }

                return 0;
            }

            default:
                return CommandFailure.UsageError($"Unknown command '{command}'.", Usage, json);
        }
    }

    /// <summary>
    ///     Collects a project's findings that its layer claims cover: the model checks, then the consumer
    ///     pass, which reads the project file, the record pages, the glossary and the controlled UI into the same
    ///     finding shape. <c>model check</c>, <c>model review</c> and the book all take their findings here, so they hold the same
    ///     claim filter and the same severity rule.
    /// </summary>
    /// <param name="model">The built project model to check.</param>
    /// <param name="root">The absolute consumer root the consumer pass reads.</param>
    /// <param name="verbose">Whether schema errors list every rejected shape instead of the selected one.</param>
    /// <param name="collectTimings">Whether check timings are recorded on the model's timings. Timings are collected only when they will be printed, so every other caller passes false and pays no timing cost.</param>
    /// <returns>The standing findings, consumer findings included, and the covered findings.</returns>
    /// <exception cref="FailFast">The consumer pass stopped the run with its own exit code.</exception>
    internal static (List<Finding> Findings, IReadOnlyList<Finding> Covered) Collect(ProjectModel model, string root, bool verbose = false, bool collectTimings = false)
    {
        // The consumer pass reads the project from disk and not the model, so it runs beside the checks.
        var consumerRun = new ConsumerRun(root);
        consumerRun.Verbose = verbose;
        var consumerPass = Task.Run(consumerRun.Execute);

        return Collect(model, consumerRun, consumerPass, collectTimings);
    }

    /// <summary>
    ///     Collects a project's findings when the consumer pass is already running: the model checks run
    ///     first, then the pass is awaited and its findings join in pass order. Awaiting with
    ///     <see cref="Task.GetAwaiter"/> rethrows a <see cref="FailFast"/> from the pass unchanged.
    /// </summary>
    /// <param name="model">The built project model to check.</param>
    /// <param name="consumerRun">The consumer pass state, already executing.</param>
    /// <param name="consumerPass">The running consumer pass.</param>
    /// <param name="collectTimings">Whether check timings are recorded on the model's timings.</param>
    /// <returns>The standing findings, consumer findings included, and the covered findings.</returns>
    /// <exception cref="FailFast">The consumer pass stopped the run with its own exit code.</exception>
    internal static (List<Finding> Findings, IReadOnlyList<Finding> Covered) Collect(ProjectModel model, ConsumerRun consumerRun, Task consumerPass, bool collectTimings = false)
    {
        var (modelFindings, covered) = Checker.Check(model, collectTimings);
        var findings = modelFindings.ToList();

        consumerPass.GetAwaiter().GetResult();
        findings.AddRange(consumerRun.Errors);

        // Consumer findings take the same claim filter as the model findings, so a project
        // claims the same part of the contract in both passes.
        findings.RemoveAll(finding => !model.Config.Layers.Covers(finding.Code, model.Config.Extensions));

        return (findings, covered);
    }

    /// <summary>
    ///     Renders one plain check from a warm snapshot's published findings, in the exact
    ///     text or JSON and with the exact exit code the cold check path prints for the
    ///     same options. The snapshot findings are copied before the tier, module and
    ///     only-paths filters run, so the published snapshot is never mutated. A module
    ///     the model does not declare, an empty module name, an unknown tier stage or an
    ///     unknown grouping answers false, and the caller falls back to the cold path,
    ///     which reports the usage error itself.
    /// </summary>
    /// <param name="config">The consumer configuration the snapshot was built from.</param>
    /// <param name="model">The built project model of the snapshot generation.</param>
    /// <param name="warmFindings">The open findings of the snapshot generation.</param>
    /// <param name="warmCovered">The findings waivers cover in the snapshot generation.</param>
    /// <param name="release">Whether release readiness makes reported findings block.</param>
    /// <param name="json">Whether the output is the JSON payload rather than the printed lines.</param>
    /// <param name="module">The module name to keep, or null for every module.</param>
    /// <param name="onlyPaths">The paths the caller named with <c>--only-paths</c>, as written.</param>
    /// <param name="tier">The tier stage named by <c>--tier</c>, or null for the default check scope.</param>
    /// <param name="brief">Whether repair packets attach to each group or finding.</param>
    /// <param name="groupBy">The grouping mode named by <c>--group-by</c>, or null for the plain listing.</param>
    /// <param name="exitCode">The exit code the cold check would return, when this method answers true.</param>
    /// <param name="output">The exact output text without its final newline, when this method answers true.</param>
    /// <returns>True when the warm findings rendered the check; false when the caller must run the cold path.</returns>
    internal static bool TryWarmCheckOutput(
        ConsumerConfig config,
        ProjectModel model,
        IReadOnlyList<Finding> warmFindings,
        IReadOnlyList<Finding> warmCovered,
        bool release,
        bool json,
        string? module,
        IReadOnlyList<string> onlyPaths,
        string? tier,
        bool brief,
        string? groupBy,
        out int exitCode,
        out string output)
    {
        exitCode = 2;
        output = "";

        if ((tier is not null && tier is not ("G" or "S" or "P"))
            || (groupBy is not null && groupBy is not "root-cause"))
        {
            return false;
        }

        var findings = warmFindings.ToList();
        var covered = warmCovered.ToList();

        findings.RemoveAll(finding => !CheckOutputFormatter.InTierStage(tier, finding.Tier));
        covered = covered.Where(finding => CheckOutputFormatter.InTierStage(tier, finding.Tier)).ToList();

        var shown = findings
            .Select(finding => (Finding: finding, Severity: Decide(model, config, finding, release), Demoted: false, Baselined: false))
            .ToList();

        if (module is not null)
        {
            if (module.Length == 0)
            {
                return false;
            }

            var known = KnownModules(model);

            if (!known.Contains(module))
            {
                return false;
            }

            shown = shown.Where(entry => InModule(model, config, entry.Finding, module)).ToList();
            covered = covered.Where(finding => InModule(model, config, finding, module)).ToList();
        }

        if (onlyPaths.Count > 0)
        {
            var roots = onlyPaths.Select(path => ModelOptions.Rooted(config, path)).ToList();
            shown = shown.Where(entry => ModelOptions.InOnlyPaths(model, config, entry.Finding, roots)).ToList();
            covered = covered.Where(finding => ModelOptions.InOnlyPaths(model, config, finding, roots)).ToList();
        }

        shown = shown
            .OrderByDescending(entry => entry.Finding.Code == "release-drift")
            .ToList();

        var incomplete = IncompleteLine(MissingReaders(config, shown), NotBlocking(shown));
        var groups = groupBy is "root-cause"
            ? CheckOutputFormatter.GroupByRootCause(shown)
            : null;

        if (json)
        {
            var payload = new JsonObject();

            if (tier is not null)
            {
                payload["tier"] = tier;
            }

            payload["findings"] = new JsonArray([.. shown.Select(entry => (JsonNode?)AsJson(config, entry.Finding, entry.Severity, entry.Demoted, entry.Baselined, brief && groups is null))]);

            if (groups is not null)
            {
                payload["groups"] = new JsonArray([.. groups.Select(group => (JsonNode?)CheckOutputFormatter.GroupJson(config, group, brief))]);
            }

            payload["covered"] = new JsonArray([.. covered.Select(finding => (JsonNode?)AsCoveredJson(config, finding, brief))]);
            payload["backendReader"] = model.BackendReaderMode;

            if (model.SemanticUnavailableReason is { Length: > 0 } unavailable)
            {
                payload["backendReaderNote"] = unavailable;
            }

            output = CliJson.Serialize(payload);
        }
        else
        {
            var lines = new List<string>();
            var blocking = shown.Where(entry => entry.Severity.Outcome == Outcome.Blocking).ToList();

            if (groups is { Count: > 0 })
            {
                lines.Add("Findings by root cause:");

                foreach (var group in groups)
                {
                    lines.AddRange(CheckOutputFormatter.GroupTextLines(config, group, brief));
                }
            }
            else if (groups is null)
            {
                foreach (var entry in shown.Where(entry => entry.Severity.Outcome == Outcome.Blocking)
                             .Concat(shown.Where(entry => entry.Severity.Outcome != Outcome.Blocking)))
                {
                    lines.Add(FindingLine(config, entry.Finding, entry.Demoted, entry.Baselined));

                    if (brief)
                    {
                        lines.Add(CheckOutputFormatter.BriefText(config, entry.Finding));
                    }
                }
            }

            foreach (var finding in covered)
            {
                lines.Add($"{PathText.Relative(config.Root, finding.Path)}:{finding.Line} [covered {finding.Tier}] [{finding.Code}] {finding.Message}");

                if (brief)
                {
                    lines.Add(CheckOutputFormatter.BriefText(config, finding));
                }
            }

            if (groups is null && shown.Count > 0)
            {
                lines.Add("");
                lines.Add("Findings by code:");

                foreach (var group in shown
                    .GroupBy(entry => (entry.Finding.Code, entry.Finding.Tier))
                    .Select(group => (group.Key.Code, group.Key.Tier, Count: group.Count()))
                    .OrderBy(group => LevelRank(group.Tier))
                    .ThenByDescending(group => group.Count)
                    .ThenBy(group => group.Code, StringComparer.Ordinal))
                {
                    lines.Add($"  {group.Count,6}  {group.Code} (level {group.Tier})");
                }
            }

            lines.Add(model.BackendSemantics is { } semantics
                ? $"Backend reader: {model.BackendReaderMode} ({semantics.ReferenceSummary})."
                : model.SemanticUnavailableReason is { Length: > 0 } reason
                    ? $"Backend reader: {model.BackendReaderMode} (semantic unavailable: {reason})."
                    : $"Backend reader: {model.BackendReaderMode}.");
            lines.Add($"{shown.Count} findings, {blocking.Count} blocking, {covered.Count} covered.");

            if (incomplete is not null)
            {
                lines.Add(incomplete);
            }

            output = string.Join(Environment.NewLine, lines);
        }

        exitCode = shown.Any(entry => entry.Severity.Outcome == Outcome.Blocking)
            ? 1
            : incomplete is not null ? 3 : 0;
        return true;
    }

    /// <summary>Every module the model holds: each declared module and each module folder holding records.</summary>
    /// <param name="model">The built project model holding the module records.</param>
    /// <returns>The declared and folder module names.</returns>
    static HashSet<string> KnownModules(ProjectModel model)
    {
        var known = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record is { Type: RecordTypes.Module, Derived: false }
                && Identifiers.TrySplit(record.Id, out _, out _, out var name)
                && name.Length > 0)
            {
                known.Add(name);
            }

            if (!record.Derived && record.Module is { Length: > 0 } folder)
            {
                known.Add(folder);
            }
        }

        return known;
    }

    /// <summary>The usage error for a module name the project declares no module for.</summary>
    /// <param name="module">The unknown module name.</param>
    /// <param name="known">The declared module names.</param>
    /// <returns>The usage error message.</returns>
    static string UnknownModule(string module, HashSet<string> known) =>
        known.Count == 0
            ? $"Unknown module '{module}': this project declares no modules."
            : $"Unknown module '{module}'. Use one of: {string.Join(", ", known.OrderBy(name => name, StringComparer.Ordinal))}.";

    /// <summary>Whether the finding reports a file that does not parse, rather than one that parses but holds no valid record.</summary>
    /// <param name="finding">The finding to test.</param>
    /// <returns>True when the finding reports a record, document, or glossary file that does not parse.</returns>
    static bool IsParseFailure(Finding finding) =>
        finding.Message.Contains("could not be read", StringComparison.Ordinal)
        || finding.Message.StartsWith("The glossary is not YAML", StringComparison.Ordinal);

    /// <summary>Whether the finding belongs to the module: its subject record's module, else its record file's module folder, else its code file's module folder.</summary>
    /// <param name="model">The built project model resolving the finding subject.</param>
    /// <param name="config">The consumer configuration holding the record roots.</param>
    /// <param name="finding">The finding to test.</param>
    /// <param name="module">The module name to keep.</param>
    /// <returns>True when the finding sits on the module's records or files.</returns>
    static bool InModule(ProjectModel model, ConsumerConfig config, Finding finding, string module)
    {
        if (finding.Subject is not null
            && model.ById.TryGetValue(Identifiers.BaseId(finding.Subject), out var record)
            && record.Module is not null)
        {
            return module.Equals(record.Module, StringComparison.Ordinal);
        }

        if (RecordPlacement.ModuleOf(finding.Path, config) is { } recordModule)
        {
            return module.Equals(recordModule, StringComparison.Ordinal);
        }

        // A code finding carries no record subject: the module layout names its module folder.
        if (SourceRoots.ModulePath(config, finding.Path) is { } segments && segments.Length > 0)
        {
            return SameModuleName(segments[0], module);
        }

        return false;
    }

    /// <summary>Infers a single module filter and whether only backend targets apply from <c>--only-paths</c>.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="paths">The <c>--only-paths</c> arguments.</param>
    /// <returns>The single inferred module name (or null) and whether every path sits outside frontend roots.</returns>
    private static (string? Module, bool DotnetOnly) InferSyncScopeFromOnlyPaths(ConsumerConfig config, IReadOnlyList<string> paths)
    {
        string? singleModule = null;
        var allSameModule = true;
        var allBackend = true;

        foreach (var path in paths)
        {
            var rooted = ModelOptions.Rooted(config, path);
            var recordModule = LiteSpec.Cli.Model.Records.RecordPlacement.ModuleOf(rooted, config);
            var codeModule = Readers.Dotnet.SourceRoots.ModulePath(config, rooted) is { Length: > 0 } segments
                ? LiteSpec.Model.Naming.Kebab(segments[0])
                : null;
            var pathModule = recordModule ?? codeModule;

            if (pathModule is null)
            {
                allSameModule = false;
            }
            else if (singleModule is null)
            {
                singleModule = pathModule;
            }
            else if (!ModelOptions.ModuleMatches(singleModule, pathModule))
            {
                allSameModule = false;
            }

            if (IsUnderFrontendRoot(config, rooted))
            {
                allBackend = false;
            }
        }

        return (allSameModule ? singleModule : null, allBackend);
    }

    /// <summary>Whether <paramref name="fullPath"/> sits under any configured frontend root.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="fullPath">The rooted path under test.</param>
    /// <returns>True when the path sits inside or equals a frontend root.</returns>
    private static bool IsUnderFrontendRoot(ConsumerConfig config, string fullPath)
    {
        foreach (var frontend in config.Frontends)
        {
            var root = Path.GetFullPath(frontend.Path);
            var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
            if (fullPath.Equals(root, StringComparison.OrdinalIgnoreCase)
                || fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a code module folder and a record module name spell one module: case, hyphens and underscores ignored.</summary>
    /// <param name="folder">The module folder name as written on disk.</param>
    /// <param name="name">The module name the check keeps.</param>
    /// <returns>True when both names agree with case, hyphens and underscores ignored; otherwise false.</returns>
    static bool SameModuleName(string folder, string name) =>
        ModelOptions.ModuleMatches(folder, name);

    /// <summary>
    ///     Decides one finding's severity from its tier and the qualification
    ///     of the reader that produced it: TypeScript findings take the
    ///     handshake qualification, Roslyn findings stay qualified, and a finding
    ///     with no reader is qualified. At release the release-readiness findings
    ///     block instead of reporting.
    /// </summary>
    /// <param name="model">The built project model the finding belongs to.</param>
    /// <param name="config">The consumer configuration of the project.</param>
    /// <param name="finding">The finding to decide.</param>
    /// <param name="release">Whether release readiness makes reported findings block.</param>
    /// <returns>The severity of the finding under the release flag.</returns>
    internal static Severity Decide(ProjectModel model, ConsumerConfig config, Finding finding, bool release)
    {
        var severity = Severity.Of(
            finding,
            (finding.Code == "reader-missing" && config.IsContinuousIntegration) || finding.Reader switch
            {
                Finding.TypeScriptReader => model.TypeScriptQualified,
                Finding.RoslynReader => true,
                _ => true,
            });

        if (!release && finding.Code == "semantic-read-degraded" && severity.Outcome == Outcome.Blocking)
        {
            return new Severity(Outcome.Reported);
        }

        return release && severity.Outcome != Outcome.Covered && IsReleaseReadiness(finding)
            ? new Severity(Outcome.Blocking)
            : severity;
    }

    /// <summary>
    ///     Whether the finding gates a release: a reader missing for a claimed layer or a degraded semantic read. A
    ///     waiver with an expiry parks it before it reaches this decision, so a covered finding never gates.
    /// </summary>
    /// <param name="finding">The finding to test.</param>
    /// <returns>True when the finding gates a release.</returns>
    static bool IsReleaseReadiness(Finding finding) =>
        finding.Code is "reader-missing" or "semantic-read-degraded";

    /// <summary>The identity a <c>--since</c> run matches a finding on: its code, subject and message, never its line.</summary>
    /// <param name="finding">The finding whose identity is wanted.</param>
    /// <returns>The code, subject and message the base comparison matches.</returns>
    internal static (string Code, string Subject, string Message) SinceKey(Finding finding) =>
        (finding.Code, finding.Subject ?? "", finding.Message);

    /// <summary>The frontends the run could not read: each distinct frontend a <c>reader-missing</c> finding names by path, in name order.</summary>
    /// <param name="config">The consumer configuration holding the declared frontends.</param>
    /// <param name="shown">The findings the run shows, with their decided severities.</param>
    /// <returns>The distinct unread frontend names in name order.</returns>
    static IReadOnlyList<string> MissingReaders(ConsumerConfig config, IReadOnlyList<(Finding Finding, Severity Severity, bool Demoted, bool Baselined)> shown)
    {
        var missing = shown
            .Select(entry => entry.Finding)
            .Where(finding => finding.Code == "reader-missing")
            .Select(finding => finding.Path)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return [.. config.Frontends
            .Where(frontend => missing.Contains(frontend.Path))
            .Select(frontend => frontend.Name)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)];
    }

    /// <summary>How many shown level S findings report instead of blocking, setting the <c>--since</c> unchanged and <c>--baseline</c> baselined findings aside.</summary>
    /// <param name="shown">The findings the run shows, with their decided severities.</param>
    /// <returns>The level S reported findings the missing readers held back.</returns>
    static int NotBlocking(IReadOnlyList<(Finding Finding, Severity Severity, bool Demoted, bool Baselined)> shown) =>
        shown.Count(entry => entry.Finding.Tier == "S"
            && entry.Severity.Outcome == Outcome.Reported
            && !entry.Demoted
            && !entry.Baselined);

    /// <summary>The last line a check prints when a frontend reader was missing, or null when every reader ran.</summary>
    /// <param name="frontends">The unread frontend names in name order.</param>
    /// <param name="waiting">How many level S findings report instead of blocking.</param>
    /// <returns>The incomplete line with one clause per frontend, or null when no frontend is unread.</returns>
    internal static string? IncompleteLine(IReadOnlyList<string> frontends, int waiting) =>
        frontends.Count == 0
            ? null
            : "inspection incomplete: " + string.Join("; ", frontends.Select(name => $"reader for {name} missing, {waiting} findings not blocking"));

    /// <summary>The reason as one trimmed sentence ending with a stop.</summary>
    /// <param name="reason">The base failure reason.</param>
    /// <returns>The trimmed reason ending with a stop.</returns>
    static string Stopped(string reason)
    {
        var trimmed = reason.Trim();

        if (trimmed.Length == 0)
        {
            return "The base could not be checked.";
        }

        return trimmed.EndsWith('.') || trimmed.EndsWith('!') || trimmed.EndsWith('?') ? trimmed : trimmed + ".";
    }

    /// <summary>The Timings block lines for a verbose check: each load phase, the compute phase, the checks makespan, the total, and the eight slowest checks by wall time under parallel load.</summary>
    /// <param name="timings">The model timings recorded for the run.</param>
    /// <returns>The lines to print after the findings summary.</returns>
    static IReadOnlyList<string> TimingLines(ModelBuilder.ModelTimings timings) =>
    [
        "Timings:",
        $"  config: {timings.ConfigMs} ms",
        $"  records: {timings.RecordsMs} ms",
        $"  backend: {timings.BackendMs} ms",
        $"  frontend: {timings.FrontendMs} ms",
        $"  otherReaders: {timings.OtherReadersMs} ms",
        $"  compute: {timings.ComputeMs} ms",
        $"  checks: {timings.ChecksMs} ms",
        $"  total: {timings.Total} ms",
        "  slowest checks:",
        .. timings.SlowestChecks.Select(check => $"    {check.Name}: {check.Milliseconds} ms"),
        "  slowest checks are wall time under parallel load; checks is the parallel makespan.",
    ];

    /// <summary>One finding's printed line: its path, line, level, code and message.</summary>
    /// <param name="config">The consumer configuration, for the relative path.</param>
    /// <param name="finding">The finding to print.</param>
    /// <param name="demoted">Whether <c>--since</c> demoted the finding as unchanged.</param>
    /// <param name="baselined">Whether <c>--baseline</c> demoted the finding as baselined.</param>
    /// <returns>The printed line for the finding.</returns>
    static string FindingLine(ConsumerConfig config, Finding finding, bool demoted, bool baselined = false) =>
        $"{PathText.Relative(config.Root, finding.Path)}:{finding.Line} [{LevelLabel(finding, demoted, baselined)}] [{finding.Code}] {finding.Message}";

    /// <summary>The sort rank of a level: G first, then S, then R.</summary>
    /// <param name="level">The level letter: G, S or R.</param>
    /// <returns>The sort rank, 0 for G, 1 for S, 2 for R and 3 for anything else.</returns>
    static int LevelRank(string level) => level switch
    {
        "G" => 0,
        "S" => 1,
        "R" => 2,
        _ => 3,
    };

    /// <summary>The waiver kind every baseline entry holds as: a baseline demotes a finding for a dated span only, never without an expiry date.</summary>
    internal const string BaselineWaiverKind = "gap";

    /// <summary>The created and expiry dates a baseline waiver holds: created today, expiring <see cref="Suppression.MaximumBannedFamilyGapDays" /> days after today, the longest span a gap waiver on a lasting-banned family may run.</summary>
    /// <param name="today">Today's date, the created date every baseline waiver states.</param>
    /// <returns>The baseline waiver created and expiry dates, each in year-month-day form.</returns>
    internal static (string Created, string ExpiresOn) BaselineWaiverDates(DateOnly today) =>
        (
            today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            today.AddDays(Suppression.MaximumBannedFamilyGapDays).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    /// <summary>
    ///     The baseline keys left after the lasting-banned families are taken out, with the
    ///     count taken out: a baseline entry holds its finding the way a gap waiver does, and
    ///     no gap waiver holds a family <see cref="Suppression.IsLastingBanned(string?)" />
    ///     bans, so those findings stay open and blocking however a baseline file names them.
    /// </summary>
    /// <param name="keys">Every baseline key the baseline file named.</param>
    /// <returns>The keys kept and how many lasting-banned keys were excluded.</returns>
    internal static (HashSet<(string Code, string Subject, string Message, string Path, int Line)> Keys, int ExcludedBanned) ExcludeLastingBannedBaselineKeys(
        HashSet<(string Code, string Subject, string Message, string Path, int Line)> keys)
    {
        var kept = keys
            .Where(key => !Suppression.IsLastingBanned(key.Code))
            .ToHashSet();

        return (kept, keys.Count - kept.Count);
    }

    /// <summary>The printed level: the level, plus unchanged when <c>--since</c> demoted the finding.</summary>
    /// <param name="finding">The finding whose level is printed.</param>
    /// <param name="demoted">Whether <c>--since</c> demoted the finding as unchanged.</param>
    /// <param name="baselined">Whether <c>--baseline</c> demoted the finding as baselined.</param>
    /// <returns>The level, with unchanged or baselined appended when the finding is demoted.</returns>
    static string LevelLabel(Finding finding, bool demoted, bool baselined = false) =>
        demoted ? finding.Tier + " unchanged" : baselined ? finding.Tier + " baselined" : finding.Tier;

    /// <summary>The JSON name of a finding outcome: blocking, reported or covered.</summary>
    /// <param name="outcome">The outcome to name.</param>
    /// <returns>The lower-case outcome name.</returns>
    static string OutcomeName(Outcome outcome) => outcome.ToString().ToLowerInvariant();

    /// <summary>One standing finding as its JSON object, the shape every JSON finding list writes.</summary>
    /// <param name="config">The consumer configuration, for the relative path.</param>
    /// <param name="finding">The finding to project.</param>
    /// <param name="severity">The decided outcome of the finding.</param>
    /// <param name="demoted">Whether <c>--since</c> demoted the finding as unchanged.</param>
    /// <param name="baselined">Whether <c>--baseline</c> demoted the finding as baselined.</param>
    /// <param name="brief">Whether the repair packet is attached to the finding.</param>
    /// <returns>The JSON object for the finding.</returns>
    internal static JsonObject AsJson(ConsumerConfig config, Finding finding, Severity severity, bool demoted = false, bool baselined = false, bool brief = false)
    {
        var payload = new JsonObject
        {
            ["code"] = finding.Code,
            ["level"] = finding.Tier,
            ["outcome"] = OutcomeName(severity.Outcome),
            ["reason"] = demoted ? "unchanged" : baselined ? "baseline" : null,
            ["message"] = finding.Message,
            ["path"] = PathText.Relative(config.Root, finding.Path),
            ["line"] = finding.Line,
            ["subject"] = finding.Subject,
        };

        if (brief)
        {
            payload["repair"] = CheckOutputFormatter.RepairJson(config, finding);
        }

        return payload;
    }

    /// <summary>One covered finding as its JSON object, the shape every JSON covered list writes.</summary>
    /// <param name="config">The consumer configuration, for the relative path.</param>
    /// <param name="finding">The covered finding to project.</param>
    /// <param name="brief">Whether the repair packet is attached to the covered finding.</param>
    /// <returns>The JSON object for the covered finding.</returns>
    internal static JsonObject AsCoveredJson(ConsumerConfig config, Finding finding, bool brief = false)
    {
        var payload = new JsonObject
        {
            ["code"] = finding.Code,
            ["level"] = finding.Tier,
            ["outcome"] = OutcomeName(Outcome.Covered),
            ["reason"] = null,
            ["message"] = finding.Message,
            ["path"] = PathText.Relative(config.Root, finding.Path),
            ["line"] = finding.Line,
            ["subject"] = finding.Subject,
        };

        if (brief)
        {
            payload["repair"] = CheckOutputFormatter.RepairJson(config, finding);
        }

        return payload;
    }

    /// <summary>Projects intent provenance advisories into a JSON array.</summary>
    /// <param name="advisories">The collected advisory tuples.</param>
    /// <returns>The JSON array of advisory objects.</returns>
    private static JsonArray IntentProvenanceJson(IReadOnlyList<(string Id, string File, string Reason)> advisories) =>
        new([.. advisories.Select(advisory => (JsonNode?)new JsonObject
        {
            ["id"] = advisory.Id,
            ["file"] = advisory.File,
            ["reason"] = advisory.Reason,
        })]);
}
