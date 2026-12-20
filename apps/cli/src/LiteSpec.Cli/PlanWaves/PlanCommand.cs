using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using LiteSpec.Standards;

namespace LiteSpec.Cli.PlanWaves;

/// <summary>
///     The <c>litespec plan</c> command: emits conflict-free parallel slices and a
///     <c>plan-compile</c>-compatible <c>ledger.tsv</c> from the model graph,
///     <c>litespec check --format json</c> findings, or a git diff.
/// </summary>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
internal static class PlanCommand
{
    /// <summary>The usage text for the plan command.</summary>
    public const string Usage = """
        Usage: litespec plan [--root <consumer>] [--format text|json|ledger] [--from-findings <path>] [--since <ref>] [--workers <n>] [--out <dir>] [--output <path>] [--help]

        Emits conflict-free parallel implementation slices and wave order from the project model,
        from a litespec check --format json findings file, or scoped to changes since a git revision.

          --root           The consumer repository to read. Defaults to the working directory.
          --format         Output format: text, json, or ledger (plan-compile ledger.tsv). Defaults to text.
          --from-findings  Read litespec check --format json output and emit disjoint repair slices.
          --since          Scope the plan to slices transitively affected since a git revision.
          --workers        The parallel worker count the plan targets; recorded in JSON output.
          --out            Write the plan into a folder: ledger.tsv, plan.json, or plan.txt by format.
          --output         Write output to a file path instead of stdout.
          --help           Print this text and exit.

        Exit codes: 0 plan written, 1 the model, findings, or output could not be read or written, 2 invalid options.
        """;

