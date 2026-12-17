using System.Collections.Concurrent;
using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Verify.Probes;

/// <summary>
///     The <c>litespec verify</c> command: runs every scenario probe against the
///     running product and reports each failed expectation.
/// </summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
internal static class VerifyCommand
{
    /// <summary>The usage text for the verify command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage: litespec verify [--root <consumer>] [--base-url <url>] [--use-case <id>] [--allow-empty] [--help]
               litespec verify --adversarial [--root <consumer>] [--base-url <url>] [--use-case <id>] [--allow-empty] [--help]
               litespec verify --full [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--adversarial] [--allow-empty] [--skip-ui] [--skip-filmstrip] [--skip-tests] [--skip-persistence] [--skip-withheld] [--format json] [--help]
               litespec verify full [--root <consumer>] [--base-url <url>] [--ui-url <url>] [--concurrency <n>] [--adversarial] [--allow-empty] [--skip-ui] [--skip-filmstrip] [--skip-tests] [--skip-persistence] [--skip-withheld] [--format json] [--help]
               litespec verify persistence-compat [--root <consumer>] [--record --release <name>] [--help]
               litespec verify production-smoke [--root <consumer>] [--base-url <url>] [--help]

        Runs every scenario probe against the running product: signs each cast person
        in through verify.signIn, resolves {name} from verify.values, sends the request
        to --base-url or verify.baseUrl, and compares the status, the refusal and the fields.
        With --adversarial it replays the probes through the access, race and input matrices.
        With --full (or the full form) it runs the backend-tests stage when verify.tests
        names it, the model check, the sync check, the persistence-compat stage when
        verify.persistence names a harness, the withheld-proofs stage when verify.withheld
        names it, the scenario probes, the adversarial probes, the UI audit and the
        filmstrip command in order and writes .litespec/verify/full-report.json. The
        persistence-compat form runs the persistence harness the project file names. The
        production-smoke form boots the production containers and probes them.

          --root              The consumer repository to read. Defaults to the working directory.
          --base-url          The API host address. Overrides verify.baseUrl of the project file.
          --use-case          Run only the probes of this use case, such as use-case/spending.submit-expense.
          --adversarial       Replay the probes through the access, race and input matrices. Beside --full it is accepted and records the adversarial stage the full run already runs.
          --allow-empty       Pass when no probes are collected. Without it, collecting 0 probes exits 1.
          --full              Run every verification stage in order. The full form runs the same stages.
          --ui-url            Only --full reads it. The web UI host address. Overrides verify.uiBaseUrl.
          --concurrency       Only --full reads it. Browser routes the UI audit audits at one time.
          --skip-ui           Only --full reads it. Skip the UI audit stage.
          --skip-filmstrip    Only --full reads it. Skip the filmstrip stage.
          --skip-tests        Only --full reads it. Skip the backend-tests stage.
          --skip-persistence  Only --full reads it. Skip the persistence-compat stage.
          --skip-withheld     Only --full reads it. Skip the withheld-proofs stage.
          --format json       Only --full reads it. Print the full report as JSON instead of text lines.
          persistence-compat  Run the persistence harness check, or record one release with --record --release <name>.
          production-smoke    Boot the production configuration and probe it.
          --help              Print this text and exit.

