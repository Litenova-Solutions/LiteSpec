using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Model;

namespace LiteSpec.Cli.Verify.Adversarial;

/// <summary>
///     Runs the adversarial matrices over the collected probes: the access replay with no
///     session, which must answer 401; the wrong-role replay as every cast person who lacks
///     the use case access grant, which must answer the declared forbidden status; the
///     sequential repeat and the five parallel requests of an idempotent command, judged by
///     the replay the command states; and the input variants of every object body. Read
///     probes run in parallel batches on sessions seeded from the one cached sign-in per
///     cast person; each mutating probe runs alone, so its race matrix never overlaps
///     another mutating probe.
/// </summary>
/// <follows>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</follows>
/// <follows>litespec/core/backend-persistence#store-idempotency-state-atomically</follows>
/// <follows>litespec/core/backend-application#separate-input-validation-from-invariants</follows>
internal static class AdversarialRunner
{
    /// <summary>How many parallel requests the race matrix sends for one probe.</summary>
    private const int RaceRepeatCount = 5;

    /// <summary>What the adversarial matrices read from one use case record: its grant and the people who lack it, the status a forbidden answer carries, its required inputs, and its stated replay.</summary>
    /// <param name="Permission">The permission the use case access grant names, or null when it names none.</param>
    /// <param name="PeopleWithoutGrant">The cast people who lack the grant, in cast order.</param>
    /// <param name="ForbiddenStatus">The HTTP status the project declares for a forbidden answer.</param>
    /// <param name="RequiredInputs">The names of the required inputs, in declaration order.</param>
    /// <param name="Replay">The replay the idempotency states for a repeat, or null when it states none.</param>
    private sealed record UseCaseFacts(
        string? Permission,
        IReadOnlyList<string> PeopleWithoutGrant,
        int ForbiddenStatus,
        IReadOnlyList<string> RequiredInputs,
        string? Replay);

    /// <summary>How a sequential repeat ended, telling the caller whether the parallel repeat still runs.</summary>
    private enum RepeatOutcome
    {
        /// <summary>The sequential repeat held, so the parallel repeat still runs.</summary>
        Continue,

        /// <summary>The sequential repeat settled the race matrix, with any finding recorded.</summary>
        Settled,

        /// <summary>The host could not be reached, so no later matrix of this probe runs.</summary>
        Unreachable,
    }

    /// <summary>Runs the adversarial matrices over the probes, building the project model the wrong-role replay reads.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address the replays run against.</param>
    /// <param name="probes">The probes in run order.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <returns>The findings, in probe order with the access, wrong-role, race, then input finding of each probe.</returns>
    public static List<Finding> Run(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyList<ProbeCase> probes,
        IReadOnlySet<string> raceOwners)
    {
        ProjectModel model;

        try
        {
            model = ModelBuilder.Build(config);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or JsonException)
        {
            // The caller already built and collected from a readable model, so a model that
            // cannot build here only loses the wrong-role replay; the other matrices still run.
            model = new ProjectModel { Config = config };
        }

        return Run(config, baseUrl, probes, raceOwners, model);
    }

    /// <summary>Runs the adversarial matrices over the probes, reading cast access from the built model.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address the replays run against.</param>
    /// <param name="probes">The probes in run order.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="model">The built project model holding the cast, actors, permissions and use cases.</param>
    /// <returns>The findings, in probe order with the access, wrong-role, race, then input finding of each probe.</returns>
    public static List<Finding> Run(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyList<ProbeCase> probes,
        IReadOnlySet<string> raceOwners,
        ProjectModel model) =>
        RunCore(config, baseUrl, probes, raceOwners, FactsByUseCase(model));