    /// <summary>Runs the <c>litespec plan</c> command.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The command exit code.</returns>
    public static int Run(string[] args)
    {
        var parsed = CliArgs.Parse(
            args,
            [],
            ["--root", "--format", "--from-findings", "--since", "--workers", "--out", "--output"]);

        var format = parsed.Value("--format") ?? "text";
        var json = format == "json";
        var formatError = format is "text" or "json" or "ledger"
            ? null
            : $"Unknown format '{format}'; use text, json or ledger.";
        var workersError = ValidateOptions(parsed, out var workers);
        var usageError = parsed.Error ?? formatError ?? workersError;

        if (usageError is not null)
        {
            return CommandFailure.UsageError(usageError, Usage, json);
        }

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

        var model = ModelBuilder.Build(config);
        PlanWavesPlan.Plan plan;
        IReadOnlyList<PlanWavesPlan.LedgerRow> rows;
        string content;
        var sinceRef = parsed.Value("--since")?.Trim();
        IReadOnlyList<string>? changedRecords = null;
        int? findingCount = null;

        try
        {
            if (parsed.Value("--from-findings") is { } findingsPath)
            {
                var findingsFullPath = ModelOptions.Rooted(config, findingsPath);
                string findingsText;

                try
                {
                    findingsText = File.ReadAllText(findingsFullPath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    return CommandFailure.Fail($"Option --from-findings file '{findingsPath}' could not be read.", json, 1);
                }

                var findingsResult = PlanWavesPlan.BuildForFindings(
                    model,
                    findingsText,
                    SourceLabelOf(config, findingsFullPath, findingsPath));

                if (findingsResult.Error is not null)
                {
                    return CommandFailure.Fail(findingsResult.Error, json, 1);
                }

                plan = findingsResult.Plan!;
                rows = findingsResult.Rows!;
                findingCount = findingsResult.FindingCount;
            }
            else if (sinceRef is not null)
            {
                var diffResult = PlanWavesPlan.BuildForDiff(model, sinceRef, optionName: "--since");

                if (diffResult.Error is not null)
                {
                    return CommandFailure.Fail(diffResult.Error, json, 1);
                }

                plan = diffResult.Plan!;
                changedRecords = diffResult.ChangedRecords;
                rows = PlanWavesPlan.BuildLedgerRows(
                    model,
                    plan,
                    ".litespec/project.yaml",
                    $"Diff-scoped since {sinceRef} with {changedRecords.Count} changed records.");
            }
            else
            {
                plan = PlanWavesPlan.Build(model);
                rows = PlanWavesPlan.BuildLedgerRows(model, plan, ".litespec/project.yaml");
            }

            content = format switch
            {
                "ledger" => PlanWavesPlan.RenderLedger(rows),
                "json" => PlanWavesPlan.RenderLedgerJson(plan, rows, sinceRef, changedRecords, workers, findingCount),
                _ => PlanWavesPlan.RenderPlanText(plan, sinceRef, changedRecords, findingCount, parsed.Value("--from-findings")),
            };
        }
        catch (InvalidOperationException exception)
        {
            return CommandFailure.Fail(exception.Message, json, 1);
        }

        return WriteOutput(parsed, format, content, json);
    }

    /// <summary>Validates the plan option combinations the shared parser cannot state.</summary>
    /// <param name="parsed">The parsed arguments.</param>
    /// <param name="workers">The worker count when passed and valid.</param>
    /// <returns>The usage error, or null when the options hold.</returns>
    static string? ValidateOptions(CliArgs parsed, out int? workers)
    {
        workers = null;

        if (parsed.Value("--from-findings") is { Length: 0 })
        {
            return "Option --from-findings needs a value.";
        }

        if (parsed.Value("--since") is { } since && since.Trim().Length == 0)
        {
            return "Option --since needs a value.";
        }

        if (parsed.Value("--output") is { Length: 0 })
        {
            return "Option --output needs a value.";
        }

        if (parsed.Value("--from-findings") is not null && parsed.Value("--since") is not null)
        {
            return "Options --from-findings and --since cannot be combined.";
        }

        if (parsed.Value("--out") is not null && parsed.Value("--output") is not null)
        {
            return "Options --out and --output cannot be combined.";
        }

        if (parsed.Value("--workers") is { } workersText)
        {
            if (!int.TryParse(workersText, out var count) || count < 1)
            {
                return "Option --workers needs a positive integer.";
            }

            workers = count;
        }

        return null;
    }

    /// <summary>The ledger source of a findings file: its consumer-relative path when it sits inside the consumer, else the path as passed.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="fullPath">The rooted findings path.</param>
    /// <param name="asPassed">The path as passed on the command line.</param>
    /// <returns>The source label.</returns>
    static string SourceLabelOf(ConsumerConfig config, string fullPath, string asPassed)
    {
        var relative = PathText.Relative(config.Root, fullPath);
        return relative == ".." || relative.StartsWith("../", StringComparison.Ordinal) ? asPassed : relative;
    }

    /// <summary>Writes the rendered plan to stdout, to --output, or into the --out folder by format.</summary>
    /// <param name="parsed">The parsed arguments.</param>
    /// <param name="format">The requested output format.</param>
    /// <param name="content">The rendered plan without a trailing newline.</param>
    /// <param name="json">True when the caller requested JSON output, so failures take the JSON shape.</param>
    /// <returns>0 when the plan was written, 1 when the output file could not be written.</returns>
    static int WriteOutput(CliArgs parsed, string format, string content, bool json)
    {
        string? path = null;

        if (parsed.Value("--output") is { } output)
        {
            path = Path.GetFullPath(Path.IsPathRooted(output)
                ? output
                : Path.Combine(CliHost.WorkingDirectory, output));
        }
        else if (parsed.Value("--out") is { } outDir)
        {
            var folder = Path.GetFullPath(Path.IsPathRooted(outDir)
                ? outDir
                : Path.Combine(CliHost.WorkingDirectory, outDir));
            var fileName = format switch
            {
                "ledger" => "ledger.tsv",
                "json" => "plan.json",
                _ => "plan.txt",
            };
            path = Path.Combine(folder, fileName);
        }

        if (path is null)
        {
            CliHost.Out.WriteLine(content);
            return 0;
        }

        try
        {
            var folder = Path.GetDirectoryName(path);

            if (folder is { Length: > 0 })
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllText(path, content + "\n");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return CommandFailure.Fail($"Could not write plan output '{path}'.", json, 1);
        }
    }
}
