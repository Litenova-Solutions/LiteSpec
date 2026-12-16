using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Cli.Verify.Full;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Readers.Verify;

/// <summary>
///     Reads test outcomes from the verify reports: the probe entries of
///     <c>.litespec/verify/report.json</c> and of
///     <c>.litespec/verify/full-report.json</c> merge into one run, so a probe
///     run proves its scenario whether verify ran alone or through the full
///     verification. Absent when no report holds a probe outcome.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
sealed class ProbeRunReader : ITestRunReader
{
    /// <summary>Reads the run, or null when no verify report exists or no probe in either report ran.</summary>
    /// <param name="config">The consumer configuration that locates the roots and files to read.</param>
    /// <returns>The test run, or null when no result file exists or no probe in it ran.</returns>
    public TestRun? Read(ConsumerConfig config)
    {
        TestRun? run = null;

        foreach (var relative in new[] { ProbeReport.RelativePath, FullVerifyReport.RelativePath })
        {
            var file = Path.Combine(config.Root, relative.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(file))
            {
                continue;
            }

            JsonDocument document;

            try
            {
                document = JsonDocument.Parse(File.ReadAllBytes(file));
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                continue;
            }

            using (document)
            {
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var probes = ProbesOf(document.RootElement);

                if (probes.Count == 0)
                {
                    continue;
                }

                run ??= new TestRun();
                run.Files.Add(PathText.Relative(config.Root, file));
                run.Date ??= DateOf(document.RootElement) ?? FileDate(file);

                var unreachable = SubjectsOf(document.RootElement, "probe-unreachable");

                foreach (var probe in probes)
                {
                    var scenario = TextOf(probe, "scenario") ?? TextOf(probe, "scenarioId");

                    if (scenario is not { Length: > 0 })
                    {
                        continue;
                    }

                    if (OutcomeOf(probe, scenario, unreachable) is not { } outcome)
                    {
                        continue;
                    }

                    run.MergeOutcome(run.OutcomeByTest, scenario, outcome);
                    run.MergeOutcome(run.OutcomeByScenario, scenario, outcome);
                }
            }
        }

        if (run is null || run.OutcomeByTest.Count == 0)
        {
            return null;
        }

        run.Total = run.OutcomeByTest.Count;
        run.Passed = run.OutcomeByTest.Values.Count(outcome => outcome == "Passed");
        run.Failed = run.OutcomeByTest.Values.Count(outcome => outcome == "Failed");

        return run;
    }

    /// <summary>
    ///     Every probe entry a verify report states: the entries of every
    ///     <c>probes</c> array in the document, wherever it sits, in document
    ///     order. The entries stay valid for the lifetime of the parsed document.
    /// </summary>
    /// <param name="root">The parsed verify report document.</param>
    /// <returns>The probe entries the report states.</returns>
    private static List<JsonElement> ProbesOf(JsonElement root)
    {
        var probes = new List<JsonElement>();

        void Visit(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Object)
            {
                if (value.TryGetProperty("probes", out var entries) && entries.ValueKind == JsonValueKind.Array)
                {
                    foreach (var probe in entries.EnumerateArray())
                    {
                        if (probe.ValueKind == JsonValueKind.Object)
                        {
                            probes.Add(probe);
                        }
                    }
                }

                foreach (var property in value.EnumerateObject())
                {
                    Visit(property.Value);
                }
            }
            else if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in value.EnumerateArray())
                {
                    Visit(item);
                }
            }
        }

        Visit(root);

        return probes;
    }

    /// <summary>The string a JSON object property holds, or null when it holds none.</summary>
    /// <param name="holder">The JSON object to read.</param>
    /// <param name="name">The property name to read.</param>
    /// <returns>The property text, or null.</returns>
    private static string? TextOf(JsonElement holder, string name) =>
        holder.ValueKind == JsonValueKind.Object
        && holder.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>
    ///     The outcome one probe answers to, or null when the probe never ran: the stated result when the
    ///     report carries one, else failed when the report states no result for the probe, and null when
    ///     the probe could not reach the host. A missing result never reads as passed.
    /// </summary>
    /// <param name="probe">The probe entry of the verify report.</param>
    /// <param name="scenario">The scenario identifier the probe proves.</param>
    /// <param name="unreachable">The scenarios a probe-unreachable finding names.</param>
    /// <returns>The outcome as the run writes it, or null when the probe never ran.</returns>
    private static string? OutcomeOf(JsonElement probe, string scenario, HashSet<string> unreachable)
    {
        if (probe.TryGetProperty("result", out var stated)
            && stated.ValueKind == JsonValueKind.String
            && stated.GetString() is { Length: > 0 } text)
        {
            var normalized = text.Trim().ToLowerInvariant();

            if (normalized == "unreachable")
            {
                return null;
            }

            if (normalized is "failed" or "fail")
            {
                return "Failed";
            }

            if (normalized is "passed" or "pass")
            {
                return "Passed";
            }
        }

        if (unreachable.Contains(scenario))
        {
            return null;
        }

        // The report states no usable result for this probe, so it proves no pass for the probe:
        // it reads as failed rather than passed by default.
        return "Failed";
    }

    /// <summary>The scenarios the findings of one code name: every finding subject the code marks.</summary>
    /// <param name="root">The parsed report document.</param>
    /// <param name="code">The finding code to keep, such as probe-failed.</param>
    /// <returns>The scenario identifiers the code marks.</returns>
    private static HashSet<string> SubjectsOf(JsonElement root, string code)
    {
        var subjects = new HashSet<string>(StringComparer.Ordinal);

        if (!root.TryGetProperty("findings", out var findings) || findings.ValueKind != JsonValueKind.Array)
        {
            return subjects;
        }

        foreach (var finding in findings.EnumerateArray())
        {
            if (finding.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (!finding.TryGetProperty("code", out var found)
                || found.ValueKind != JsonValueKind.String
                || found.GetString() != code)
            {
                continue;
            }

            if (finding.TryGetProperty("subject", out var subject)
                && subject.ValueKind == JsonValueKind.String
                && subject.GetString() is { Length: > 0 } scenario)
            {
                subjects.Add(scenario);
            }
        }

        return subjects;
    }

    /// <summary>The report run date, yyyy-MM-dd, or null when the report states none.</summary>
    /// <param name="root">The parsed report document.</param>
    /// <returns>The yyyy-MM-dd run date, or null when the report states no valid date.</returns>
    private static string? DateOf(JsonElement root)
    {
        if (!root.TryGetProperty("date", out var stated)
            || stated.ValueKind != JsonValueKind.String
            || stated.GetString() is not { } stamp
            || stamp.Length < 10)
        {
            return null;
        }

        var day = stamp[..10];

        return DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? day
            : null;
    }

    /// <summary>The file last write day in UTC, as yyyy-MM-dd.</summary>
    /// <param name="file">The run file path whose last write day is wanted.</param>
    /// <returns>A yyyy-MM-dd text built from the file last write time in UTC.</returns>
    private static string FileDate(string file) =>
        File.GetLastWriteTimeUtc(file).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