    /// <summary>Runs the adversarial matrices over the probes with the wrong-role people already read.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address the replays run against.</param>
    /// <param name="probes">The probes in run order.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    /// <returns>The findings, in probe order with the access, wrong-role, race, then input finding of each probe.</returns>
    private static List<Finding> RunCore(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyList<ProbeCase> probes,
        IReadOnlySet<string> raceOwners,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        IReadOnlyDictionary<string, string> values;

        try
        {
            // The values command runs once for the whole run. Read it before the
            // first probe so its failure is one finding that names
            // verify.valuesFrom, not one failure repeated per probe or matrix.
            values = VerifyValues.Of(config, baseUrl);
        }
        catch (ProbeUnreachableException exception)
        {
            return
            [
                new Finding(
                    "probe-unreachable",
                    $"{ShortReason(exception.Message)}: every probe is unreachable and no request is sent.",
                    ConsumerRoot.ProjectFile(config.Root),
                    1,
                    null),
            ];
        }

        // Consecutive read probes run in parallel; each mutating probe runs alone in declared
        // order, so its race matrix never overlaps another mutating probe. Findings land in
        // per-probe slots and reassemble in exact probe order.
        var slots = new List<Finding>[probes.Count];

        for (var slotIndex = 0; slotIndex < slots.Length; slotIndex++)
        {
            slots[slotIndex] = [];
        }

        var cache = new ProbeSignInCache();
        var failedPersons = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        var parallelIndices = new List<int>();
        var serialIndices = new List<int>();

        for (var i = 0; i < probes.Count; i++)
        {
            if (IsParallelSafe(probes[i], raceOwners))
            {
                parallelIndices.Add(i);
            }
            else
            {
                serialIndices.Add(i);
            }
        }

        if (parallelIndices.Count > 0)
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 4, 16) };
            Parallel.ForEach(
                parallelIndices,
                options,
                slot => slots[slot] = RunProbe(config, baseUrl, values, probes[slot], raceOwners, cache, failedPersons, factsByUseCase));
        }

        foreach (var slot in serialIndices)
        {
            slots[slot] = RunProbe(config, baseUrl, values, probes[slot], raceOwners, cache, failedPersons, factsByUseCase);
        }

        var findings = new List<Finding>();

        foreach (var slot in slots)
        {
            findings.AddRange(slot);
        }

        return findings;
    }

    /// <summary>Runs the matrices of one probe, in access, wrong-role, race, then input order.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="values">The fixed values a path or body names as {name}.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="cache">The sign-in snapshots shared by the access and input matrices of this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    /// <returns>The findings of this probe.</returns>
    private static List<Finding> RunProbe(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> values,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        if (probe.Steps.Count > 1)
        {
            return RunMultiStepProbe(config, baseUrl, values, probe, raceOwners, cache, failedPersons, factsByUseCase);
        }

        var findings = new List<Finding>();

        if (!RunAccess(config, baseUrl, values, cache, failedPersons, findings, probe))
        {
            return findings;
        }

        if (!RunWrongRole(config, baseUrl, values, cache, failedPersons, findings, probe, factsByUseCase))
        {
            return findings;
        }

        if (!RunRace(config, baseUrl, values, failedPersons, findings, probe, raceOwners, factsByUseCase))
        {
            return findings;
        }

        RunInput(config, baseUrl, values, cache, failedPersons, findings, probe, factsByUseCase);

        return findings;
    }

    /// <summary>Runs the matrices of one multi-step probe: each replay runs the setup steps cleanly, then applies its matrix to the final step with the saved values.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="values">The fixed values a path or body names as {name}.</param>
    /// <param name="probe">The multi-step probe to replay.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="cache">The sign-in snapshots shared by the replays of this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    /// <returns>The findings of this probe.</returns>
    private static List<Finding> RunMultiStepProbe(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> values,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        var findings = new List<Finding>();

        if (!RunMultiAccess(config, baseUrl, values, cache, failedPersons, findings, probe))
        {
            return findings;
        }

        if (!RunMultiWrongRole(config, baseUrl, values, cache, failedPersons, findings, probe, factsByUseCase))
        {
            return findings;
        }

        if (!RunMultiRace(config, baseUrl, values, failedPersons, findings, probe, raceOwners, cache, factsByUseCase))
        {
            return findings;
        }

        RunMultiInput(config, baseUrl, values, cache, failedPersons, findings, probe, factsByUseCase);

        return findings;
    }

    /// <summary>Replays the setup steps of one multi-step probe on one session per step caller, capturing the saved values.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The multi-step probe whose setup steps replay.</param>
    /// <param name="sessions">The setup sessions by caller key; the caller disposes them when the replayed final step is done.</param>
    /// <returns>The values for the final step, or null when a setup step failed and the replay stops.</returns>
    private static Dictionary<string, string>? ReplaySetup(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        out Dictionary<string, ProbeSession> sessions)
    {
        sessions = new Dictionary<string, ProbeSession>(StringComparer.Ordinal);
        var merged = new Dictionary<string, string>(verifyValues, StringComparer.Ordinal);

        for (var index = 0; index < probe.Steps.Count - 1; index++)
        {
            var step = probe.Steps[index];
            var stepNumber = index + 1;
            var key = step.As ?? string.Empty;

            if (!sessions.TryGetValue(key, out var session))
            {
                if (SessionFor(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, step.As) is not { } signedIn)
                {
                    return null;
                }

                session = signedIn;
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
                findings.Add(Unreachable(probe, exception));
                return null;
            }

            var failures = ProbeEvaluation.EvaluateStep(probe.ScenarioId, step, status, body);

            if (failures.Count > 0)
            {
                foreach (var failure in failures)
                {
                    findings.Add(new Finding("probe-failed", $"Step {stepNumber}: {failure}", probe.File, probe.Line, probe.ScenarioId));
                }

                return null;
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
                return null;
            }

            foreach (var (name, value) in extracted)
            {
                merged[name] = value;
            }
        }

        return merged;
    }

    /// <summary>Disposes every setup session of one replay.</summary>
    /// <param name="sessions">The setup sessions by caller key.</param>
    private static void DisposeSessions(Dictionary<string, ProbeSession> sessions)
    {
        foreach (var session in sessions.Values)
        {
            session.Dispose();
        }
    }

    /// <summary>Replays the final step of one multi-step probe with no session when it names a caller and expects success.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The multi-step probe to replay.</param>
    /// <returns>False when the replay cannot continue, so the caller skips the later matrices of this probe.</returns>
    private static bool RunMultiAccess(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe)
    {
        var final = probe.Steps[^1];

        if (final.As is not { Length: > 0 } person || final.Status is < 200 or > 299)
        {
            return true;
        }

        var values = ReplaySetup(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, out var sessions);

        try
        {
            if (values is null)
            {
                return false;
            }

            if (SessionFor(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, null) is not { } anonymous)
            {
                return true;
            }

            using (anonymous)
            {
                var request = ResolvedProbeRequest.From(final, values, ShortNameOf(person));

                int status;

                try
                {
                    (status, _) = anonymous.Send(request);
                }
                catch (ProbeUnreachableException exception)
                {
                    findings.Add(Unreachable(probe, exception));
                    return false;
                }

                if (AnonymousAccessFinding(probe, final.Status, person, status) is { } finding)
                {
                    findings.Add(finding);
                }
            }

            return true;
        }
        finally
        {
            DisposeSessions(sessions);
        }
    }

    /// <summary>Replays the final step of one multi-step probe as every cast person who lacks its grant when it names a caller and expects success.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The multi-step probe to replay.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    /// <returns>False when the replay cannot continue, so the caller skips the later matrices of this probe.</returns>
    private static bool RunMultiWrongRole(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        var final = probe.Steps[^1];

        if (final.As is not { Length: > 0 } person || final.Status is < 200 or > 299)
        {
            return true;
        }

        if (!factsByUseCase.TryGetValue(probe.OwnerId, out var facts) || facts.Permission is null)
        {
            return true;
        }

        var values = ReplaySetup(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, out var sessions);

        try
        {
            if (values is null)
            {
                return false;
            }

            var request = ResolvedProbeRequest.From(final, values, ShortNameOf(person));

            foreach (var wrongRolePerson in facts.PeopleWithoutGrant)
            {
                if (string.Equals(wrongRolePerson, person, StringComparison.Ordinal))
                {
                    continue;
                }

                // A declared cast person who cannot sign in is a finding, never a silent skip.
                if (SessionFor(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, wrongRolePerson) is not { } session)
                {
                    continue;
                }

                using (session)
                {
                    int status;

                    try
                    {
                        (status, _) = session.Send(request);
                    }
                    catch (ProbeUnreachableException exception)
                    {
                        findings.Add(Unreachable(probe, exception));
                        return false;
                    }

                    if (WrongRoleFinding(probe, final.Status, person, wrongRolePerson, facts, status) is { } finding)
                    {
                        findings.Add(finding);
                    }
                }
            }

            return true;
        }
        finally
        {
            DisposeSessions(sessions);
        }
    }

    /// <summary>Sends the final step of one multi-step probe twice in sequence and five times at once when its command carries idempotency.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The multi-step probe to replay.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    /// <returns>False when the host could not be reached, so the caller skips the input matrix of this probe.</returns>
    private static bool RunMultiRace(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners,
        ProbeSignInCache cache,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        var final = probe.Steps[^1];

        // Only a succeeding write can race for idempotency: a read or a refusal (4xx) does not produce a replayable success.
        if (!raceOwners.Contains(probe.OwnerId)
            || ProbeSession.IsReadMethod(final.Method)
            || final.Status is < 200 or > 299)
        {
            return true;
        }

        var values = ReplaySetup(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, out var sessions);

        try
        {
            if (values is null)
            {
                return false;
            }

            var reuseSetup = sessions.TryGetValue(final.As ?? string.Empty, out var setupSession);
            var session = reuseSetup
                ? setupSession!
                : FreshSession(config, baseUrl, verifyValues, failedPersons, findings, probe, final.As);

            if (session is null)
            {
                return true;
            }

            try
            {
                var request = ResolvedProbeRequest.From(final, values, ShortNameOf(final.As));
                var replay = factsByUseCase.TryGetValue(probe.OwnerId, out var facts) ? facts.Replay : null;
                var sequential = RunSequentialRepeat(session, request, replay, probe, findings);

                if (sequential == RepeatOutcome.Unreachable)
                {
                    return false;
                }

                if (sequential == RepeatOutcome.Settled)
                {
                    return true;
                }

                var outcomes = new (bool Reached, int Status, string Body)[RaceRepeatCount];

                Parallel.For(0, RaceRepeatCount, index =>
                {
                    try
                    {
                        var answered = session.Send(request);
                        outcomes[index] = (true, answered.Status, answered.Body);
                    }
                    catch (ProbeUnreachableException)
                    {
                        outcomes[index] = (false, 0, string.Empty);
                    }
                });

                if (outcomes.Any(outcome => !outcome.Reached))
                {
                    findings.Add(new Finding(
                        "probe-unreachable",
                        $"Probe '{probe.ScenarioId}' could not reach the host for the parallel repeat.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                    return false;
                }

                var failedRepeat = outcomes.FirstOrDefault(outcome => outcome.Status is >= 500 and <= 599);

                if (failedRepeat != default)
                {
                    findings.Add(new Finding(
                        "idempotency-failed",
                        $"Probe '{probe.ScenarioId}' answered {failedRepeat.Status} to one of five parallel requests; an idempotent command returns the first result instead.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                    return true;
                }

                var bodies = outcomes
                    .Where(outcome => outcome.Status is >= 200 and <= 299)
                    .Select(outcome => outcome.Body)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                if (bodies.Count > 1 && replay != "acts-again")
                {
                    findings.Add(new Finding(
                        "idempotency-failed",
                        $"Probe '{probe.ScenarioId}' answered five parallel requests with {bodies.Count} different success bodies; an idempotent command returns one result.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                }

                return true;
            }
            finally
            {
                if (!reuseSetup)
                {
                    session.Dispose();
                }
            }
        }
        finally
        {
            DisposeSessions(sessions);
        }
    }

    /// <summary>Replays the final step of one multi-step probe with each input variant when its body is a JSON object.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The multi-step probe to replay.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    private static void RunMultiInput(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        var final = probe.Steps[^1];

        if (final.Body is null)
        {
            return;
        }

        // Run the first variant to establish the variant count (which depends on the resolved
        // body from setup), then replay the remaining variants in parallel, each with its own
        // fresh setup replay and sessions, merging findings in exact variant order.
        List<Finding>? firstFindings = null;
        var variantCount = 0;

        {
            var values = ReplaySetup(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, out var sessions);

            try
            {
                if (values is null)
                {
                    return;
                }

                if (ResolvedProbeRequest.ResolveBody(final.Body, values, ShortNameOf(final.As)) is not { } resolved
                    || JsonNode.Parse(resolved) is not { } body)
                {
                    return;
                }

                var variants = AdversarialVariants.Build(body, RequiredInputsOf(factsByUseCase, probe.OwnerId));
                variantCount = variants.Count;

                if (variantCount == 0)
                {
                    return;
                }

                firstFindings = [];
                SendMultiInputVariant(config, baseUrl, verifyValues, cache, failedPersons, firstFindings, probe, final, values, sessions, variants[0]);
            }
            finally
            {
                DisposeSessions(sessions);
            }
        }

        if (firstFindings is not null)
        {
            findings.AddRange(firstFindings);
        }

        if (variantCount <= 1)
        {
            return;
        }

        var slotFindings = new List<Finding>[variantCount - 1];

        for (var i = 0; i < slotFindings.Length; i++)
        {
            slotFindings[i] = [];
        }

        var stopped = 0;
        var variantOptions = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 4, 2, 6) };

        Parallel.For(1, variantCount, variantOptions, variantIndex =>
        {
            if (Volatile.Read(ref stopped) != 0)
            {
                return;
            }

            var local = slotFindings[variantIndex - 1];
            var values = ReplaySetup(config, baseUrl, verifyValues, cache, failedPersons, local, probe, out var sessions);

            try
            {
                if (values is null)
                {
                    Interlocked.Exchange(ref stopped, 1);
                    return;
                }

                if (ResolvedProbeRequest.ResolveBody(final.Body, values, ShortNameOf(final.As)) is not { } resolved
                    || JsonNode.Parse(resolved) is not { } body)
                {
                    return;
                }

                var variants = AdversarialVariants.Build(body, RequiredInputsOf(factsByUseCase, probe.OwnerId));

                if (variantIndex >= variants.Count)
                {
                    return;
                }

                if (!SendMultiInputVariant(config, baseUrl, verifyValues, cache, failedPersons, local, probe, final, values, sessions, variants[variantIndex]))
                {
                    Interlocked.Exchange(ref stopped, 1);
                }
            }
            finally
            {
                DisposeSessions(sessions);
            }
        });

        foreach (var local in slotFindings)
        {
            findings.AddRange(local);
        }
    }

    /// <summary>Sends one resolved adversarial input variant for a multi-step probe's final step.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The list receiving any finding raised by this variant.</param>
    /// <param name="probe">The multi-step probe being replayed.</param>
    /// <param name="final">The final step of the probe.</param>
    /// <param name="values">The values saved by this variant's setup replay.</param>
    /// <param name="sessions">The sessions created by this variant's setup replay.</param>
    /// <param name="variant">The variant label and serialized JSON body to send.</param>
    /// <returns>True when the host remained reachable; false to stop subsequent variants.</returns>
    private static bool SendMultiInputVariant(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        ProbeStep final,
        IReadOnlyDictionary<string, string> values,
        Dictionary<string, ProbeSession> sessions,
        (string Label, string BodyJson) variant)
    {
        var template = ResolvedProbeRequest.From(final, values, ShortNameOf(final.As));
        var reuseSetup = sessions.TryGetValue(final.As ?? string.Empty, out var setupSession);
        var session = reuseSetup
            ? setupSession!
            : SessionFor(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, final.As);

        if (session is null)
        {
            return false;
        }

        try
        {
            int status;

            try
            {
                (status, _) = session.Send(new ResolvedProbeRequest(template.Method, template.Path, variant.BodyJson));
            }
            catch (ProbeUnreachableException exception)
            {
                findings.Add(Unreachable(probe, exception));
                return false;
            }

            if (status is >= 500 and <= 599)
            {
                findings.Add(new Finding(
                    "input-handling-failed",
                    $"Probe '{probe.ScenarioId}' variant '{variant.Label}' answered {status}; the product must validate the input.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
            }
            else if (status is >= 200 and <= 299)
            {
                findings.Add(new Finding(
                    "input-validation-failed",
                    $"Probe '{probe.ScenarioId}' variant '{variant.Label}' succeeds; the product must refuse it.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
            }

            return true;
        }
        finally
        {
            if (!reuseSetup)
            {
                session.Dispose();
            }
        }
    }

    /// <summary>Whether a probe can run beside sibling read/refusal probes without colliding on state: a single-step read or stateless 4xx refusal outside auth paths.</summary>
    /// <param name="probe">The probe to classify.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <returns>True when the probe can run in parallel with sibling parallel-safe probes.</returns>
    private static bool IsParallelSafe(ProbeCase probe, IReadOnlySet<string> raceOwners) =>
        IsReadProbe(probe)
        || (probe.Steps.Count == 1
            && !ProbeSession.IsAuthPath(probe.Path)
            && probe.Status is >= 400 and <= 499);

    /// <summary>Whether a probe can run beside sibling read probes: a single-step read method outside the auth paths.</summary>
    /// <param name="probe">The probe to classify.</param>
    /// <returns>True for a single-step GET, HEAD or OPTIONS probe whose path targets no auth endpoint.</returns>
    private static bool IsReadProbe(ProbeCase probe) =>
        probe.Steps.Count == 1 && !ProbeSession.IsAuthPath(probe.Path) && ProbeSession.IsReadMethod(probe.Method);

    /// <summary>Replays one probe with no session when it names a caller and expects success.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <returns>False when the host could not be reached, so the caller skips the later matrices of this probe.</returns>
    private static bool RunAccess(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe)
    {
        if (probe.As is not { Length: > 0 } person || probe.Status is < 200 or > 299)
        {
            return true;
        }

        if (SessionFor(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, null) is not { } anonymous)
        {
            return true;
        }

        using (anonymous)
        {
            var request = ResolvedProbeRequest.From(probe, verifyValues, ShortNameOf(person));

            int status;

            try
            {
                (status, _) = anonymous.Send(request);
            }
            catch (ProbeUnreachableException exception)
            {
                findings.Add(Unreachable(probe, exception));
                return false;
            }

            if (AnonymousAccessFinding(probe, probe.Status, person, status) is { } finding)
            {
                findings.Add(finding);
            }
        }

        return true;
    }

    /// <summary>Replays one probe as every cast person who lacks its grant when it names a caller and expects success.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    /// <returns>False when the host could not be reached, so the caller skips the later matrices of this probe.</returns>
    private static bool RunWrongRole(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        if (probe.As is not { Length: > 0 } person || probe.Status is < 200 or > 299)
        {
            return true;
        }

        if (!factsByUseCase.TryGetValue(probe.OwnerId, out var facts) || facts.Permission is null)
        {
            return true;
        }

        var request = ResolvedProbeRequest.From(probe, verifyValues, ShortNameOf(person));

        foreach (var wrongRolePerson in facts.PeopleWithoutGrant)
        {
            if (string.Equals(wrongRolePerson, person, StringComparison.Ordinal))
            {
                continue;
            }

            // A declared cast person who cannot sign in is a finding, never a silent skip.
            if (SessionFor(config, baseUrl, verifyValues, cache, failedPersons, findings, probe, wrongRolePerson) is not { } session)
            {
                continue;
            }

            using (session)
            {
                int status;

                try
                {
                    (status, _) = session.Send(request);
                }
                catch (ProbeUnreachableException exception)
                {
                    findings.Add(Unreachable(probe, exception));
                    return false;
                }

                if (WrongRoleFinding(probe, probe.Status, person, wrongRolePerson, facts, status) is { } finding)
                {
                    findings.Add(finding);
                }
            }
        }

        return true;
    }

    /// <summary>Sends one probe of a keyed or stateful command twice in sequence and five times at once.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    /// <returns>False when the host could not be reached, so the caller skips the input matrix of this probe.</returns>
    private static bool RunRace(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        // Only a succeeding write can run twice for idempotency: a read probe on a command's scenario reads back what
        // the command left, and a refusal (4xx) probe does not test idempotent success replay.
        if (!raceOwners.Contains(probe.OwnerId)
            || ProbeSession.IsReadMethod(probe.Method)
            || probe.Status is < 200 or > 299)
        {
            return true;
        }

        // The race matrix signs in fresh and shares that one session across its five repeats. The caller runs
        // mutating probes one at a time, so this matrix never overlaps another mutating probe.
        if (FreshSession(config, baseUrl, verifyValues, failedPersons, findings, probe, probe.As) is not { } session)
        {
            return true;
        }

        using (session)
        {
            var request = ResolvedProbeRequest.From(probe, verifyValues, ShortNameOf(probe.As));
            var replay = factsByUseCase.TryGetValue(probe.OwnerId, out var facts) ? facts.Replay : null;
            var sequential = RunSequentialRepeat(session, request, replay, probe, findings);

            if (sequential == RepeatOutcome.Unreachable)
            {
                return false;
            }

            if (sequential == RepeatOutcome.Settled)
            {
                return true;
            }

            var outcomes = new (bool Reached, int Status, string Body)[RaceRepeatCount];

            Parallel.For(0, RaceRepeatCount, index =>
            {
                try
                {
                    var answered = session.Send(request);
                    outcomes[index] = (true, answered.Status, answered.Body);
                }
                catch (ProbeUnreachableException)
                {
                    outcomes[index] = (false, 0, string.Empty);
                }
            });

            if (outcomes.Any(outcome => !outcome.Reached))
            {
                findings.Add(new Finding(
                    "probe-unreachable",
                    $"Probe '{probe.ScenarioId}' could not reach the host for the parallel repeat.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
                return false;
            }

            var failedRepeat = outcomes.FirstOrDefault(outcome => outcome.Status is >= 500 and <= 599);

            if (failedRepeat != default)
            {
                findings.Add(new Finding(
                    "idempotency-failed",
                    $"Probe '{probe.ScenarioId}' answered {failedRepeat.Status} to one of five parallel requests; an idempotent command returns the first result instead.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
                return true;
            }

            var bodies = outcomes
                .Where(outcome => outcome.Status is >= 200 and <= 299)
                .Select(outcome => outcome.Body)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (bodies.Count > 1 && replay != "acts-again")
            {
                findings.Add(new Finding(
                    "idempotency-failed",
                    $"Probe '{probe.ScenarioId}' answered five parallel requests with {bodies.Count} different success bodies; an idempotent command returns one result.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
            }
        }

        return true;
    }

    /// <summary>Replays one probe with each input variant when its body is a JSON object.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <param name="factsByUseCase">The facts each use case record states for the matrices: its grant, the people who lack it, the declared forbidden status, its required inputs and its stated replay, by use-case id.</param>
    private static void RunInput(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase)
    {
        if (probe.Body is null)
        {
            return;
        }

        if (ResolvedProbeRequest.ResolveBody(probe.Body, verifyValues, ShortNameOf(probe.As)) is not { } resolved
            || JsonNode.Parse(resolved) is not { } body)
        {
            return;
        }

        var variants = AdversarialVariants.Build(body, RequiredInputsOf(factsByUseCase, probe.OwnerId));

        if (variants.Count == 0)
        {
            return;
        }

        var template = ResolvedProbeRequest.From(probe, verifyValues, ShortNameOf(probe.As));

        // Each variant sends on a fresh session seeded from the cached sign-in, so a cookie one
        // variant's answer sets never reaches the next variant, and the person signs in once.
        // Variants are invalid-input rejections and run in parallel, merging findings in variant order.
        var variantFindings = new List<Finding>[variants.Count];

        for (var i = 0; i < variantFindings.Length; i++)
        {
            variantFindings[i] = [];
        }

        var stopped = 0;
        var variantOptions = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 4, 8) };

        Parallel.For(0, variants.Count, variantOptions, variantIndex =>
        {
            if (Volatile.Read(ref stopped) != 0)
            {
                return;
            }

            var (label, bodyJson) = variants[variantIndex];
            var local = variantFindings[variantIndex];

            if (SessionFor(config, baseUrl, verifyValues, cache, failedPersons, local, probe, probe.As) is not { } session)
            {
                Interlocked.Exchange(ref stopped, 1);
                return;
            }

            using (session)
            {
                int status;

                try
                {
                    (status, _) = session.Send(new ResolvedProbeRequest(template.Method, template.Path, bodyJson));
                }
                catch (ProbeUnreachableException exception)
                {
                    local.Add(Unreachable(probe, exception));
                    Interlocked.Exchange(ref stopped, 1);
                    return;
                }

                if (status is >= 500 and <= 599)
                {
                    local.Add(new Finding(
                        "input-handling-failed",
                        $"Probe '{probe.ScenarioId}' variant '{label}' answered {status}; the product must validate the input.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                }
                else if (status is >= 200 and <= 299)
                {
                    local.Add(new Finding(
                        "input-validation-failed",
                        $"Probe '{probe.ScenarioId}' variant '{label}' succeeds; the product must refuse it.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                }
            }
        });

        foreach (var local in variantFindings)
        {
            findings.AddRange(local);
        }
    }

    /// <summary>The facts the matrices read from each use case record, by use-case id: its grant, the cast people who lack it, the declared forbidden status, its required inputs and its stated replay.</summary>
    /// <param name="model">The built project model holding the cast, actors, permissions and use cases.</param>
    /// <returns>The facts of every use case, by use-case id. A use case whose grant names no permission carries no people without a grant.</returns>
    private static Dictionary<string, UseCaseFacts> FactsByUseCase(ProjectModel model)
    {
        var rolesByActor = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (!record.Derived && string.Equals(record.Type, RecordTypes.Actor, StringComparison.Ordinal))
            {
                rolesByActor[record.Id] = new HashSet<string>(record.Ids(RecordFields.Holds), StringComparer.Ordinal);
            }
        }

        var rolesByPermission = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (!record.Derived && string.Equals(record.Type, RecordTypes.Permission, StringComparison.Ordinal))
            {
                rolesByPermission[record.Id] = new HashSet<string>(record.Ids(RecordFields.GrantedTo), StringComparer.Ordinal);
            }
        }

        var people = new List<(string PersonId, HashSet<string> Roles)>();

        foreach (var record in model.Records)
        {
            if (record.Derived || !string.Equals(record.Type, RecordTypes.Person, StringComparison.Ordinal))
            {
                continue;
            }

            var roles = new HashSet<string>(StringComparer.Ordinal);

            foreach (var actor in record.Ids(RecordFields.Actor))
            {
                if (rolesByActor.TryGetValue(actor, out var held))
                {
                    roles.UnionWith(held);
                }
            }

            people.Add((record.Id, roles));
        }

        var forbiddenStatus = ForbiddenStatusOf(model);
        var result = new Dictionary<string, UseCaseFacts>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record.Derived
                || !string.Equals(record.Type, RecordTypes.UseCase, StringComparison.Ordinal))
            {
                continue;
            }

            var permission = ModelBuilder.GrantedPermission(record);
            IReadOnlyList<string> lacking = [];

            if (permission is not null)
            {
                var grantedRoles = rolesByPermission.TryGetValue(permission, out var roles) ? roles : new HashSet<string>(StringComparer.Ordinal);
                lacking = people
                    .Where(person => !person.Roles.Overlaps(grantedRoles))
                    .Select(person => person.PersonId)
                    .ToList();
            }

            result[record.Id] = new UseCaseFacts(
                permission,
                lacking,
                forbiddenStatus,
                RequiredInputsOf(record),
                ReplayOf(record));
        }

        return result;
    }

    /// <summary>The HTTP status a forbidden answer carries in this project: the status the project declares for its forbidden refusal, else 403.</summary>
    /// <param name="model">The built project model holding the configuration and the refusal sets.</param>
    /// <returns>The declared forbidden status, or 403 when the project declares none.</returns>
    private static int ForbiddenStatusOf(ProjectModel model)
    {
        if (model.Config.RefusalStatuses.TryGetValue(model.Config.ForbiddenCode, out var declared))
        {
            return declared;
        }

        foreach (var entry in model.RefusalSets)
        {
            if (string.Equals(entry.Code, model.Config.ForbiddenCode, StringComparison.Ordinal) && entry.Status is { } status)
            {
                return status;
            }
        }

        return 403;
    }

    /// <summary>The names of the required inputs a use case declares, in declaration order and without repeats.</summary>
    /// <param name="record">The use case record whose inputs are read.</param>
    /// <returns>The required input names; empty when the use case declares none.</returns>
    private static List<string> RequiredInputsOf(Record record)
    {
        var names = new List<string>();

        foreach (var input in record.Objects(RecordFields.Inputs))
        {
            if (input.TryGetProperty(RecordFields.Required, out var required)
                && required.ValueKind == JsonValueKind.True
                && input.TryGetProperty(RecordFields.Name, out var name)
                && name.ValueKind == JsonValueKind.String
                && name.GetString() is { Length: > 0 } text
                && !names.Contains(text, StringComparer.Ordinal))
            {
                names.Add(text);
            }
        }

        return names;
    }

    /// <summary>The required input names the facts of one use case carry, or none when the model holds no facts for it.</summary>
    /// <param name="factsByUseCase">The facts each use case record states, by use-case id.</param>
    /// <param name="ownerId">The use-case id whose required inputs are read.</param>
    /// <returns>The required input names, or an empty list.</returns>
    private static IReadOnlyList<string> RequiredInputsOf(IReadOnlyDictionary<string, UseCaseFacts> factsByUseCase, string ownerId) =>
        factsByUseCase.TryGetValue(ownerId, out var facts) ? facts.RequiredInputs : [];

    /// <summary>The replay a use case states for a repeat of its command, or null when it states none.</summary>
    /// <param name="record">The use case record whose idempotency is read.</param>
    /// <returns>The stated replay answer, or null when the idempotency states none.</returns>
    private static string? ReplayOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
            || idempotency.ValueKind != JsonValueKind.Object
            || !idempotency.TryGetProperty(RecordFields.Replay, out var replay)
            || replay.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return replay.GetString() is { Length: > 0 } text ? text : null;
    }

    /// <summary>Gets a fresh session seeded from the cached sign-in snapshot of one cast person.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe that needs the session.</param>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <returns>The session, or null when the sign-in failed and this probe was reported.</returns>
    private static ProbeSession? SessionFor(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        string? person)
    {
        var key = person ?? string.Empty;

        if (failedPersons.TryGetValue(key, out var stored))
        {
            findings.Add(SignInFinding(probe, person, stored));
            return null;
        }

        try
        {
            return cache.SignInCached(person, baseUrl, config.Verify.SignIn, verifyValues, config.Verify.Headers);
        }
        catch (ProbeUnreachableException exception)
        {
            failedPersons.TryAdd(key, exception.Message);
            findings.Add(SignInFinding(probe, person, exception.Message));
            return null;
        }
    }

    /// <summary>Signs one cast person in fresh, for a race matrix that must not reuse a cached sign-in.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe that needs the session.</param>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <returns>The fresh session, or null when the sign-in failed and this probe was reported.</returns>
    private static ProbeSession? FreshSession(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        string? person)
    {
        var key = person ?? string.Empty;

        if (failedPersons.TryGetValue(key, out var stored))
        {
            findings.Add(SignInFinding(probe, person, stored));
            return null;
        }

        try
        {
            return ProbeSession.SignIn(person, baseUrl, config.Verify.SignIn, verifyValues, config.Verify.Headers);
        }
        catch (ProbeUnreachableException exception)
        {
            failedPersons.TryAdd(key, exception.Message);
            findings.Add(SignInFinding(probe, person, exception.Message));
            return null;
        }
    }

    /// <summary>The idempotency-failed finding one repeat carries.</summary>
    /// <param name="probe">The probe whose repeat ran.</param>
    /// <param name="message">The finding message.</param>
    /// <returns>The finding.</returns>
    private static Finding IdempotencyFinding(ProbeCase probe, string message) => new(
        "idempotency-failed",
        message,
        probe.File,
        probe.Line,
        probe.ScenarioId);

    /// <summary>Sends one request twice in sequence and judges the repeat by the replay the command states.</summary>
    /// <param name="session">The session the two requests share.</param>
    /// <param name="request">The resolved probe request to send twice.</param>
    /// <param name="replay">The replay the idempotency states for a repeat, or null when it states none.</param>
    /// <param name="probe">The probe whose request repeats.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <returns>Whether the parallel repeat still runs, the matrix settled, or the host was unreachable.</returns>
    private static RepeatOutcome RunSequentialRepeat(
        ProbeSession session,
        ResolvedProbeRequest request,
        string? replay,
        ProbeCase probe,
        List<Finding> findings)
    {
        int firstStatus;
        string firstBody;

        try
        {
            (firstStatus, firstBody) = session.Send(request);
        }
        catch (ProbeUnreachableException)
        {
            findings.Add(new Finding(
                "probe-unreachable",
                $"Probe '{probe.ScenarioId}' could not reach the host for the sequential repeat.",
                probe.File,
                probe.Line,
                probe.ScenarioId));
            return RepeatOutcome.Unreachable;
        }

        if (firstStatus is >= 500 and <= 599)
        {
            findings.Add(IdempotencyFinding(probe, $"Probe '{probe.ScenarioId}' answered {firstStatus} to the first request; a repeatable command must not fail with a server error."));
            return RepeatOutcome.Settled;
        }

        if (firstStatus is < 200 or > 299)
        {
            // The first request refused, so no success exists to repeat and idempotency has nothing to prove here.
            return RepeatOutcome.Settled;
        }

        if (replay is not ("returns-first-result" or "refuses" or "acts-again"))
        {
            return RepeatOutcome.Continue;
        }

        int secondStatus;
        string secondBody;

        try
        {
            (secondStatus, secondBody) = session.Send(request);
        }
        catch (ProbeUnreachableException)
        {
            findings.Add(new Finding(
                "probe-unreachable",
                $"Probe '{probe.ScenarioId}' could not reach the host for the sequential repeat.",
                probe.File,
                probe.Line,
                probe.ScenarioId));
            return RepeatOutcome.Unreachable;
        }

        if (secondStatus is >= 500 and <= 599)
        {
            findings.Add(IdempotencyFinding(probe, $"Probe '{probe.ScenarioId}' answered {secondStatus} to the sequential repeat; an idempotent command must not fail a repeat with a server error."));
            return RepeatOutcome.Settled;
        }

        var secondSucceeded = secondStatus is >= 200 and <= 299;
        string? failure = null;

        if (replay == "returns-first-result" && secondSucceeded && !string.Equals(secondBody, firstBody, StringComparison.Ordinal))
        {
            failure = $"Probe '{probe.ScenarioId}' states replay 'returns-first-result' but the sequential repeat answered a different success body; a repeat must return the first result.";
        }
        else if (replay == "returns-first-result" && !secondSucceeded)
        {
            failure = $"Probe '{probe.ScenarioId}' states replay 'returns-first-result' but the sequential repeat answered {secondStatus}; a repeat must return the first result.";
        }
        else if (replay == "refuses" && secondSucceeded)
        {
            failure = $"Probe '{probe.ScenarioId}' states replay 'refuses' but the sequential repeat succeeded with {secondStatus}; a repeat must refuse.";
        }
        else if (replay == "acts-again" && !secondSucceeded)
        {
            failure = $"Probe '{probe.ScenarioId}' states replay 'acts-again' but the sequential repeat refused with {secondStatus}; a repeat must act again.";
        }

        if (failure is not null)
        {
            findings.Add(IdempotencyFinding(probe, failure));
            return RepeatOutcome.Settled;
        }

        return RepeatOutcome.Continue;
    }

    /// <summary>The access-limit-failed finding one anonymous replay carries, or null when it answered 401.</summary>
    /// <param name="probe">The probe whose replay ran.</param>
    /// <param name="expectedStatus">The status the probe expects as its signed-in caller.</param>
    /// <param name="person">The cast person id the probe names.</param>
    /// <param name="status">The status the anonymous replay answered.</param>
    /// <returns>The finding, or null when the replay answered 401.</returns>
    private static Finding? AnonymousAccessFinding(ProbeCase probe, int expectedStatus, string person, int status)
    {
        if (status == 401)
        {
            return null;
        }

        var message = status is >= 200 and <= 299
            ? $"Probe '{probe.ScenarioId}' expects {expectedStatus} as {person} and answers {status} with no session; an anonymous caller reaches the use case."
            : $"Probe '{probe.ScenarioId}' expects {expectedStatus} as {person} and answers {status} with no session; an anonymous caller must answer 401.";

        return new Finding("access-limit-failed", message, probe.File, probe.Line, probe.ScenarioId);
    }

    /// <summary>The access-limit-failed finding one wrong-role replay carries, or null when it answered the declared forbidden status.</summary>
    /// <param name="probe">The probe whose replay ran.</param>
    /// <param name="expectedStatus">The status the probe expects as its caller.</param>
    /// <param name="person">The cast person id the probe names.</param>
    /// <param name="wrongRolePerson">The cast person id that lacks the grant and replayed.</param>
    /// <param name="facts">The facts of the carrying use case, holding the grant and the declared forbidden status.</param>
    /// <param name="status">The status the wrong-role replay answered.</param>
    /// <returns>The finding, or null when the replay answered the declared forbidden status.</returns>
    private static Finding? WrongRoleFinding(ProbeCase probe, int expectedStatus, string person, string wrongRolePerson, UseCaseFacts facts, int status)
    {
        if (status == facts.ForbiddenStatus)
        {
            return null;
        }

        var message = status is >= 200 and <= 299
            ? $"Probe '{probe.ScenarioId}' expects {expectedStatus} as {person} and answers {status} as {wrongRolePerson}; a caller without {facts.Permission} reaches the use case."
            : $"Probe '{probe.ScenarioId}' expects {expectedStatus} as {person} and answers {status} as {wrongRolePerson}; a caller without {facts.Permission} must answer {facts.ForbiddenStatus}.";

        return new Finding("access-limit-failed", message, probe.File, probe.Line, probe.ScenarioId);
    }

    /// <summary>The finding one probe carries when its cast person could not sign in.</summary>
    /// <param name="probe">The probe whose sign-in failed.</param>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <param name="message">The sign-in failure message.</param>
    /// <returns>The probe-unreachable finding.</returns>
    private static Finding SignInFinding(ProbeCase probe, string? person, string message) => new(
        "probe-unreachable",
        $"Probe '{probe.ScenarioId}' could not sign '{person ?? "anonymous"}' in: {ShortReason(message)}",
        probe.File,
        probe.Line,
        probe.ScenarioId);

    /// <summary>The unreachable finding for one probe whose replay never reached the host.</summary>
    /// <param name="probe">The probe whose replay failed.</param>
    /// <param name="exception">The failure that stopped the request.</param>
    /// <returns>The probe-unreachable finding.</returns>
    private static Finding Unreachable(ProbeCase probe, ProbeUnreachableException exception) => new(
        "probe-unreachable",
        $"Probe '{probe.ScenarioId}' could not reach the host: {ShortReason(exception.Message)}",
        probe.File,
        probe.Line,
        probe.ScenarioId);

    /// <summary>The short person name without the person/ prefix, or null for anonymous.</summary>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <returns>The name without the prefix, the id when it carries none, or null for anonymous.</returns>
    private static string? ShortNameOf(string? person) =>
        person is null
            ? null
            : person.StartsWith("person/", StringComparison.Ordinal) ? person["person/".Length..] : person;

    /// <summary>The reason as one trimmed sentence without the trailing stop.</summary>
    /// <param name="message">The full failure message.</param>
    /// <returns>The trimmed message.</returns>
    private static string ShortReason(string message)
    {
        var trimmed = message.Trim();

        return trimmed.EndsWith('.') ? trimmed[..^1] : trimmed;
    }
}
