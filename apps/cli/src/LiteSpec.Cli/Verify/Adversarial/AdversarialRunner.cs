using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Model;

namespace LiteSpec.Cli.Verify.Adversarial;

/// <summary>
///     Runs the adversarial matrices over the collected probes: the access replay with no
///     session, the wrong-role replay as a cast person who lacks the use case access grant,
///     the five parallel requests of an idempotent command, and the wrong-type and oversized
///     input variants of every object body. Read probes run in parallel batches on sessions
///     seeded from the one cached sign-in per cast person; each mutating probe runs alone, so
///     its five-request race matrix never overlaps another mutating probe.
/// </summary>
/// <follows>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</follows>
/// <follows>litespec/core/concurrency#store-idempotency-state-atomically</follows>
/// <follows>litespec/core/backend-application#separate-input-validation-from-invariants</follows>
internal static class AdversarialRunner
{
    /// <summary>How many parallel requests the race matrix sends for one probe.</summary>
    private const int RaceRepeatCount = 5;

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
        RunCore(config, baseUrl, probes, raceOwners, WrongRolePeopleByUseCase(model));

    /// <summary>Runs the adversarial matrices over the probes with the wrong-role people already read.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address the replays run against.</param>
    /// <param name="probes">The probes in run order.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="wrongRolePeople">The grant each use case names and the cast people who lack it, in cast order, by use-case id.</param>
    /// <returns>The findings, in probe order with the access, wrong-role, race, then input finding of each probe.</returns>
    private static List<Finding> RunCore(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyList<ProbeCase> probes,
        IReadOnlySet<string> raceOwners,
        IReadOnlyDictionary<string, (string Permission, IReadOnlyList<string> People)> wrongRolePeople)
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
                slot => slots[slot] = RunProbe(config, baseUrl, values, probes[slot], raceOwners, cache, failedPersons, wrongRolePeople));
        }

        foreach (var slot in serialIndices)
        {
            slots[slot] = RunProbe(config, baseUrl, values, probes[slot], raceOwners, cache, failedPersons, wrongRolePeople);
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
    /// <param name="wrongRolePeople">The grant each use case names and the cast people who lack it, in cast order, by use-case id.</param>
    /// <returns>The findings of this probe.</returns>
    private static List<Finding> RunProbe(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> values,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        IReadOnlyDictionary<string, (string Permission, IReadOnlyList<string> People)> wrongRolePeople)
    {
        if (probe.Steps.Count > 1)
        {
            return RunMultiStepProbe(config, baseUrl, values, probe, raceOwners, cache, failedPersons, wrongRolePeople);
        }

        var findings = new List<Finding>();

        if (!RunAccess(config, baseUrl, values, cache, failedPersons, findings, probe))
        {
            return findings;
        }

        if (!RunWrongRole(config, baseUrl, values, cache, failedPersons, findings, probe, wrongRolePeople))
        {
            return findings;
        }

        if (!RunRace(config, baseUrl, values, failedPersons, findings, probe, raceOwners))
        {
            return findings;
        }

        RunInput(config, baseUrl, values, cache, failedPersons, findings, probe);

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
    /// <param name="wrongRolePeople">The grant each use case names and the cast people who lack it, in cast order, by use-case id.</param>
    /// <returns>The findings of this probe.</returns>
    private static List<Finding> RunMultiStepProbe(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> values,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        IReadOnlyDictionary<string, (string Permission, IReadOnlyList<string> People)> wrongRolePeople)
    {
        var findings = new List<Finding>();

        if (!RunMultiAccess(config, baseUrl, values, cache, failedPersons, findings, probe))
        {
            return findings;
        }

        if (!RunMultiWrongRole(config, baseUrl, values, cache, failedPersons, findings, probe, wrongRolePeople))
        {
            return findings;
        }

        if (!RunMultiRace(config, baseUrl, values, failedPersons, findings, probe, raceOwners, cache))
        {
            return findings;
        }

        RunMultiInput(config, baseUrl, values, cache, failedPersons, findings, probe);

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

                if (status is >= 200 and <= 299)
                {
                    findings.Add(new Finding(
                        "access-limit-failed",
                        $"Probe '{probe.ScenarioId}' expects {final.Status} as {person} and answers {status} with no session; an anonymous caller reaches the use case.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                }
            }

            return true;
        }
        finally
        {
            DisposeSessions(sessions);
        }
    }

    /// <summary>Replays the final step of one multi-step probe as a cast person who lacks its grant when it names a caller and expects success.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The multi-step probe to replay.</param>
    /// <param name="wrongRolePeople">The grant each use case names and the cast people who lack it, in cast order, by use-case id.</param>
    /// <returns>False when the replay cannot continue, so the caller skips the later matrices of this probe.</returns>
    private static bool RunMultiWrongRole(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlyDictionary<string, (string Permission, IReadOnlyList<string> People)> wrongRolePeople)
    {
        var final = probe.Steps[^1];

        if (final.As is not { Length: > 0 } person || final.Status is < 200 or > 299)
        {
            return true;
        }

        if (!wrongRolePeople.TryGetValue(probe.OwnerId, out var wrongRole))
        {
            return true;
        }

        var wrongRolePerson = wrongRole.People.FirstOrDefault(candidate => !string.Equals(candidate, person, StringComparison.Ordinal));

        if (wrongRolePerson is null)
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

            // A contender who cannot sign in proves nothing about access, so that failure stays out of the findings.
            var signInFindings = new List<Finding>();

            if (SessionFor(config, baseUrl, verifyValues, cache, failedPersons, signInFindings, probe, wrongRolePerson) is not { } session)
            {
                return true;
            }

            using (session)
            {
                var request = ResolvedProbeRequest.From(final, values, ShortNameOf(person));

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

                if (status is >= 200 and <= 299)
                {
                    findings.Add(new Finding(
                        "access-limit-failed",
                        $"Probe '{probe.ScenarioId}' expects {final.Status} as {person} and answers {status} as {wrongRolePerson}; a caller without {wrongRole.Permission} reaches the use case.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                }
            }

            return true;
        }
        finally
        {
            DisposeSessions(sessions);
        }
    }

    /// <summary>Sends the final step of one multi-step probe five times at once when its command carries idempotency.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The multi-step probe to replay.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <returns>False when the host could not be reached, so the caller skips the input matrix of this probe.</returns>
    private static bool RunMultiRace(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners,
        ProbeSignInCache cache)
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

                if (bodies.Count > 1)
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
    private static void RunMultiInput(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe)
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

                var variants = AdversarialVariants.Build(body);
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

                var variants = AdversarialVariants.Build(body);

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
                    $"Probe '{probe.ScenarioId}' variant '{variant.Label}' succeeds with the wrong type; the product must refuse it.",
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

            if (status is >= 200 and <= 299)
            {
                findings.Add(new Finding(
                    "access-limit-failed",
                    $"Probe '{probe.ScenarioId}' expects {probe.Status} as {person} and answers {status} with no session; an anonymous caller reaches the use case.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
            }
        }

        return true;
    }

    /// <summary>Replays one probe as a cast person who lacks its grant when it names a caller and expects success.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <param name="wrongRolePeople">The grant each use case names and the cast people who lack it, in cast order, by use-case id.</param>
    /// <returns>False when the host could not be reached, so the caller skips the later matrices of this probe.</returns>
    private static bool RunWrongRole(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlyDictionary<string, (string Permission, IReadOnlyList<string> People)> wrongRolePeople)
    {
        if (probe.As is not { Length: > 0 } person || probe.Status is < 200 or > 299)
        {
            return true;
        }

        if (!wrongRolePeople.TryGetValue(probe.OwnerId, out var wrongRole))
        {
            return true;
        }

        var wrongRolePerson = wrongRole.People.FirstOrDefault(candidate => !string.Equals(candidate, person, StringComparison.Ordinal));

        if (wrongRolePerson is null)
        {
            return true;
        }

        // A contender who cannot sign in proves nothing about access, so that failure stays out of the findings.
        var signInFindings = new List<Finding>();

        if (SessionFor(config, baseUrl, verifyValues, cache, failedPersons, signInFindings, probe, wrongRolePerson) is not { } session)
        {
            return true;
        }

        using (session)
        {
            var request = ResolvedProbeRequest.From(probe, verifyValues, ShortNameOf(person));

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

            if (status is >= 200 and <= 299)
            {
                findings.Add(new Finding(
                    "access-limit-failed",
                    $"Probe '{probe.ScenarioId}' expects {probe.Status} as {person} and answers {status} as {wrongRolePerson}; a caller without {wrongRole.Permission} reaches the use case.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
            }
        }

        return true;
    }

    /// <summary>Sends one probe of a keyed or stateful command five times at once.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="verifyValues">The fixed values a path or body names as {name}.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <returns>False when the host could not be reached, so the caller skips the input matrix of this probe.</returns>
    private static bool RunRace(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners)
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

            if (bodies.Count > 1)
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
    private static void RunInput(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyDictionary<string, string> verifyValues,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe)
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

        var variants = AdversarialVariants.Build(body);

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
                        $"Probe '{probe.ScenarioId}' variant '{label}' succeeds with the wrong type; the product must refuse it.",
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

    /// <summary>The cast people who lack each use case grant, through person to actor to held roles to granted roles.</summary>
    /// <param name="model">The built project model holding the cast, actors, permissions and use cases.</param>
    /// <returns>The permission each use case grant names and the people who lack it, in cast order, by use-case id. A use case whose grant names no permission, or that every person holds, has no entry.</returns>
    private static Dictionary<string, (string Permission, IReadOnlyList<string> People)> WrongRolePeopleByUseCase(ProjectModel model)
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

        var result = new Dictionary<string, (string Permission, IReadOnlyList<string> People)>(StringComparer.Ordinal);

        foreach (var record in model.Records)
        {
            if (record.Derived
                || !string.Equals(record.Type, RecordTypes.UseCase, StringComparison.Ordinal)
                || ModelBuilder.GrantedPermission(record) is not { } permission)
            {
                continue;
            }

            var grantedRoles = rolesByPermission.TryGetValue(permission, out var roles) ? roles : new HashSet<string>(StringComparer.Ordinal);
            var lacking = people
                .Where(person => !person.Roles.Overlaps(grantedRoles))
                .Select(person => person.PersonId)
                .ToList();

            if (lacking.Count > 0)
            {
                result[record.Id] = (permission, lacking);
            }
        }

        return result;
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
