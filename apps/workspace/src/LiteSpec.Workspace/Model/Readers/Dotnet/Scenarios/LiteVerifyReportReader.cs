using System.Globalization;
using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Scenarios;

/// <summary>
///     Reads structured NativeAOT LiteVerify JSON reports (<c>*.liteverify.json</c>) from
///     <c>paths.testResults</c> and <c>.litespec/verify/</c>, populating outcomes alongside
///     verification primitive kinds, fixture isolation modes, runs, seeds, and shrink traces.
/// </summary>
sealed class LiteVerifyReportReader : ITestRunReader
{
    /// <summary>The filename suffix identifying a LiteVerify JSON report.</summary>
    private const string ReportSuffix = ".liteverify.json";

    /// <summary>Reads all discovered LiteVerify JSON reports, or returns null when none exist.</summary>
    /// <param name="config">The consumer configuration locating test result directories.</param>
    /// <returns>The parsed test run, or null when no LiteVerify JSON report exists.</returns>
    public TestRun? Read(ConsumerConfig config)
    {
        var files = CollectReportFiles(config);
        if (files.Count == 0)
        {
            return null;
        }

        var run = new TestRun();
        foreach (var file in files)
        {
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
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object
                    || !root.TryGetProperty("results", out var results)
                    || results.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                run.Files.Add(PathText.Relative(config.Root, file));

                if (DateOf(StringOf(root, "generatedAtUtc")) is { } day
                    && (run.Date is null || string.CompareOrdinal(day, run.Date) > 0))
                {
                    run.Date = day;
                }

                foreach (var entry in results.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    IngestEntry(run, entry);
                }
            }
        }

