using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Design;

/// <summary>
///     The <c>litespec design check</c> command: the pre-code design gate over a consumer's records.
///     It runs the sixteen specification-smell checks, prints split-candidate recommendations and the
///     projected sync readiness, and writes nothing.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
static class DesignCheckCommand
{
    /// <summary>The usage text for the design command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage:
          litespec design check --root <consumer> [--format text|json] [--strict]
          litespec design --help

        Runs the pre-code design gate: sixteen records-only specification-smell checks, split-candidate
        recommendations for records past a breadth limit, and the projected sync readiness of the
        configured sync targets. The gate reads records only, so it runs before any application code
        exists, and it writes nothing.

          --root      The consumer repository to read. Defaults to the working directory.
          --format    Output format: text or json. Defaults to text.
          --strict    Promote review-level smells (transition guards, cross-module payloads and
                      unrenderable sync targets) to blocking findings.
          --help      Print this text and exit.

        Exit codes: 0 no blocking finding, 1 a blocking finding, 2 usage error or a record file that does not parse.
        """;

    /// <summary>Runs the design command: check is its one subcommand.</summary>
    /// <param name="args">The command arguments, the subcommand first.</param>
    /// <returns>The exit code: 0 for no blocking finding, 1 for a blocking finding, 2 for a usage error or an unparsable record file.</returns>
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            CliHost.Out.WriteLine(Usage);
            return 2;
        }

        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (args[0] != "check")
        {
            return CommandFailure.UsageError($"Unknown design command '{args[0]}'.", Usage, CommandFailure.WantsJson(args));
        }

        var parsed = CliArgs.Parse(args[1..], ["--strict"], ["--root", "--format"], maxPositionals: 0);
        var json = parsed.Json;
        var usageError = parsed.Error ?? parsed.FormatError;

        if (parsed.Help && usageError is null)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (usageError is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json);
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json, out var openExit);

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
            return CommandFailure.Fail($"Record files do not parse: {string.Join(", ", invalid)}.", json, 2);
        }

        var result = DesignChecks.Run(model, new DesignChecks.Options(Strict: parsed.Has("--strict")));

        if (json)
        {
            CliHost.Out.WriteLine(CliJson.Serialize(DesignChecks.ToJson(result)));
        }
        else
        {
            WriteText(result);
        }

        return result.BlockingCount > 0 ? 1 : 0;
    }

    /// <summary>Writes the text form: blocking findings first, then covered, split candidates and readiness.</summary>
    /// <param name="result">The review outcome to print.</param>
    static void WriteText(DesignChecks.Result result)
    {
        var config = result.Config;

        foreach (var finding in result.Findings
            .Where(finding => DesignChecks.EffectiveLevel(finding.Code, config, result.Strict) == "G")
            .Concat(result.Findings.Where(finding => DesignChecks.EffectiveLevel(finding.Code, config, result.Strict) != "G")))
        {
            CliHost.Out.WriteLine(FindingLine(finding, config, result.Strict, false));
        }

        foreach (var finding in result.Covered)
        {
            CliHost.Out.WriteLine(FindingLine(finding, config, result.Strict, true));
        }

        if (result.Candidates.Count > 0)
        {
            CliHost.Out.WriteLine();
            CliHost.Out.WriteLine($"Split candidates ({result.Candidates.Count}):");

            foreach (var candidate in result.Candidates)
            {
                CliHost.Out.WriteLine($"- {candidate.Kind} {candidate.RecordId}: {candidate.Recommendation}");
            }
        }

        CliHost.Out.WriteLine();
        CliHost.Out.WriteLine($"Projected sync readiness: {result.Readiness.OverallPercent}% ({result.Readiness.Generated} of {result.Readiness.Total} renderable).");

        foreach (var kind in result.Readiness.Kinds)
        {
            CliHost.Out.WriteLine($"  {kind.Kind}: {kind.Percent}% ({kind.Generated} of {kind.Total}).");
        }

        CliHost.Out.WriteLine($"{result.Findings.Count} findings, {result.BlockingCount} blocking, {result.Covered.Count} covered.");
    }

    /// <summary>One finding line in the form every block of the opening report uses.</summary>
    /// <param name="finding">The finding to print.</param>
    /// <param name="config">The consumer configuration, for the relative path.</param>
    /// <param name="strict">Whether the review ran strict.</param>
    /// <param name="covered">Whether a waiver covers the finding.</param>
    /// <returns>The finding line.</returns>
    static string FindingLine(Finding finding, ConsumerConfig config, bool strict, bool covered)
    {
        var level = DesignChecks.EffectiveLevel(finding.Code, config, strict);
        var tag = covered ? $"covered {level}" : level;
        return $"{PathText.Relative(config.Root, finding.Path)}:{finding.Line} [{tag}] [{finding.Code}] {finding.Message}";
    }

    /// <summary>Whether a model problem is a record file that does not parse.</summary>
    /// <param name="finding">The problem to test.</param>
    /// <returns>True for a parse failure, false for any other record shape problem.</returns>
    static bool IsParseFailure(Finding finding) =>
        finding.Message.Contains("could not be read", StringComparison.Ordinal)
        || finding.Message.StartsWith("The glossary is not YAML", StringComparison.Ordinal);
}
