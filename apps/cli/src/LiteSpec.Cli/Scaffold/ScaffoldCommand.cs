using System.Text;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Scaffold.Screens;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     The <c>litespec scaffold</c> command: writes the normal, single-file, non-partial C#
///     files of one use case from its record, into the folders the .NET pack states.
/// </summary>
/// <follows>litespec/core/backend-application#organize-application-by-use-case</follows>
public static class ScaffoldCommand
{
    /// <summary>The usage text for the scaffold command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage: litespec scaffold <use-case-id> [--root <consumer>] [--diff] [--no-tests] [--help]
               litespec scaffold aggregate/<module>.<name> [--root <consumer>] [--diff] [--no-tests] [--help]
               litespec scaffold reaction/<module>.<name> [--root <consumer>] [--diff] [--no-tests] [--help]
               litespec scaffold job/<module>.<name> [--root <consumer>] [--diff] [--no-tests] [--help]
               litespec scaffold process/<module>.<name> [--root <consumer>] [--diff] [--no-tests] [--help]
               litespec scaffold screen/<id> [--root <consumer>] [--diff] [--help]

        Writes the code files of one use case from its record: the command or query
        message in Inputs and the command or query result in Outputs with the handler
        and a validator for a command with structural input rules at the use case root,
        complex sub-types beside the message or result they shape, and one definition
        file each for authorization, audit, tenancy and, for a command, idempotency in
        the Definitions subfolder, plus the endpoint with its request models in Requests
        and its response models in Responses when a web entry point reaches the use
        case. Unless --no-tests is passed, it also writes the scenario test file in
        the application test project and, when a web entry point reaches the use
        case, the HTTP test file in the web test project, each with one fact per
        declared scenario. An existing file is skipped and listed. With --diff it
        writes nothing and prints each file it would create with its full content.

        With aggregate/<module>.<name> it writes the aggregate root shell with
        one method stub per declared transition and its repository interface
        staging through Store and Remove under Domain/{Aggregates}/.

        With reaction/<module>.<name> it writes the event handler answering the
        reaction fact under Application/Reactions/On{Fact}/, sending its declared
        command with explicit mediation settings, and with
        job/<module>.<name> it writes the job that sends its command once per
        selected item with its schedule and its selection under
        Application/Jobs/{Job}/. Unless --no-tests is passed, it also writes the
        reaction test file under Reactions/On{Fact}/ or the job test file under
        Jobs/{Job}/ in the application test project. Each test file holds one
        fact per declared scenario.

        With process/<module>.<name> it writes the orchestrator of one process under the
        driving module's Application/Processes folder: the process orchestrator class
        driving the record steps through the saga contract with one saga step per record
        step, and the process state record it carries between steps. Unless
        --no-tests is passed, it also writes the process test file in the
        application test project. An existing file is
        never overwritten: it is skipped and listed.

        With screen/<id> it writes the starting route of one screen under the
        frontend's routes folder: a hand-owned +page.svelte composing the page template its archetype maps to, with
        the screen contract from screen-contracts.generated.ts, a +page.ts prefetch
        loader that catches its failures, the screen slice files commands.ts,
        queries.ts, view.ts, state.svelte.ts and prefetch.ts under
        src/lib/screens/{screen}/ wired to use-case-hooks.generated.ts, and
        initial Vitest and Playwright test files. An existing file is
        never overwritten: it is skipped and listed.

          <use-case-id>  The use case to scaffold, with or without the use-case/ prefix.
          aggregate/<module>.<name>   The aggregate whose root shell and repository to write.
          reaction/<module>.<name>   The reaction whose handler and test file to write.
          job/<module>.<name>   The job whose job, schedule and selection files and test file to write.
          process/<module>.<name>   The process whose orchestrator to write.
          screen/<id>   The screen whose starting route to write, with or without the screen/ prefix.
          --root      The consumer repository to read. Defaults to the working directory.
          --diff      Write nothing; print each file it would create with its full content.
          --no-tests  Write no test files.
          --help      Print this text and exit.