        return run.Files.Count == 0 ? null : run;
    }

    /// <summary>Collects distinct <c>*.liteverify.json</c> files from configured result directories.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>Sorted absolute file paths.</returns>
    private static List<string> CollectReportFiles(ConsumerConfig config)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);

        void Scan(string directory)
        {
            if (directory.Length == 0 || !Directory.Exists(directory))
            {
                return;
            }

            foreach (var file in SourceTree.Files(directory, ".json"))
            {
                if (file.EndsWith(ReportSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(file);
                }
            }
        }

        Scan(config.TestResultsDir);

        if (config.Root.Length > 0)
        {
            Scan(Path.Combine(config.Root, ".litespec", "verify"));
        }

        return [.. found.OrderBy(path => path, StringComparer.Ordinal)];
    }

    /// <summary>Ingests one report result entry into <paramref name="run" />.</summary>
    /// <param name="run">The target test run.</param>
    /// <param name="entry">The JSON result entry.</param>
    private static void IngestEntry(TestRun run, JsonElement entry)
    {
        var id = StringOf(entry, "id") ?? "";
        var ns = StringOf(entry, "namespace") ?? "";
        var typeName = StringOf(entry, "typeName") ?? "";
        var methodName = StringOf(entry, "methodName") ?? "";
        var rawOutcome = StringOf(entry, "outcome") ?? "";
        if (rawOutcome.Length == 0)
        {
            return;
        }

        var normalizedOutcome = rawOutcome switch
        {
            "Passed" => "Passed",
            "Skipped" => "Skipped",
            "Failed" or "Falsified" or "Refuted" => "Failed",
            _ => rawOutcome,
        };

        var methodFullName = BuildMethodFullName(ns, typeName, methodName, id);
        if (methodFullName.Length == 0)
        {
            return;
        }

        var testKey = id.Length > 0 ? id : methodFullName;
        run.OutcomeByTest[testKey] = normalizedOutcome;
        run.MergeOutcome(run.OutcomeByMethod, methodFullName, normalizedOutcome);

        var bareId = StripParameterList(id);
        if (bareId.Length > 0 && !string.Equals(bareId, methodFullName, StringComparison.Ordinal))
        {
            run.MergeOutcome(run.OutcomeByMethod, bareId, normalizedOutcome);
        }

        run.Total++;
        if (normalizedOutcome == "Passed")
        {
            run.Passed++;
        }
        else if (normalizedOutcome == "Failed")
        {
            run.Failed++;
        }

        var counterexampleCount = entry.TryGetProperty("counterexample", out var cx)
            && cx.ValueKind == JsonValueKind.Object
            ? cx.EnumerateObject().Count()
            : 0;

        var record = new LiteVerifyExecutionRecord(
            Id: testKey,
            Kind: StringOf(entry, "kind") ?? "Test",
            IsolationMode: StringOf(entry, "isolationMode") ?? "",
            FixtureType: StringOf(entry, "fixtureType"),
            Runs: IntOf(entry, "runs", 1),
            MaxSteps: IntOf(entry, "maxSteps", 0),
            RootSeed: StringOf(entry, "rootSeed"),
            Outcome: rawOutcome,
            ShrinkSteps: IntOf(entry, "shrinkSteps", 0),
            CounterexampleCount: counterexampleCount,
            DurationMs: DoubleOf(entry, "durationMs"));

        run.LiteVerifyByMethod[methodFullName] = record;
        if (bareId.Length > 0)
        {
            run.LiteVerifyByMethod.TryAdd(bareId, record);
        }

        if (entry.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array)
        {
            foreach (var tag in tags.EnumerateArray())
            {
                if (tag.ValueKind == JsonValueKind.String
                    && tag.GetString() is { } text
                    && text.StartsWith("proves:", StringComparison.Ordinal))
                {
                    var claimed = text["proves:".Length..].Trim();
                    if (claimed.Length > 0)
                    {
                        run.MergeOutcome(run.OutcomeByScenario, claimed, normalizedOutcome);
                    }
                }
            }
        }
    }

    /// <summary>Builds the dotted fully qualified method name matching <c>DotnetScenarioReader</c>.</summary>
    /// <param name="ns">The declaring namespace.</param>
    /// <param name="typeName">The declaring type name.</param>
    /// <param name="methodName">The method name.</param>
    /// <param name="id">Fallback descriptor identifier.</param>
    /// <returns>The dotted method full name.</returns>
    private static string BuildMethodFullName(string ns, string typeName, string methodName, string id)
    {
        if (typeName.Length > 0 && methodName.Length > 0)
        {
            var normalizedType = typeName.Replace('+', '.');
            return ns.Length > 0
                ? $"{ns}.{normalizedType}.{methodName}"
                : $"{normalizedType}.{methodName}";
        }

        return StripParameterList(id);
    }

    /// <summary>Strips parameter arguments from a descriptor identifier.</summary>
    /// <param name="value">The raw descriptor identifier.</param>
    /// <returns>The dotted identifier without arguments.</returns>
    private static string StripParameterList(string value)
    {
        var paren = value.IndexOf('(');
        var bare = paren >= 0 ? value[..paren].Trim() : value.Trim();
        return bare.Replace('+', '.');
    }

    /// <summary>Reads a string JSON property or null.</summary>
    /// <param name="obj">The JSON object.</param>
    /// <param name="name">Property name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? StringOf(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Reads an integer JSON property or fallback.</summary>
    /// <param name="obj">The JSON object.</param>
    /// <param name="name">Property name.</param>
    /// <param name="fallback">Default value when absent.</param>
    /// <returns>The parsed integer value.</returns>
    private static int IntOf(JsonElement obj, string name, int fallback) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed)
            ? parsed
            : fallback;

    /// <summary>Reads a floating-point JSON property or zero.</summary>
    /// <param name="obj">The JSON object.</param>
    /// <param name="name">Property name.</param>
    /// <returns>The parsed double value.</returns>
    private static double DoubleOf(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var parsed)
            ? parsed
            : 0d;

    /// <summary>Extracts yyyy-MM-dd from an ISO-8601 timestamp.</summary>
    /// <param name="stamp">The timestamp string.</param>
    /// <returns>The yyyy-MM-dd date, or null.</returns>
    private static string? DateOf(string? stamp)
    {
        if (stamp is not { Length: >= 10 })
        {
            return null;
        }

        var day = stamp[..10];
        return DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? day
            : null;
    }
}
