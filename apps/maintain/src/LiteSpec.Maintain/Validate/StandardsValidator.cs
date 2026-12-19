using System.Diagnostics;
using System.Text.Json.Nodes;
using LiteSpec.CommandLine;
using LiteSpec.Maintain.ProvisionIndex;
using LiteSpec.Maintain.Validate.Pages;
using LiteSpec.Standards;

namespace LiteSpec.Maintain.Validate;

/// <summary>
///     The <c>litespec-maintain validate</c> command: the authoring checks over the LiteSpec repository.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal static class StandardsValidator
{
    /// <summary>The command's usage text.</summary>
    public const string Usage = """
        Usage: litespec-maintain validate [--root <path>] [--format json]

        Validates the authoring contract over the LiteSpec repository at --root,
        which defaults to the LiteSpec checkout. Style diagnostics print as
        warnings and do not affect the exit code.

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
            // A check running on its own task reports into a list held for that
            // task, so concurrent checks never write the shared list; the lists
            // merge in check order afterward.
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

        // Every page reads, parses and contract-checks once, in parallel, and keeps
        // its reader for the link, manifest, index and provision checks below. Each
        // worker contract-checks against its own validation context, so the shared
        // identifier table is never written concurrently; the merge below replays
        // every provision in file order and reports each duplicate identifier once,
        // against the first page that stated it, exactly as a sequential read does.
        var relatives = new string[current.Count];
        var readers = new PageReader?[current.Count];
        var slotDiagnostics = new List<StandardsDiagnostic>?[current.Count];
        var readPages = new bool[current.Count];
        var pageBlocks = new ParsedBlocks?[current.Count];
        var pageDiagnostics = new List<StandardsDiagnostic>?[current.Count];
        Parallel.ForEach<int, PageWorker>(
            Enumerable.Range(0, current.Count),
            () => new PageWorker(resolved),
            (index, _, worker) =>
            {
                var file = current[index];
                var relative = PathText.Relative(resolved, file);
                relatives[index] = relative;
                if (relative.StartsWith("templates/standard/", StringComparison.Ordinal))
                {
                    return worker;
                }

                var found = new List<StandardsDiagnostic>();
                slotDiagnostics[index] = found;
                if (context.Templates.ReservedTemplateStems.Contains(relative))
                {
                    // The reserved path still reads here so the provision collection sees
                    // the same pages it would read from disk; only its contract checks skip.
                    readers[index] = PageReader.Parse(FileText.ReadText(file));
                    found.Add(new StandardsDiagnostic(FileText.Slash(relative), 1, MaintainerDiagnostics.Codes.IdPageFilename, $"'{relative}' is the virtual path an authoring template parses as; rename the page so its scope is its own"));
                    return worker;
                }

                var raw = FileText.ReadText(file);
                var reader = PageReader.Parse(raw);
                readers[index] = reader;
                var prose = string.Join('\n', reader.Lines.Select((line, lineIndex) =>
                    reader.FencedLines.Contains(lineIndex + 1) || reader.GeneratedLines.Contains(lineIndex + 1) ? "" : line));
                var nonAscii = PageText.NonAsciiOffset(prose);
                if (nonAscii >= 0)
                {
                    found.Add(new StandardsDiagnostic(FileText.Slash(relative), PageText.LineNumber(prose, nonAscii), MaintainerDiagnostics.Codes.ProseNonAscii, PageText.NonAsciiMessage(prose[nonAscii], "non-ASCII character ")));
                }

                // A runnable starter is the consumer's own project: its files stay ASCII, but its
                // README and docs are the consumer's, so no LiteSpec page rule applies to them.
                if (relative.StartsWith("templates/bootstrap/", StringComparison.Ordinal))
                {
                    return worker;
                }

                // Long paragraphs and banned phrases are mechanical style-card
                // lints over the same prose, so they run beside the ASCII scan.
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

                worker.Current = new List<StandardsDiagnostic>();
                pageBlocks[index] = worker.Context.Pages.ParsePage(relative, reader);
                pageDiagnostics[index] = worker.Current;
                worker.Current = null;
                readPages[index] = true;
                return worker;
            },
            static _ => { });


        var parsedPages = new List<ParsedPage>();
        var readersByRelative = new Dictionary<string, PageReader>(StringComparer.Ordinal);
        var docsFiles = new List<string>();
        for (var index = 0; index < current.Count; index++)
        {
            var relative = relatives[index];
            if (readers[index] is not null)
            {
                readersByRelative[relative] = readers[index]!;
            }

            if (relative.StartsWith("docs/", StringComparison.Ordinal))
            {
                docsFiles.Add(current[index]);
            }

            if (slotDiagnostics[index] is { } found)
            {
                diagnostics.AddRange(found);
            }

            if (readPages[index])
            {
                foreach (var diagnostic in pageDiagnostics[index]!)
                {
                    if (diagnostic.Code != MaintainerDiagnostics.Codes.IdDuplicate)
                    {
                        diagnostics.Add(diagnostic);
                    }
                }

                foreach (var provision in pageBlocks[index]!.Provisions)
                {
                    if (context.GlobalIds.TryGetValue(provision.Id, out var first))
                    {
                        Add(relative, provision.Line, MaintainerDiagnostics.Codes.IdDuplicate, $"provision ID '{provision.Id}' also appears in {first}");
                    }
                    else
                    {
                        context.GlobalIds[provision.Id] = $"{relative}:{provision.Line}";
                    }
                }

                parsedPages.Add(new ParsedPage(relative, readers[index]!, pageBlocks[index]!));
            }
        }

        Checkpoint("parse-pages");
        context.Repository.CheckPageIdentity(parsedPages);
        context.Repository.CheckPackagedPathLength();

        var activeIds = new HashSet<string>(context.GlobalIds.Keys, StringComparer.Ordinal);
        context.Repository.CheckCitations(parsedPages, activeIds);
        Checkpoint("citations");

        // The mark check reads the source tree, and the template, link, citation,
        // manifest and record checks read the pages already parsed. Neither reads
        // a finding the other writes, so the two groups run at the same time, each
        // reporting into its own list; the lists merge in check order afterward.
        var marksSlot = new List<StandardsDiagnostic>();
        var middleSlot = new List<StandardsDiagnostic>();
        var marksTask = Task.Run(() =>
        {
            sink.Value = marksSlot;
            context.Marks.CheckMarks(activeIds);
            sink.Value = null;
        });
        var middleTask = Task.Run(() =>
        {
            sink.Value = middleSlot;
            context.Templates.CheckAuthoringTemplates();
            context.Templates.CheckProvisionCitations(activeIds);
            context.Links.CheckLinks(current, readersByRelative);
            // The docs cite the tools and the templates, so each citation is a lookup
            // against data the tools already hold. (litespec/core/authoring#run-repeatable-authoring-checks)
            context.Repository.CheckFindingCitations(parsedPages);
            context.Repository.CheckTemplateCitations(parsedPages);
            context.Repository.CheckCommandOptions(parsedPages);
            context.Repository.CheckIndexCoverage(current, parsedPages);
            context.Repository.CheckCheckedShare(parsedPages, readersByRelative);
            context.Repository.CheckExampleProducts(parsedPages);
            var provisionsByPage = parsedPages.ToDictionary(page => page.Relative, page => page.Parsed.Provisions, StringComparer.Ordinal);
            context.Manifest.CheckManifest(activeIds, provisionsByPage, readersByRelative, docsFiles);
            context.Manifest.CheckAnalyzerRelease(parsedPages);
            context.Records.CheckRecords(parsedPages, activeIds);
            // The link annotations are the contract the Links table is generated from, so a
            // missing one is reported where the table is read.
            LinkTable.Check(resolved, Add);

            var provisionsRows = Provisions.CollectFromPages(readersByRelative);

            // The provision index and its data file are derived. A stale page would send a
            // reader to the wrong heading, so the gate compares both with the active standards.
            // (litespec/core/authoring#regenerate-the-provision-index)
            var indexFile = RepositoryWalk.JoinRoot(resolved, Provisions.IndexPath);
            if (File.Exists(indexFile))
            {
                var expected = Provisions.BuildIndex(provisionsRows, Provisions.DeclaringPages(readersByRelative)) + "\n";
                var actual = FileText.ReadText(indexFile).Replace("\r\n", "\n", StringComparison.Ordinal);
                if (actual != expected)
                {
                    Add(Provisions.IndexPath, 1, MaintainerDiagnostics.Codes.ProvisionsStale, "generated provision index differs from the active standards; run litespec-maintain provisions");
                }
            }
            else if (Directory.Exists(Path.Combine(resolved, "docs", "reference")))
            {
                Add(Provisions.IndexPath, 1, MaintainerDiagnostics.Codes.ProvisionsStale, "generated provision index is missing; run litespec-maintain provisions");
            }

            var jsonFile = RepositoryWalk.JoinRoot(resolved, Provisions.JsonPath);
            if (File.Exists(jsonFile))
            {
                var expectedJson = Provisions.BuildJson(provisionsRows) + "\n";
                var actualJson = FileText.ReadText(jsonFile).Replace("\r\n", "\n", StringComparison.Ordinal);
                if (actualJson != expectedJson)
                {
                    Add(Provisions.JsonPath, 1, MaintainerDiagnostics.Codes.ProvisionsStale, "generated provision data differs from the active standards; run litespec-maintain provisions");
                }
            }
            else if (Directory.Exists(Path.Combine(resolved, "docs", "reference")))
            {
                Add(Provisions.JsonPath, 1, MaintainerDiagnostics.Codes.ProvisionsStale, "generated provision data is missing; run litespec-maintain provisions");
            }

            sink.Value = null;
        });
        Task.WaitAll(marksTask, middleTask);
        diagnostics.AddRange(marksSlot);
        diagnostics.AddRange(middleSlot);
        Checkpoint("marks-links-manifest-provisions");

        // The finding code, folder and pin tables are written from the code and the manifest, so a
        // table that differs from them is stale like the index. (litespec/core/authoring#regenerate-the-provision-index)
        if (Directory.Exists(Path.Combine(resolved, "docs", "reference")))
        {
            try
            {
                foreach (var (path, text) in ReferenceTables.Outputs(resolved))
                {
                    var file = RepositoryWalk.JoinRoot(resolved, path);
                    if (!File.Exists(file) || FileText.ReadText(file).Replace("\r\n", "\n", StringComparison.Ordinal) != text)
                    {
                        Add(path, 1, MaintainerDiagnostics.Codes.ProvisionsStale, "generated table differs from its source; run litespec-maintain provisions");
                    }
                }
            }
            catch (InvalidOperationException exception)
            {
                Add(ReferenceTables.ManifestPath, 1, MaintainerDiagnostics.Codes.ProvisionsStale, exception.Message);
            }
        }

        Checkpoint("reference-tables");

        // The remaining checks each read their own files and share no state the
        // others write, so they run concurrently, each reporting into its own
        // list. The lists merge in check order afterward, so the diagnostics
        // keep the order a sequential run emits them in.
        var tailChecks = new List<Action>
        {
            () => context.Manifest.ValidateSchemaConsumer("schemas/litespec-manifest.schema.yaml", "litespec.manifest.yaml"),
            () => context.Manifest.CheckSchemaIds(),
            () => context.Fields.CheckFieldNaming(),
            () => context.Fields.CheckFieldCatalog(),

            // Every shipped consumer template meets the schema it teaches. A template
            // the schema never reads drifts from it in silence.
            () => context.Manifest.ValidateSchemaConsumer("schemas/litespec-project.schema.yaml", "templates/consumer/project.yaml"),

            // The template index is the only map from a template file to the consumer path
            // it targets. A renamed template leaves a row pointing at nothing, and that row
            // reads exactly like a correct one. (litespec/core/principles#keep-one-authored-source)
            () => context.Templates.CheckTemplateIndex(),
            () => context.Templates.CheckConsumerTemplates(),
            () => context.Repository.CheckGeneratedCounts(parsedPages),
            () => context.ValueStyle.CheckValueStyle(),

            // The published block registry is the one source of the copy-in blocks, so
            // each item names block files the checkout holds.
            // (litespec/core/principles#keep-one-authored-source)
            () => context.Registry.CheckRegistry(),

            // The synced Svelte skill is the one source of the Svelte design rules, so
            // it carries the release markers the sync compares against the copy.
            // (litespec/core/principles#keep-one-authored-source)
            () => context.Templates.CheckSvelteSkill(),

            // A reader who cannot tell a tutorial from a reference opens both and trusts
            // neither, so the documentation root names each class before it links to one.
            // (litespec/core/authoring#route-the-reader-before-listing-pages)
            () => context.Repository.CheckRootIndexRouting(),

            // The analyzer descriptors, the shipped list, and the READMEs are three
            // writings of one metadata set, so each writing is checked against the source.
            // (litespec/core/authoring#run-repeatable-authoring-checks)
            () => context.AnalyzerMetadata.CheckAnalyzerMetadata(),
            () => context.SkillSurface.CheckSkillSurface(),
            () => context.BootstrapContract.CheckBootstrapContracts(),
        };
        var tailSlots = tailChecks.Select(_ => new List<StandardsDiagnostic>()).ToList();
        var tailTasks = tailChecks
            .Select((check, index) => Task.Run(() =>
            {
                sink.Value = tailSlots[index];
                check();
                sink.Value = null;
            }))
            .ToList();
        Task.WaitAll([.. tailTasks]);
        foreach (var slot in tailSlots)
        {
            diagnostics.AddRange(slot);
        }

        Checkpoint("remaining-checks");

        if (showTimings)
        {
            foreach (var (name, milliseconds) in phaseMarks)
            {
                Console.Error.WriteLine($"validate phase {name}: {milliseconds}ms");
            }

            Console.Error.WriteLine($"validate phase remaining: {phaseStopwatch.ElapsedMilliseconds}ms");
        }

        // A stable sort: diagnostics that share a file, line, and code keep the order
        // the checks emitted them in, as the reference implementation's sort does.
        var sorted = diagnostics
            .OrderBy(diagnostic => diagnostic.Relative, RepositoryWalk.SortOrder)
            .ThenBy(diagnostic => diagnostic.Line)
            .ThenBy(diagnostic => diagnostic.Code, RepositoryWalk.SortOrder)
            .ToList();
        return new StandardsResult(sorted, null);
    }

    /// <summary>
    ///     Runs the <c>validate</c> command over the remaining arguments. Returns the exit code.
    /// </summary>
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

        // A machine reader needs the file, the line, and the stable code as fields. A
        // reader that has to parse the human lines back apart breaks the first time a
        // message is reworded, so the tool emits the structure it already holds.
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

    /// <summary>One parallel contract-check worker: its own context, whose findings land in the list for the page it is parsing.</summary>
    private sealed class PageWorker
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="PageWorker"/> class.
        /// </summary>
        /// <param name="root">The resolved repository root.</param>
        public PageWorker(string root)
        {
            Context = new ValidationContext(root, (relative, line, code, message) => Current!.Add(new StandardsDiagnostic(FileText.Slash(relative), line, code, message)));
        }

        /// <summary>Gets the worker's own validation context.</summary>
        public ValidationContext Context { get; }

        /// <summary>Gets or sets the findings list of the page being parsed, or null between pages.</summary>
        public List<StandardsDiagnostic>? Current { get; set; }
    }
}
