using System.Diagnostics;
using System.Text.Json.Nodes;
using LiteSpec.CommandLine;
using LiteSpec.Maintain.Rules;
using LiteSpec.Standards;

namespace LiteSpec.Maintain.Validate;

/// <summary>
///     The <c>litespec-maintain validate</c> command: fast, zero-drift authoring checks over the
///     LiteSpec repository covering Rule-as-Code artifacts, page index freshness, link integrity,
///     plain-ASCII and style prose rules, CLI/MCP surface parity, zero-residue guards, manifest
///     and schema contracts, UI Registry integrity, and bootstrap starter contracts.
/// </summary>
internal static class StandardsValidator
{
    /// <summary>The command's usage text.</summary>
    public const string Usage = """
        Usage: litespec-maintain validate [--root <path>] [--format json]

        Validates the authoring contract over the LiteSpec repository at --root,
        which defaults to the LiteSpec checkout.

          --root <path>   The repository root. Defaults to the LiteSpec checkout.
          --format json   Write one JSON object on stdout instead of human-readable lines.
          --verbose       Print per-phase timings to standard error.
          --help          Print this text and exit.

        Exit codes: 0 no error, 1 at least one error, 2 usage error.
        """;

    /// <summary>Every diagnostic code the validator can emit, in declaration order.</summary>
    public static readonly IReadOnlyList<string> StableDiagnosticCodes = MaintainerDiagnostics.All;

    /// <summary>Validates the repository at <paramref name="root"/> and returns its sorted diagnostics.</summary>
    /// <param name="root">The repository root.</param>
    /// <param name="timings">Whether to print per-phase timings to standard error.</param>
    /// <returns>The validation result.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Validate reports an unreadable repository root or input walk as a result error instead of crashing the validation run on malformed repository input.")]
    public static StandardsResult Validate(string root, bool timings = false)
    {
        var resolved = Path.GetFullPath(root.Length == 0 ? "." : root);
        var diagnostics = new List<StandardsDiagnostic>();
        var sink = new AsyncLocal<List<StandardsDiagnostic>?>();
        void Add(string relative, int line, string code, string message)
        {
            if (sink.Value is { } targeted)
            {
                targeted.Add(new StandardsDiagnostic(FileText.Slash(relative), line, code, message));
            }
            else
            {
                diagnostics.Add(new StandardsDiagnostic(FileText.Slash(relative), line, code, message));
            }
        }

        var showTimings = timings || Environment.GetEnvironmentVariable("LITESPEC_VALIDATE_TIMINGS") == "1";
        var phaseStopwatch = Stopwatch.StartNew();
        var phaseMarks = new List<(string Name, long Milliseconds)>();
        void Checkpoint(string name)
        {
            phaseMarks.Add((name, phaseStopwatch.ElapsedMilliseconds));
            phaseStopwatch.Restart();
        }

        if (!Directory.Exists(resolved))
        {
            return new StandardsResult(diagnostics, $"Repository root is not a directory: {resolved}");
        }

        try
        {
            _ = Directory.GetFileSystemEntries(resolved);
        }
        catch (Exception exception)
        {
            return new StandardsResult(diagnostics, $"Repository root is unreadable: {resolved}: {exception.Message}");
        }

        List<string> markdown;
        try
        {
            markdown = RepositoryWalk.WalkStandardsMaterial(resolved, file => file.EndsWith(".md", StringComparison.OrdinalIgnoreCase));
            Checkpoint("walk");
        }
        catch (Exception exception)
        {
            return new StandardsResult(diagnostics, $"Repository input is unreadable: {exception.Message}");
        }

        var context = new ValidationContext(resolved, Add);
        var current = markdown.Where(file => RepositoryWalk.IsCurrentStandardsMaterial(PathText.Relative(resolved, file))).ToList();
        var readersByRelative = new Dictionary<string, PageReader>(StringComparer.Ordinal);
        var docsFiles = new List<string>();
        var proseSlots = new List<StandardsDiagnostic>?[current.Count];
        var parsedReaders = new PageReader?[current.Count];
        var relatives = new string[current.Count];

        Parallel.ForEach(Enumerable.Range(0, current.Count), index =>
        {
            var file = current[index];
            var relative = PathText.Relative(resolved, file);
            relatives[index] = relative;
            var raw = FileText.ReadText(file);
            var reader = PageReader.Parse(raw);
            parsedReaders[index] = reader;
            var found = new List<StandardsDiagnostic>();
            proseSlots[index] = found;

            var prose = string.Join('\n', reader.Lines.Select((line, lineIndex) =>
                reader.FencedLines.Contains(lineIndex + 1) || reader.GeneratedLines.Contains(lineIndex + 1) ? "" : line));
            var nonAscii = PageText.NonAsciiOffset(prose);
            if (nonAscii >= 0)
            {
                found.Add(new StandardsDiagnostic(FileText.Slash(relative), PageText.LineNumber(prose, nonAscii), MaintainerDiagnostics.Codes.ProseNonAscii, PageText.NonAsciiMessage(prose[nonAscii], "non-ASCII character ")));
            }

            if (relative.StartsWith("templates/bootstrap/", StringComparison.Ordinal))
            {
                return;
            }

            if (ProseLints.IsProseTarget(relative))
            {
                foreach (var paragraph in ProseLints.FindLongParagraphs(reader))
                {
                    found.Add(new StandardsDiagnostic(FileText.Slash(relative), paragraph.FirstLine, MaintainerDiagnostics.Codes.ProseParagraphLength, $"prose paragraph holds {paragraph.WordCount} words; at most {ProseLints.MaxParagraphWords}"));
                }

                foreach (var hit in ProseLints.FindBannedPhrases(reader))
                {
                    found.Add(new StandardsDiagnostic(FileText.Slash(relative), hit.Line, MaintainerDiagnostics.Codes.ProseBannedPhrase, $"banned phrase \"{hit.Phrase}\""));
                }
            }
        });

        for (var index = 0; index < current.Count; index++)
        {
            var relative = relatives[index];
            if (parsedReaders[index] is { } reader)
            {
                readersByRelative[relative] = reader;
            }

            if (relative.StartsWith("docs/", StringComparison.Ordinal))
            {
                docsFiles.Add(current[index]);
            }

            if (proseSlots[index] is { } found)
            {
                diagnostics.AddRange(found);
            }
        }

        Checkpoint("parse-and-prose");

        var linkTargets = current
            .Where(file => !PathText.Relative(resolved, file).StartsWith("templates/bootstrap/", StringComparison.Ordinal))
            .ToList();

        var checks = new List<Action>
        {
            () => RulesCommand.CheckDrift(resolved, Add),
            () => context.Links.CheckLinks(linkTargets, readersByRelative),
            () => context.Manifest.CheckManifest(readersByRelative, docsFiles),
            () => context.Manifest.ValidateSchemaConsumer("schemas/litespec-manifest.schema.yaml", "litespec.manifest.yaml"),
            () => context.Manifest.ValidateSchemaConsumer("schemas/litespec-project.schema.yaml", "templates/consumer/project.yaml"),
            () => context.Manifest.CheckSchemaIds(),
            () => context.Manifest.CheckAnalyzerPin(),
            () => context.SkillSurface.CheckSurfaceParity(readersByRelative),
            () => context.Residue.CheckResidue(),
            () => context.Registry.CheckRegistry(),
            () => context.BootstrapContract.CheckBootstrapContracts(),
        };

        var slots = checks.Select(_ => new List<StandardsDiagnostic>()).ToList();
        var tasks = checks
            .Select((check, index) => Task.Run(() =>
            {
                sink.Value = slots[index];
                check();
                sink.Value = null;
            }))
            .ToList();
        Task.WaitAll([.. tasks]);
        foreach (var slot in slots)
        {
            diagnostics.AddRange(slot);
        }

        Checkpoint("contract-checks");

        if (showTimings)
        {
            foreach (var (name, milliseconds) in phaseMarks)
            {
                Console.Error.WriteLine($"validate phase {name}: {milliseconds}ms");
            }
        }

        var sorted = diagnostics
            .OrderBy(diagnostic => diagnostic.Relative, RepositoryWalk.SortOrder)
            .ThenBy(diagnostic => diagnostic.Line)
            .ThenBy(diagnostic => diagnostic.Code, RepositoryWalk.SortOrder)
            .ToList();
        return new StandardsResult(sorted, null);
    }