        Exit codes: 0 the files are written, 1 the use case, aggregate, reaction, job, process or screen cannot scaffold or a file cannot be written, 2 the options are invalid, the project file is missing, or a record file does not parse.
        """;

    /// <summary>Runs the scaffold command.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code: 0 written, 1 unscaffoldable or unwritable, 2 usage error or unreadable consumer.</returns>
    public static int Run(string[] args) => Run(CliHost.Out, CliHost.Error, args);

    /// <summary>Runs the scaffold command against explicit writers, so tests capture the output.</summary>
    /// <param name="stdout">The writer receiving the command output.</param>
    /// <param name="stderr">The writer receiving the command errors.</param>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code: 0 written, 1 unscaffoldable or unwritable, 2 usage error or unreadable consumer.</returns>
    internal static int Run(TextWriter stdout, TextWriter stderr, string[] args)
    {
        if (args is ["--help"] or ["-h"] or ["help"])
        {
            stdout.WriteLine(Usage);
            return 0;
        }

        var parsed = CliArgs.Parse(
            args,
            ["--diff", "--no-tests"],
            ["--root"],
            maxPositionals: 1);

        if (parsed.Help)
        {
            stdout.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return Fail(stderr, error, code: 2);
        }

        if (parsed.Positionals.Count == 0)
        {
            return Fail(stderr, "Missing use case or screen id.", code: 2);
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var model = ModelBuilder.Build(config);

        // A scaffolded file must never be quietly short: when a record file
        // does not parse, scaffold writes nothing and names each invalid file instead.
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
                stderr.WriteLine($"{file}: does not parse.");
            }

            stdout.WriteLine("0 files written.");
            return 2;
        }

        var includeTests = !parsed.Has("--no-tests");

        if (parsed.Positionals[0].StartsWith("screen/", StringComparison.Ordinal))
        {
            return RunScreen(config, model, parsed.Positionals[0], parsed.Has("--diff"), stdout, stderr);
        }

        if (parsed.Positionals[0].StartsWith("aggregate/", StringComparison.Ordinal))
        {
            return RunAggregate(config, model, parsed.Positionals[0], parsed.Has("--diff"), stdout, stderr);
        }

        if (parsed.Positionals[0].StartsWith("reaction/", StringComparison.Ordinal))
        {
            return RunReaction(config, model, parsed.Positionals[0], parsed.Has("--diff"), includeTests, stdout, stderr);
        }

        if (parsed.Positionals[0].StartsWith("job/", StringComparison.Ordinal))
        {
            return RunJob(config, model, parsed.Positionals[0], parsed.Has("--diff"), includeTests, stdout, stderr);
        }

        if (parsed.Positionals[0].StartsWith("process/", StringComparison.Ordinal))
        {
            return RunProcess(config, model, parsed.Positionals[0], parsed.Has("--diff"), includeTests, stdout, stderr);
        }

        var screenId = parsed.Positionals[0].Contains('/') ? parsed.Positionals[0] : $"screen/{parsed.Positionals[0]}";

        if (model.ById.TryGetValue(screenId, out var screenRecord)
            && !screenRecord.Derived
            && screenRecord.Type == RecordTypes.Screen)
        {
            return RunScreen(config, model, parsed.Positionals[0], parsed.Has("--diff"), stdout, stderr);
        }

        if (!parsed.Positionals[0].Contains('/')
            && model.ById.TryGetValue($"aggregate/{parsed.Positionals[0]}", out var aggregateRecord)
            && !aggregateRecord.Derived
            && aggregateRecord.Type == RecordTypes.Aggregate)
        {
            return RunAggregate(config, model, parsed.Positionals[0], parsed.Has("--diff"), stdout, stderr);
        }

        if (!parsed.Positionals[0].Contains('/')
            && model.ById.TryGetValue($"reaction/{parsed.Positionals[0]}", out var reactionRecord)
            && !reactionRecord.Derived
            && reactionRecord.Type == RecordTypes.Reaction)
        {
            return RunReaction(config, model, parsed.Positionals[0], parsed.Has("--diff"), includeTests, stdout, stderr);
        }

        if (!parsed.Positionals[0].Contains('/')
            && model.ById.TryGetValue($"job/{parsed.Positionals[0]}", out var jobRecord)
            && !jobRecord.Derived
            && jobRecord.Type == RecordTypes.Job)
        {
            return RunJob(config, model, parsed.Positionals[0], parsed.Has("--diff"), includeTests, stdout, stderr);
        }

        if (!ScaffoldPlan.TryBuild(model, parsed.Positionals[0], out var plan, out var planError, includeTests: includeTests) || plan is null)
        {
            stderr.WriteLine(planError ?? $"Use case '{parsed.Positionals[0]}' not found.");
            return 1;
        }

        var diff = parsed.Has("--diff");
        var missing = plan.Files
            .Where(file => !File.Exists(Path.Combine(config.Root, file.RelativePath)))
            .ToList();

        if (plan.ExpectsLine is not null)
        {
            stdout.WriteLine(plan.ExpectsLine);
        }

        if (diff)
        {
            foreach (var file in missing)
            {
                stdout.WriteLine($"--- {Display(config.Root, file.RelativePath)}");
                stdout.Write(file.Content);
            }

            return 0;
        }

        return WriteFiles(config.Root, plan.Files, stdout, stderr);
    }

    /// <summary>Runs the scaffold of one screen: the starting route composing the page template its archetype maps to.</summary>
    /// <param name="config">The consumer configuration holding the root the files resolve under.</param>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The screen id, with or without the screen prefix.</param>
    /// <param name="diff">Whether to print the files without writing them.</param>
    /// <param name="stdout">The writer receiving the command output.</param>
    /// <param name="stderr">The writer receiving the command errors.</param>
    /// <returns>The exit code: 0 written, 1 unscaffoldable or unwritable, 2 unused here.</returns>
    private static int RunScreen(ConsumerConfig config, ProjectModel model, string rawId, bool diff, TextWriter stdout, TextWriter stderr)
    {
        if (!ScreenScaffoldPlan.TryBuild(model, rawId, out var plan, out var planError) || plan is null)
        {
            stderr.WriteLine(planError ?? $"Screen '{rawId}' not found.");
            return 1;
        }

        stdout.WriteLine($"Template: {plan.Template}");

        if (diff)
        {
            foreach (var file in plan.Files.Where(file => !File.Exists(Path.Combine(config.Root, file.RelativePath))))
            {
                stdout.WriteLine($"--- {Display(config.Root, file.RelativePath)}");
                stdout.Write(file.Content);
            }

            return 0;
        }

        return WriteFiles(config.Root, plan.Files, stdout, stderr);
    }

    /// <summary>Runs the scaffold of one aggregate: its root shell and repository interface.</summary>
    /// <param name="config">The consumer configuration holding the root the files resolve under.</param>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The aggregate id, with or without the aggregate prefix.</param>
    /// <param name="diff">Whether to print the files without writing them.</param>
    /// <param name="stdout">The writer receiving the command output.</param>
    /// <param name="stderr">The writer receiving the command errors.</param>
    /// <returns>The exit code: 0 written, 1 unscaffoldable or unwritable, 2 unused here.</returns>
    private static int RunAggregate(ConsumerConfig config, ProjectModel model, string rawId, bool diff, TextWriter stdout, TextWriter stderr)
    {
        if (!AggregateScaffoldPlan.TryBuild(model, rawId, out var plan, out var planError) || plan is null)
        {
            stderr.WriteLine(planError ?? $"Aggregate '{rawId}' not found.");
            return 1;
        }

        if (diff)
        {
            foreach (var file in plan.Files.Where(file => !File.Exists(Path.Combine(config.Root, file.RelativePath))))
            {
                stdout.WriteLine($"--- {Display(config.Root, file.RelativePath)}");
                stdout.Write(file.Content);
            }

            return 0;
        }

        return WriteFiles(config.Root, plan.Files, stdout, stderr);
    }

    /// <summary>Runs the scaffold of one reaction: its event handler under its fact folder, and unless tests are excluded, its test file.</summary>
    /// <param name="config">The consumer configuration holding the root the files resolve under.</param>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The reaction id, with or without the reaction prefix.</param>
    /// <param name="diff">Whether to print the files without writing them.</param>
    /// <param name="includeTests">Whether test files are included.</param>
    /// <param name="stdout">The writer receiving the command output.</param>
    /// <param name="stderr">The writer receiving the command errors.</param>
    /// <returns>The exit code: 0 written, 1 unscaffoldable or unwritable, 2 unused here.</returns>
    private static int RunReaction(ConsumerConfig config, ProjectModel model, string rawId, bool diff, bool includeTests, TextWriter stdout, TextWriter stderr)
    {
        if (!ReactionScaffoldPlan.TryBuild(model, rawId, out var plan, out var planError) || plan is null)
        {
            stderr.WriteLine(planError ?? $"Reaction '{rawId}' not found.");
            return 1;
        }

        var files = new List<ScaffoldPlan.ScaffoldFile>(plan.Files);

        if (includeTests)
        {
            if (!TestScaffoldRender.TryBuildReaction(model, rawId, includeTests: true, out var tests, out var testError))
            {
                stderr.WriteLine(testError ?? $"Reaction '{rawId}' not found.");
                return 1;
            }

            files.AddRange(tests);
        }

        if (diff)
        {
            foreach (var file in files.Where(file => !File.Exists(Path.Combine(config.Root, file.RelativePath))))
            {
                stdout.WriteLine($"--- {Display(config.Root, file.RelativePath)}");
                stdout.Write(file.Content);
            }

            return 0;
        }

        return WriteFiles(config.Root, files, stdout, stderr);
    }

    /// <summary>Runs the scaffold of one job: its job, schedule and selection files under its job folder, and unless tests are excluded, its test file.</summary>
    /// <param name="config">The consumer configuration holding the root the files resolve under.</param>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The job id, with or without the job prefix.</param>
    /// <param name="diff">Whether to print the files without writing them.</param>
    /// <param name="includeTests">Whether test files are included.</param>
    /// <param name="stdout">The writer receiving the command output.</param>
    /// <param name="stderr">The writer receiving the command errors.</param>
    /// <returns>The exit code: 0 written, 1 unscaffoldable or unwritable, 2 unused here.</returns>
    private static int RunJob(ConsumerConfig config, ProjectModel model, string rawId, bool diff, bool includeTests, TextWriter stdout, TextWriter stderr)
    {
        if (!JobScaffoldPlan.TryBuild(model, rawId, out var plan, out var planError) || plan is null)
        {
            stderr.WriteLine(planError ?? $"Job '{rawId}' not found.");
            return 1;
        }

        var files = new List<ScaffoldPlan.ScaffoldFile>(plan.Files);

        if (includeTests)
        {
            if (!TestScaffoldRender.TryBuildJob(model, rawId, includeTests: true, out var tests, out var testError))
            {
                stderr.WriteLine(testError ?? $"Job '{rawId}' not found.");
                return 1;
            }

            files.AddRange(tests);
        }

        if (diff)
        {
            foreach (var file in files.Where(file => !File.Exists(Path.Combine(config.Root, file.RelativePath))))
            {
                stdout.WriteLine($"--- {Display(config.Root, file.RelativePath)}");
                stdout.Write(file.Content);
            }

            return 0;
        }

        return WriteFiles(config.Root, files, stdout, stderr);
    }

    /// <summary>Runs the scaffold of one process: the orchestrator driving the record steps.</summary>
    /// <param name="config">The consumer configuration holding the root the files resolve under.</param>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The process id, with the process prefix.</param>
    /// <param name="diff">Whether to print the files without writing them.</param>
    /// <param name="includeTests">Whether test files are included.</param>
    /// <param name="stdout">The writer receiving the command output.</param>
    /// <param name="stderr">The writer receiving the command errors.</param>
    /// <returns>The exit code: 0 written, 1 unscaffoldable or unwritable, 2 unused here.</returns>
    private static int RunProcess(ConsumerConfig config, ProjectModel model, string rawId, bool diff, bool includeTests, TextWriter stdout, TextWriter stderr)
    {
        if (!ProcessScaffoldPlan.TryBuild(model, rawId, out var plan, out var planError, includeTests: includeTests) || plan is null)
        {
            stderr.WriteLine(planError ?? $"Process '{rawId}' not found.");
            return 1;
        }

        if (diff)
        {
            foreach (var file in plan.Files.Where(file => !File.Exists(Path.Combine(config.Root, file.RelativePath))))
            {
                stdout.WriteLine($"--- {Display(config.Root, file.RelativePath)}");
                stdout.Write(file.Content);
            }

            return 0;
        }

        return WriteFiles(config.Root, plan.Files, stdout, stderr);
    }

    /// <summary>Writes the planned files, skipping every file that already exists.</summary>
    /// <param name="root">The consumer root the relative paths resolve under.</param>
    /// <param name="files">The rendered files in write order.</param>
    /// <param name="stdout">The writer receiving the command output.</param>
    /// <param name="stderr">The writer receiving the command errors.</param>
    /// <returns>The exit code: 0 written, 1 a file cannot be written.</returns>
    private static int WriteFiles(string root, IReadOnlyList<ScaffoldPlan.ScaffoldFile> files, TextWriter stdout, TextWriter stderr)
    {
        var written = 0;
        var skipped = 0;

        foreach (var file in files)
        {
            var absolute = Path.Combine(root, file.RelativePath);

            if (File.Exists(absolute))
            {
                stdout.WriteLine($"Skipped (exists) {Display(root, file.RelativePath)}");
                skipped++;
                continue;
            }

            try
            {
                if (Path.GetDirectoryName(absolute) is { Length: > 0 } folder)
                {
                    Directory.CreateDirectory(folder);
                }

                File.WriteAllText(absolute, file.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                stderr.WriteLine($"Cannot write '{Display(root, file.RelativePath)}': {exception.Message}");
                return 1;
            }

            stdout.WriteLine($"Created {Display(root, file.RelativePath)}");
            written++;
        }

        stdout.WriteLine($"{written} files written, {skipped} files skipped.");
        return 0;
    }

    /// <summary>Whether the finding reports a file the reader could not read, rather than a record the file holds.</summary>
    /// <param name="finding">The record-invalid finding.</param>
    /// <returns>True when the file does not parse.</returns>
    private static bool IsParseFailure(Finding finding) =>
        finding.Message.Contains("could not be read", StringComparison.Ordinal)
        || finding.Message.StartsWith("The glossary is not YAML", StringComparison.Ordinal);

    /// <summary>The display path of a scaffold file, relative to the consumer root.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="relative">The file path relative to the consumer root.</param>
    /// <returns>The relative display path.</returns>
    private static string Display(string root, string relative) =>
        PathText.Relative(root, Path.Combine(root, relative));

    /// <summary>Writes a usage error: the message and the usage text, and returns the exit code.</summary>
    /// <param name="stderr">The writer receiving the command errors.</param>
    /// <param name="message">The usage error message.</param>
    /// <param name="code">The exit code the command returns.</param>
    /// <returns>The exit code.</returns>
    private static int Fail(TextWriter stderr, string message, int code)
    {
        stderr.WriteLine(message);
        stderr.WriteLine(Usage);
        return code;
    }
}
