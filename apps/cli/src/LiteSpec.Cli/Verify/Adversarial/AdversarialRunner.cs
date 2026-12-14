using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Model;

namespace LiteSpec.Cli.Verify.Adversarial;

/// <summary>
///     Runs the three adversarial matrices over the collected probes: the access replay with no
///     session, the five parallel requests of an idempotent command, and the wrong-type and
///     oversized input variants of every object body. Read probes run in parallel batches on
///     sessions seeded from the one cached sign-in per cast person; each mutating probe runs
///     alone, so its five-request race matrix never overlaps another mutating probe.
/// </summary>
/// <follows>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</follows>
/// <follows>litespec/core/concurrency#store-idempotency-state-atomically</follows>
/// <follows>litespec/core/backend-application#separate-input-validation-from-invariants</follows>
internal static class AdversarialRunner
{
    /// <summary>How many parallel requests the race matrix sends for one probe.</summary>
    private const int RaceRepeatCount = 5;

    /// <summary>Runs the three matrices over the probes.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address the replays run against.</param>
    /// <param name="probes">The probes in run order.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <returns>The findings, in probe order with the access, race, then input finding of each probe.</returns>
    public static List<Finding> Run(
        ConsumerConfig config,
        string baseUrl,
        IReadOnlyList<ProbeCase> probes,
        IReadOnlySet<string> raceOwners)
    {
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
        var index = 0;

        while (index < probes.Count)
        {
            if (!IsReadProbe(probes[index]))
            {
                slots[index] = RunProbe(config, baseUrl, probes[index], raceOwners, cache, failedPersons);
                index++;
                continue;
            }

            var batchEnd = index + 1;

            while (batchEnd < probes.Count && IsReadProbe(probes[batchEnd]))
            {
                batchEnd++;
            }

            var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 4, 16) };
            Parallel.For(
                index,
                batchEnd,
                options,
                slot => slots[slot] = RunProbe(config, baseUrl, probes[slot], raceOwners, cache, failedPersons));
            index = batchEnd;
        }

        var findings = new List<Finding>();

        foreach (var slot in slots)
        {
            findings.AddRange(slot);
        }

        return findings;
    }

    /// <summary>Runs the three matrices of one probe, in access, race, then input order.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <param name="cache">The sign-in snapshots shared by the access and input matrices of this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <returns>The findings of this probe.</returns>
    private static List<Finding> RunProbe(
        ConsumerConfig config,
        string baseUrl,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons)
    {
        var findings = new List<Finding>();

        if (!RunAccess(config, baseUrl, cache, failedPersons, findings, probe))
        {
            return findings;
        }

        if (!RunRace(config, baseUrl, failedPersons, findings, probe, raceOwners))
        {
            return findings;
        }

        RunInput(config, baseUrl, cache, failedPersons, findings, probe);

        return findings;
    }

    /// <summary>Whether a probe can run beside sibling read probes: a read method outside the auth paths.</summary>
    /// <param name="probe">The probe to classify.</param>
    /// <returns>True for a GET, HEAD or OPTIONS probe whose path targets no auth endpoint.</returns>
    private static bool IsReadProbe(ProbeCase probe) =>
        !ProbeSession.IsAuthPath(probe.Path) && ProbeSession.IsReadMethod(probe.Method);

    /// <summary>Replays one probe with no session when it names a caller and expects success.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <returns>False when the host could not be reached, so the caller skips the later matrices of this probe.</returns>
    private static bool RunAccess(
        ConsumerConfig config,
        string baseUrl,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe)
    {
        if (probe.As is not { Length: > 0 } person || probe.Status is < 200 or > 299)
        {
            return true;
        }

        if (SessionFor(config, baseUrl, cache, failedPersons, findings, probe, null) is not { } anonymous)
        {
            return true;
        }

        using (anonymous)
        {
            var request = ResolvedProbeRequest.From(probe, VerifyValues.Of(config, baseUrl), ShortNameOf(person));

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

    /// <summary>Sends one probe of a keyed or stateful command five times at once.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    /// <param name="raceOwners">The use-case ids whose command carries key or state idempotency.</param>
    /// <returns>False when the host could not be reached, so the caller skips the input matrix of this probe.</returns>
    private static bool RunRace(
        ConsumerConfig config,
        string baseUrl,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe,
        IReadOnlySet<string> raceOwners)
    {
        // Only a write can run twice: a read probe on a command's scenario reads back what the command left, and a
        // read whose answer names its read moment differs per call by design.
        if (!raceOwners.Contains(probe.OwnerId) || ProbeSession.IsReadMethod(probe.Method))
        {
            return true;
        }

        // The race matrix signs in fresh and shares that one session across its five repeats. The caller runs
        // mutating probes one at a time, so this matrix never overlaps another mutating probe.
        if (FreshSession(config, baseUrl, failedPersons, findings, probe, probe.As) is not { } session)
        {
            return true;
        }

        using (session)
        {
            var request = ResolvedProbeRequest.From(probe, VerifyValues.Of(config, baseUrl), ShortNameOf(probe.As));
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
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe to replay.</param>
    private static void RunInput(
        ConsumerConfig config,
        string baseUrl,
        ProbeSignInCache cache,
        ConcurrentDictionary<string, string> failedPersons,
        List<Finding> findings,
        ProbeCase probe)
    {
        if (probe.Body is null)
        {
            return;
        }

        if (ResolvedProbeRequest.ResolveBody(probe.Body, VerifyValues.Of(config, baseUrl), ShortNameOf(probe.As)) is not { } resolved
            || JsonNode.Parse(resolved) is not { } body)
        {
            return;
        }

        var variants = AdversarialVariants.Build(body);

        if (variants.Count == 0)
        {
            return;
        }

        var template = ResolvedProbeRequest.From(probe, VerifyValues.Of(config, baseUrl), ShortNameOf(probe.As));

        // Each variant sends on a fresh session seeded from the cached sign-in, so a cookie one
        // variant's answer sets never reaches the next variant, and the person signs in once.
        foreach (var (label, bodyJson) in variants)
        {
            if (SessionFor(config, baseUrl, cache, failedPersons, findings, probe, probe.As) is not { } session)
            {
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
                    findings.Add(Unreachable(probe, exception));
                    return;
                }

                if (status is >= 500 and <= 599)
                {
                    findings.Add(new Finding(
                        "input-handling-failed",
                        $"Probe '{probe.ScenarioId}' variant '{label}' answered {status}; the product must validate the input.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                }
                else if (status is >= 200 and <= 299)
                {
                    findings.Add(new Finding(
                        "input-validation-failed",
                        $"Probe '{probe.ScenarioId}' variant '{label}' succeeds with the wrong type; the product must refuse it.",
                        probe.File,
                        probe.Line,
                        probe.ScenarioId));
                }
            }
        }
    }

    /// <summary>Gets a fresh session seeded from the cached sign-in snapshot of one cast person.</summary>
    /// <param name="config">The consumer configuration holding the verify block.</param>
    /// <param name="baseUrl">The API host address.</param>
    /// <param name="cache">The sign-in snapshots shared by this run.</param>
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe that needs the session.</param>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <returns>The session, or null when the sign-in failed and this probe was reported.</returns>
    private static ProbeSession? SessionFor(
        ConsumerConfig config,
        string baseUrl,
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
            return cache.SignInCached(person, baseUrl, config.Verify.SignIn, VerifyValues.Of(config, baseUrl), config.Verify.Headers);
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
    /// <param name="failedPersons">The cast person keys whose sign-in already failed, with the failure message.</param>
    /// <param name="findings">The findings of this probe so far.</param>
    /// <param name="probe">The probe that needs the session.</param>
    /// <param name="person">The cast person id, or null for anonymous.</param>
    /// <returns>The fresh session, or null when the sign-in failed and this probe was reported.</returns>
    private static ProbeSession? FreshSession(
        ConsumerConfig config,
        string baseUrl,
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
            return ProbeSession.SignIn(person, baseUrl, config.Verify.SignIn, VerifyValues.Of(config, baseUrl), config.Verify.Headers);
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