        Exit codes: 0 no probe failed and every stage that ran passed, 1 a probe or stage failed or the host could not be reached, 2 the options are invalid, the project file is missing, or a probe names no cast person.
        """;

    /// <summary>Runs the verify command.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code: 0 passed, 1 a probe failed or was unreachable, 2 a usage error.</returns>
    public static int Run(string[] args) => Run(args, preResolvedValues: null);

    /// <summary>Runs the verify command with verify values the caller already resolved, so <c>verify.valuesFrom</c> does not run again.</summary>
    /// <param name="args">The command arguments.</param>
    /// <param name="preResolvedValues">The resolved <c>verify.values</c> and <c>verify.valuesFrom</c> values, or null to resolve them for this run.</param>
    /// <returns>The exit code: 0 passed, 1 a probe failed or was unreachable, 2 a usage error.</returns>
    internal static int Run(string[] args, IReadOnlyDictionary<string, string>? preResolvedValues)
    {
        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        var parsed = CliArgs.Parse(
            args,
            ["--allow-empty"],
            ["--root", "--base-url", "--use-case"],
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

        if (parsed.Value("--use-case") is { Length: 0 })
        {
            return CommandFailure.UsageError("Option --use-case needs a value.", Usage, json: false);
        }

        if (parsed.Value("--base-url") is { Length: 0 })
        {
            return CommandFailure.UsageError("Option --base-url needs a value.", Usage, json: false);
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var model = ModelBuilder.Build(config);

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

            CliHost.Out.WriteLine("0 probes checked.");
            return 2;
        }

        var probes = ProbeCollector.Collect(model, parsed.Value("--use-case"), out var collectError);

        if (collectError is not null)
        {
            return CommandFailure.UsageError(collectError, Usage, json: false);
        }

        if (probes.Count == 0)
        {
            var emptyBaseUrl = parsed.Value("--base-url") ?? config.Verify.BaseUrl ?? string.Empty;

            if (!parsed.Has("--allow-empty"))
            {
                var reportPath = ProbeReport.Write(config, emptyBaseUrl, probes, []);
                var scope = parsed.Value("--use-case") is { Length: > 0 } useCase
                    ? $" for use case '{useCase}'"
                    : string.Empty;
                var message = $"No probes were collected{scope}: 0 probes checked, so the run proves nothing. Pass --allow-empty to pass with no probes.";
                CliHost.Out.WriteLine(message);
                CliHost.Error.WriteLine(message);
                CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, reportPath)}.");
                return 1;
            }

            var telemetryFindings = TelemetrySmokeAssertion.ForProbes(model);
            var emptyReportPath = ProbeReport.Write(config, emptyBaseUrl, probes, telemetryFindings);

            if (telemetryFindings.Count > 0)
            {
                foreach (var finding in telemetryFindings)
                {
                    CliHost.Out.WriteLine($"{PathText.Relative(config.Root, finding.Path)}:{finding.Line} [S] [{finding.Code}] {finding.Message}");
                }

                CliHost.Out.WriteLine($"{telemetryFindings.Count} findings across 0 probes.");
                CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, emptyReportPath)}.");
                return 1;
            }

            CliHost.Out.WriteLine("All 0 probes passed.");
            CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, emptyReportPath)}.");
            return 0;
        }

        var unknownAs = probes
            .SelectMany(probe => new[] { probe.As, probe.ProbeAs }.Concat(probe.Steps.Select(step => step.As)))
            .Where(person => person is { Length: > 0 } && !IsCastPerson(model, person))
            .Select(person => person!)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        if (unknownAs.Count > 0)
        {
            return CommandFailure.UsageError(
                $"Probe names unknown cast person '{unknownAs[0]}': reference-unknown. Use a person id from the cast, such as person/ava, or omit as for anonymous.",
                Usage,
                json: false);
        }

        var baseUrl = parsed.Value("--base-url") ?? config.Verify.BaseUrl;

        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return CommandFailure.UsageError(
                "No base address: pass --base-url or set verify.baseUrl in .litespec/project.yaml.",
                Usage,
                json: false);
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
        {
            return CommandFailure.UsageError(
                $"Base address '{baseUrl}' is no absolute HTTP address.",
                Usage,
                json: false);
        }

        var findings = RunProbes(config, probes, baseUrl, preResolvedValues);
        findings.AddRange(TelemetrySmokeAssertion.ForProbes(model));
        var report = ProbeReport.Write(config, baseUrl, probes, findings);

        if (findings.Any(finding => finding.Message.Contains("verify.valuesFrom", StringComparison.Ordinal)))
        {
            MarkProbesUnreachableInReport(report);
        }

        foreach (var finding in findings)
        {
            CliHost.Out.WriteLine($"{PathText.Relative(config.Root, finding.Path)}:{finding.Line} [S] [{finding.Code}] {finding.Message}");
        }

        CliHost.Out.WriteLine(findings.Count == 0
            ? $"All {probes.Count} probes passed."
            : $"{findings.Count} findings across {probes.Count} probes.");

        CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, report)}.");

        return findings.Count > 0 ? 1 : 0;
    }

    /// <summary>Runs every probe with an isolated session per probe, and runs any configured cleanup hook afterward. Read-only probes run in parallel batches on cached sign-ins; mutating probes run one at a time on fresh sign-ins.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="probes">The probes in run order.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="preResolvedValues">The resolved verify values the caller passes, or null to resolve them for this run.</param>
    /// <returns>The findings, in probe order.</returns>
    private static List<Finding> RunProbes(
        ConsumerConfig config, IReadOnlyList<ProbeCase> probes, string baseUrl, IReadOnlyDictionary<string, string>? preResolvedValues)
    {
        var findings = new List<Finding>();

        try
        {
            // The values command runs once for the whole run. Read it before the
            // first probe so its failure is one finding that names
            // verify.valuesFrom, not one sign-in failure repeated per probe.
            // A caller that already resolved the values passes them in, so the
            // values command does not run again for this run.
            IReadOnlyDictionary<string, string> values;

            if (preResolvedValues is not null)
            {
                values = preResolvedValues;
            }
            else
            {
                try
                {
                    values = VerifyValues.Of(config, baseUrl);
                }
                catch (ProbeUnreachableException exception)
                {
                    findings.Add(new Finding(
                        "probe-unreachable",
                        $"{ShortReason(exception.Message)}: every probe is unreachable and no request is sent.",
                        ConsumerRoot.ProjectFile(config.Root),
                        1,
                        null));
                    return findings;
                }
            }

            // Consecutive read-only and stateless-refusal probes run in parallel on sessions seeded from the
            // one cached sign-in per cast person. Each mutating probe runs alone, in declared order, on a fresh
            // sign-in, and the batch barrier keeps a read behind the write it reads back. Findings land in
            // per-probe slots and reassemble in exact probe order.
            var slots = new List<Finding>[probes.Count];

            for (var slotIndex = 0; slotIndex < slots.Length; slotIndex++)
            {
                slots[slotIndex] = [];
            }

            var cache = new ProbeSignInCache();
            var failedPersons = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
            var index = 0;

            while (index < probes.Count)
            {
                if (!ProbeSession.IsReadOnlyOrStatelessRefusal(probes[index]))
                {
                    slots[index] = RunSingleProbe(config, probes[index], baseUrl, values, cache, failedPersons, parallelizable: false);
                    index++;
                    continue;
                }

                var batchEnd = index + 1;

                while (batchEnd < probes.Count && ProbeSession.IsReadOnlyOrStatelessRefusal(probes[batchEnd]))
                {
                    batchEnd++;
                }

                var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 4, 16) };
                Parallel.For(
                    index,
                    batchEnd,
                    options,
                    slot => slots[slot] = RunSingleProbe(config, probes[slot], baseUrl, values, cache, failedPersons, parallelizable: true));
                index = batchEnd;
            }

            foreach (var slot in slots)
            {
                findings.AddRange(slot);
            }
        }
        finally
        {
            if (config.Verify.Cleanup is { Length: > 0 } cleanup)
            {
                var cleanupRun = ShellCommand.Run(
                    cleanup,
                    config.Root,
                    TimeSpan.FromMinutes(2),
                    new Dictionary<string, string> { [VerifyValues.BaseUrlVariable] = baseUrl });

                if (cleanupRun.Status != 0)
                {
                    var detail = string.IsNullOrWhiteSpace(cleanupRun.Error)
                        ? $"exited with {cleanupRun.Status}."
                        : $"exited with {cleanupRun.Status}: {cleanupRun.Error.Trim()}";
                    findings.Add(new Finding(
                        "probe-cleanup-failed",
                        $"The verify.cleanup command {detail}",
                        ConsumerRoot.ProjectFile(config.Root),
                        1,
                        null));
                }
            }
        }

        return findings;
    }

    /// <summary>Runs one probe on its own session and returns its findings.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="probe">The probe to run.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="values">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by the parallelizable probes of this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="parallelizable">True when the probe reuses a cached sign-in; false when it signs in fresh.</param>
    /// <returns>The findings of this probe, in evaluation order.</returns>
    private static List<Finding> RunSingleProbe(
        ConsumerConfig config,
        ProbeCase probe,
        string baseUrl,
        IReadOnlyDictionary<string, string> values,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        bool parallelizable)
    {
        if (probe.Steps.Count > 1)
        {
            return RunMultiStepProbe(config, probe, baseUrl, values, failedPersons);
        }

        var findings = new List<Finding>();
        var key = probe.As ?? string.Empty;

        // A sign-in failure reports every probe of that person once, so a probe
        // whose person already failed signs in no more and repeats the failure.
        if (failedPersons.TryGetValue(key, out var stored))
        {
            findings.Add(SignInFinding(probe, stored));
            return findings;
        }

        ProbeSession session;

        try
        {
            session = parallelizable
                ? cache.SignInCached(probe.As, baseUrl, config.Verify.SignIn, values, config.Verify.Headers)
                : ProbeSession.SignIn(probe.As, baseUrl, config.Verify.SignIn, values, config.Verify.Headers);
        }
        catch (ProbeUnreachableException exception)
        {
            failedPersons.TryAdd(key, exception.Message);
            findings.Add(SignInFinding(probe, exception.Message));
            return findings;
        }

        using (session)
        {
            var shortName = probe.As is { Length: > 0 } person
                ? (person.StartsWith("person/", StringComparison.Ordinal) ? person["person/".Length..] : person)
                : null;
            var request = ResolvedProbeRequest.From(probe, values, shortName);

            int status;
            string body;

            try
            {
                (status, body) = session.Send(request);
            }
            catch (ProbeUnreachableException exception)
            {
                findings.Add(new Finding(
                    "probe-unreachable",
                    $"Probe '{probe.ScenarioId}' could not reach the host: {ShortReason(exception.Message)}",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
                return findings;
            }

            foreach (var failure in ProbeEvaluation.Evaluate(probe, status, body))
            {
                findings.Add(new Finding("probe-failed", failure, probe.File, probe.Line, probe.ScenarioId));
            }
        }

        return findings;
    }

    /// <summary>Runs one multi-step probe in order on one fresh session per step caller, merging each step's saved values into the values later steps resolve.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="probe">The multi-step probe to run.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="values">The fixed values a path or body names as {name}.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <returns>The findings of this probe, in step order.</returns>
    private static List<Finding> RunMultiStepProbe(
        ConsumerConfig config,
        ProbeCase probe,
        string baseUrl,
        IReadOnlyDictionary<string, string> values,
        ConcurrentDictionary<string, string> failedPersons)
    {
        var findings = new List<Finding>();
        var sessions = new Dictionary<string, ProbeSession>(StringComparer.Ordinal);
        var merged = new Dictionary<string, string>(values, StringComparer.Ordinal);

        try
        {
            for (var index = 0; index < probe.Steps.Count; index++)
            {
                var step = probe.Steps[index];
                var stepNumber = index + 1;
                var key = step.As ?? string.Empty;

                if (!sessions.TryGetValue(key, out var session))
                {
                    if (failedPersons.TryGetValue(key, out var stored))
                    {
                        findings.Add(SignInFinding(probe, step.As, stored));
                        return findings;
                    }

                    try
                    {
                        session = ProbeSession.SignIn(step.As, baseUrl, config.Verify.SignIn, merged, config.Verify.Headers);
                    }
                    catch (ProbeUnreachableException exception)
                    {
                        failedPersons.TryAdd(key, exception.Message);
                        findings.Add(SignInFinding(probe, step.As, exception.Message));
                        return findings;
                    }

                    sessions[key] = session;
                }

                var request = ResolvedProbeRequest.From(step, merged, ShortNameOf(step.As));

                int status;
                string body;

                try
                {
                    (status, body) = session.Send(request);
                }
                catch (ProbeUnreachableException exception)
                {
                    findings.Add(new Finding(
                        "probe-unreachable",
                        $"Probe '{probe.ScenarioId}' step {stepNumber} could not reach the host: {ShortReason(exception.Message)}",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                    return findings;
                }

                var failures = ProbeEvaluation.EvaluateStep(probe.ScenarioId, step, status, body);

                if (failures.Count > 0)
                {
                    foreach (var failure in failures)
                    {
                        findings.Add(new Finding("probe-failed", $"Step {stepNumber}: {failure}", probe.File, probe.Line, probe.ScenarioId));
                    }

                    return findings;
                }

                ProbeEvaluation.ExtractSavedValues(step, body, out var extracted, out var error);

                if (error is not null)
                {
                    findings.Add(new Finding(
                        "probe-failed",
                        $"Probe '{probe.ScenarioId}' step {stepNumber} could not save a value: {error}",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                    return findings;
                }

                foreach (var (name, value) in extracted)
                {
                    merged[name] = value;
                }
            }
        }
        finally
        {
            foreach (var session in sessions.Values)
            {
                session.Dispose();
            }
        }

        return findings;
    }

    /// <summary>The short person name without the person/ prefix, or null for anonymous.</summary>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <returns>The name without the prefix, the id when it carries none, or null for anonymous.</returns>
    private static string? ShortNameOf(string? person) =>
        person is null
            ? null
            : person.StartsWith("person/", StringComparison.Ordinal) ? person["person/".Length..] : person;

    /// <summary>The finding one probe carries when its cast person could not sign in.</summary>
    /// <param name="probe">The probe whose sign-in failed.</param>
    /// <param name="message">The sign-in failure message.</param>
    /// <returns>The probe-unreachable finding.</returns>
    private static Finding SignInFinding(ProbeCase probe, string message) => SignInFinding(probe, probe.As, message);

    /// <summary>The finding one probe step carries when its cast person could not sign in.</summary>
    /// <param name="probe">The probe whose step sign-in failed.</param>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <param name="message">The sign-in failure message.</param>
    /// <returns>The probe-unreachable finding.</returns>
    private static Finding SignInFinding(ProbeCase probe, string? person, string message) => new(
        "probe-unreachable",
        $"Probe '{probe.ScenarioId}' could not sign '{person ?? "anonymous"}' in: {ShortReason(message)}",
        probe.File,
        probe.Line,
        probe.ScenarioId);

    /// <summary>Marks every probe of the written report unreachable, for the one shared values failure that carries no probe subject.</summary>
    /// <param name="reportPath">The report file the probe run wrote.</param>
    private static void MarkProbesUnreachableInReport(string reportPath)
    {
        try
        {
            if (JsonNode.Parse(File.ReadAllText(reportPath)) is not JsonObject report
                || report["probes"] is not JsonArray probes)
            {
                return;
            }

            foreach (var probe in probes)
            {
                if (probe is JsonObject entry)
                {
                    entry["result"] = "unreachable";
                }
            }

            File.WriteAllText(reportPath, CliJson.Serialize(report), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException or System.Text.Json.JsonException)
        {
            // The printed finding still reports the failure; the report rows keep the result the shared writer stamped.
        }
    }

    /// <summary>Whether the model holds the cast person id.</summary>
    /// <param name="model">The built project model holding the cast records.</param>
    /// <param name="person">The probe as id, such as person/ava.</param>
    /// <returns>True when a non-derived person record carries the id.</returns>
    private static bool IsCastPerson(ProjectModel model, string person) =>
        model.Records.Any(record =>
            !record.Derived
            && string.Equals(record.Type, RecordTypes.Person, StringComparison.Ordinal)
            && string.Equals(record.Id, person, StringComparison.Ordinal));

    /// <summary>Whether the finding reports a file the reader could not read, rather than a record the file holds.</summary>
    /// <param name="finding">The record-invalid finding.</param>
    /// <returns>True when the file does not parse.</returns>
    private static bool IsParseFailure(Finding finding) =>
        finding.Message.Contains("could not be read", StringComparison.Ordinal)
        || finding.Message.StartsWith("The glossary is not YAML", StringComparison.Ordinal);

    /// <summary>The reason as one trimmed sentence without the trailing stop.</summary>
    /// <param name="message">The full failure message.</param>
    /// <returns>The trimmed message.</returns>
    private static string ShortReason(string message)
    {
        var trimmed = message.Trim();

        return trimmed.EndsWith('.') ? trimmed[..^1] : trimmed;
    }
}