    /// <summary>Runs the <c>validate</c> command over the remaining arguments. Returns the exit code.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Run is the validate command handler; it prints any failure to resolve the repository root and returns exit code 2 instead of crashing.")]
    public static int Run(string[] args)
    {
        var parsed = CliArgs.Parse(args, ["--verbose"], ["--root", "--format"]);
        if (parsed.Help)
        {
            Console.WriteLine(Usage);
            return 0;
        }

        var error = parsed.Error ?? parsed.FormatError;
        if (error is not null)
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        string root;
        try
        {
            root = parsed.Value("--root") is string given ? Path.GetFullPath(given) : LiteSpecHome.RequireRoot();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var result = Validate(root, parsed.Has("--verbose"));
        if (result.UsageError is not null)
        {
            Console.Error.WriteLine(result.UsageError);
            return 2;
        }

        var errors = result.Diagnostics.Where(diagnostic => !MaintainerDiagnostics.IsWarning(diagnostic.Code)).ToList();
        var warnings = result.Diagnostics.Where(diagnostic => MaintainerDiagnostics.IsWarning(diagnostic.Code)).ToList();

        if (parsed.Json)
        {
            CliJson.Write(new JsonObject
            {
                ["tool"] = "validate",
                ["root"] = root,
                ["ok"] = errors.Count == 0,
                ["errors"] = new JsonArray([.. errors.Select(DiagnosticJson)]),
                ["warnings"] = new JsonArray([.. warnings.Select(DiagnosticJson)]),
            });
            return errors.Count == 0 ? 0 : 1;
        }

        foreach (var diagnostic in errors)
        {
            Console.Error.WriteLine($"{diagnostic.Relative}:{diagnostic.Line} [{diagnostic.Code}] {diagnostic.Message}");
        }

        foreach (var diagnostic in warnings)
        {
            Console.Error.WriteLine($"{diagnostic.Relative}:{diagnostic.Line} [{diagnostic.Code}] {diagnostic.Message} (warning)");
        }

        if (errors.Count > 0)
        {
            var summary = warnings.Count == 0
                ? $"LiteSpec authoring checks failed with {errors.Count} error(s)."
                : $"LiteSpec authoring checks failed with {errors.Count} error(s) and {warnings.Count} warning(s).";
            Console.Error.WriteLine(summary);
            return 1;
        }

        if (warnings.Count > 0)
        {
            Console.WriteLine($"LiteSpec authoring checks passed with {warnings.Count} warning(s).");
            return 0;
        }

        Console.WriteLine("LiteSpec authoring checks passed.");
        return 0;
    }

    /// <summary>Writes one diagnostic as its JSON object.</summary>
    /// <param name="diagnostic">The diagnostic to write.</param>
    /// <returns>The JSON object.</returns>
    private static JsonNode DiagnosticJson(StandardsDiagnostic diagnostic) => new JsonObject
    {
        ["file"] = diagnostic.Relative,
        ["line"] = diagnostic.Line,
        ["code"] = diagnostic.Code,
        ["message"] = diagnostic.Message,
    };
}
