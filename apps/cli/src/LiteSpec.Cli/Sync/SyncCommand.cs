using System.Text;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The <c>litespec sync</c> command: writes the pure data the records determine,
///     from the <c>generate</c> targets and the frontend clients of the consumer declaration.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class SyncCommand
{
    /// <summary>The usage text for the sync command, printed on help and on usage errors.</summary>
    public const string Usage = """
        Usage: litespec sync [--root <consumer>] [--check] [--clients] [--audit [--kind <kind>] [--module <module>] [--record <id>] [--format text|json]] [--diff-suppressed --kind <kind> --module <module> [--record <id>]] [--adopt --kind <kind> [--module <module>] [--record <id>] [--dry-run] [--skip-refused]] [--help]

        Writes the pure data the records determine: the refusal codes, permission ids,
        domain event decisions, closed value sets and module wiring each module already
        gets, the refusal, permission, capability and screen contract tables of each
        frontend with a client, and the navigation of each Svelte frontend.
        With --check it writes nothing and exits 1 when any file would change.
        With --clients it also runs each configured client's OpenAPI export script and
        @hey-api/openapi-ts regeneration in its package folder, after the sync files
        are written. --clients cannot combine with --check, because regeneration writes files.
        With --audit it writes nothing and prints one entry per generated, suppressed,
        shape-refused or unconfigured file in the scope the kind, module and record options name.
        With --diff-suppressed it writes nothing and prints a unified diff between each
        hand-written suppressor file in scope and the generated file it suppresses.
        With --adopt it deletes each verified hand-written suppressor file in scope and
        writes its generated replacement, prints each deleted and written file, preserves
        partial companion files, and refuses before changing anything when a slice in
        scope is shape-refused. Without --module, --adopt covers every module. --dry-run
        with --adopt prints the exact files adoption would delete and write without
        changing them. --skip-refused with --adopt skips shape-refused slices, reports
        each skipped slice, and adopts the remaining suppressed files.

          --root      The consumer repository to read. Defaults to the working directory.
          --check     Write nothing; list each file that would change and exit 1 when any would.
          --clients   Run each configured OpenAPI export and client regeneration step.
          --audit     Write nothing; print the generated, suppressed, shape-refused and unconfigured files in scope.
          --diff-suppressed  Write nothing; print the unified diff of each suppressed file in scope. Needs --kind and --module.
          --adopt     Delete each verified suppressor in scope and write its generated replacement. Needs --kind; --module is optional.
          --kind      The sync target kind the audit, diff or adopt scope names.
          --module    The module the audit, diff or adopt scope names.
          --record    The record identifier the audit, diff or adopt scope names.
          --format    With --audit, print the audit entries as text or as json.
          --dry-run   With --adopt, print the files adoption would change without changing them.
          --skip-refused  With --adopt, skip shape-refused slices and adopt the remaining suppressed files.
          --help      Print this text and exit.

        Exit codes: 0 the files are written, --check found every file current, or the audit, diff or adopt completed, 1 a file would change with --check, the records cannot be read, a file cannot be written, a sync target is invalid (the valid targets are still written), adoption refuses an unconfigured slice or a shape-refused slice without --skip-refused, or a client step fails (the sync files are still written), 2 the options are invalid or the project file is missing.
        """;

    /// <summary>Runs the sync command.</summary>
    /// <param name="args">The command arguments.</param>
    /// <returns>The exit code: 0 written or current, 1 drift with --check, an unreadable record or a screen route that cannot render, 2 usage error or unreadable consumer.</returns>
    public static int Run(string[] args)
    {
        if (args is ["--help"] or ["-h"] or ["help"])
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        var parsed = CliArgs.Parse(
            args,
            ["--check", "--clients", "--audit", "--diff-suppressed", "--adopt", "--dry-run", "--skip-refused"],
            ["--root", "--kind", "--module", "--record", "--format"],
            maxPositionals: 0);

        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is { } error)
        {
            return CommandFailure.UsageError(error, Usage, json: false);
        }

        if (parsed.Has("--check") && parsed.Has("--clients"))
        {
            return CommandFailure.UsageError(
                "--clients cannot be combined with --check, because client regeneration writes files.",
                Usage,
                json: false);
        }

        if (parsed.FormatError is { } formatError)
        {
            return CommandFailure.UsageError(formatError, Usage, json: false);
        }

        var modeCount = (parsed.Has("--audit") ? 1 : 0)
            + (parsed.Has("--diff-suppressed") ? 1 : 0)
            + (parsed.Has("--adopt") ? 1 : 0);
        var scoped = modeCount > 0;

        if (modeCount > 1 || (parsed.Has("--check") && scoped))
        {
            return CommandFailure.UsageError(
                "--audit, --diff-suppressed and --adopt cannot be combined with each other or with --check.",
                Usage,
                json: false);
        }

        if (parsed.Has("--clients") && scoped)
        {
            return CommandFailure.UsageError(
                "--clients cannot be combined with --audit, --diff-suppressed or --adopt.",
                Usage,
                json: false);
        }

        if (parsed.Has("--dry-run") && !parsed.Has("--adopt"))
        {
            return CommandFailure.UsageError(
                "--dry-run only applies with --adopt.",
                Usage,
                json: false);
        }

        if (parsed.Has("--skip-refused") && !parsed.Has("--adopt"))
        {
            return CommandFailure.UsageError(
                "--skip-refused only applies with --adopt.",
                Usage,
                json: false);
        }

        var kind = parsed.Value("--kind");
        var module = parsed.Value("--module");
        var record = parsed.Value("--record");

        if (!scoped && (!string.IsNullOrWhiteSpace(kind) || !string.IsNullOrWhiteSpace(module) || !string.IsNullOrWhiteSpace(record)))
        {
            return CommandFailure.UsageError(
                "--kind, --module and --record only apply with --audit, --diff-suppressed or --adopt.",
                Usage,
                json: false);
        }

        if (parsed.Value("--format") is not null && !parsed.Has("--audit"))
        {
            return CommandFailure.UsageError(
                "--format only applies with --audit.",
                Usage,
                json: false);
        }

        if (parsed.Has("--diff-suppressed") && (string.IsNullOrWhiteSpace(kind) || string.IsNullOrWhiteSpace(module)))
        {
            return CommandFailure.UsageError(
                "--diff-suppressed needs --kind and --module.",
                Usage,
                json: false);
        }

        if (parsed.Has("--adopt") && string.IsNullOrWhiteSpace(kind))
        {
            return CommandFailure.UsageError(
                "--adopt needs --kind.",
                Usage,
                json: false);
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var model = ModelBuilder.Build(
            config,
            onlyModule: string.IsNullOrWhiteSpace(module) ? null : module,
            forSync: true);

        // A synced file must never be quietly short: when a record file
        // does not parse, sync writes nothing and names each invalid file instead.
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
                CliHost.Error.WriteLine($"{file}: does not parse.");
            }

            CliHost.Out.WriteLine("0 files rewritten.");
            return 2;
        }

        if (scoped)
        {
            var options = new SyncPlan.SyncBuildOptions(
                FilterKind: string.IsNullOrWhiteSpace(kind) ? null : kind,
                FilterModule: string.IsNullOrWhiteSpace(module) ? null : module,
                FilterRecord: string.IsNullOrWhiteSpace(record) ? null : record);

            if (parsed.Has("--audit"))
            {
                return RunAudit(model, options, parsed.Json);
            }

            if (parsed.Has("--diff-suppressed"))
            {
                return RunDiffSuppressed(model, options);
            }

            if (kind is not null && kind.Contains(',', StringComparison.Ordinal))
            {
                var multiExit = 0;
                foreach (var singleKind in kind.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var singleExit = RunAdopt(model, options with { FilterKind = singleKind }, parsed.Has("--dry-run"), parsed.Has("--skip-refused"));
                    if (singleExit != 0)
                    {
                        multiExit = singleExit;
                    }
                }

                return multiExit;
            }

            return RunAdopt(model, options, parsed.Has("--dry-run"), parsed.Has("--skip-refused"));
        }

        var plan = SyncPlan.Build(model);

        // A target error stops only that target: every file that rendered
        // cleanly is still written or reported, and the command exits 1.
        foreach (var targetError in plan.Errors)
        {
            CliHost.Error.WriteLine(targetError);
        }

        // Non-blocking shape-gate warnings inform the caller without failing sync.
        foreach (var warning in plan.Warnings)
        {
            CliHost.Error.WriteLine($"warning: {warning}");
        }

        var changed = plan.Files
            .Where(file => !File.Exists(file.AbsolutePath) || File.ReadAllText(file.AbsolutePath) != file.Content)
            .ToList();
        var check = parsed.Has("--check");

        if (!check)
        {
            foreach (var file in changed)
            {
                try
                {
                    if (Path.GetDirectoryName(file.AbsolutePath) is { Length: > 0 } folder)
                    {
                        Directory.CreateDirectory(folder);
                    }

                    File.WriteAllText(file.AbsolutePath, file.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    return CommandFailure.Fail($"Cannot write '{PathText.Relative(config.Root, file.AbsolutePath)}': {exception.Message}", json: false, code: 1);
                }
            }

            foreach (var deleted in plan.Deletions)
            {
                try
                {
                    File.Delete(deleted.AbsolutePath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    return CommandFailure.Fail($"Cannot delete '{PathText.Relative(config.Root, deleted.AbsolutePath)}': {exception.Message}", json: false, code: 1);
                }
            }
        }

        foreach (var file in changed)
        {
            CliHost.Out.WriteLine(PathText.Relative(config.Root, file.AbsolutePath));
        }

        foreach (var deleted in plan.Deletions)
        {
            CliHost.Out.WriteLine(PathText.Relative(config.Root, deleted.AbsolutePath));
        }

        var total = changed.Count + plan.Deletions.Count;
        CliHost.Out.WriteLine(check ? $"{total} files would change." : $"{total} files rewritten.");

        var exit = plan.Errors.Count > 0 || (check && total > 0) ? 1 : 0;

        if (parsed.Has("--clients") && !RegenerateClients(config))
        {
            exit = 1;
        }

        return exit;
    }

    /// <summary>Runs <c>litespec sync --audit</c>: writes nothing and prints the audit entries of the scope.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <param name="json">Whether to print the entries as JSON instead of text.</param>
    /// <returns>Exit code 0 when the model parsed; the audit report never fails on a suppressed or refused slice.</returns>
    private static int RunAudit(ProjectModel model, SyncPlan.SyncBuildOptions options, bool json)
    {
        var report = SyncAudit.Build(model, options);

        if (json)
        {
            CliHost.Out.WriteLine(CliJson.Serialize(AuditJson(report, model.Config.Root)));
            return 0;
        }

        foreach (var entry in report.Entries)
        {
            var line = $"{entry.Kind} {entry.Module} {entry.RecordId} {entry.Status} {entry.TargetPath}";
            if (entry.SuppressorPath is { Length: > 0 } suppressor)
            {
                line += $" suppressor={suppressor}";
            }

            if (entry.Trigger is { Length: > 0 } trigger)
            {
                line += $" trigger={trigger}";
            }

            CliHost.Out.WriteLine(line);
        }

        CliHost.Out.WriteLine(
            $"audit: {CountOf(report, "generated")} generated, {CountOf(report, "suppressed")} suppressed, {CountOf(report, "shape-refused")} shape-refused, {CountOf(report, "unconfigured")} unconfigured.");
        return 0;
    }

    /// <summary>Runs <c>litespec sync --diff-suppressed</c>: writes nothing and prints the unified diff of each suppressed pair in scope.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <returns>Exit code 0.</returns>
    private static int RunDiffSuppressed(ProjectModel model, SyncPlan.SyncBuildOptions options)
    {
        var report = SyncAudit.Build(model, options);
        if (report.Suppressed.Count == 0)
        {
            CliHost.Out.WriteLine("No suppressed files in scope.");
            return 0;
        }

        foreach (var pair in report.Suppressed)
        {
            var suppressor = PathText.Relative(model.Config.Root, pair.SuppressorPath);
            var generated = PathText.Relative(model.Config.Root, pair.GeneratedPath);
            var diff = SyncAudit.UnifiedDiff(
                File.ReadAllText(pair.SuppressorPath),
                pair.GeneratedContent,
                "a/" + suppressor,
                "b/" + generated);
            if (diff.Length == 0)
            {
                continue;
            }

            CliHost.Out.WriteLine($"diff --git a/{suppressor} b/{generated}");
            CliHost.Out.Write(diff);
        }

        return 0;
    }

    /// <summary>Runs <c>litespec sync --adopt</c>: prints each preserved companion, skipped refused slice, deleted suppressor and written replacement, or the refusal.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">The scoped sync build options.</param>
    /// <param name="dryRun">Whether to list the files without changing them.</param>
    /// <param name="skipRefused">Whether to skip shape-refused slices and adopt the remaining suppressed files.</param>
    /// <returns>Exit code 0 when adoption completed, 1 when adoption refused.</returns>
    private static int RunAdopt(ProjectModel model, SyncPlan.SyncBuildOptions options, bool dryRun, bool skipRefused)
    {
        var result = SyncAudit.Adopt(model, options, dryRun, skipRefused);

        foreach (var path in result.Preserved)
        {
            CliHost.Out.WriteLine($"preserved: {path}");
        }

        foreach (var skipped in result.Skipped)
        {
            CliHost.Out.WriteLine(skipped);
        }

        if (result.Refusals.Count > 0)
        {
            foreach (var refusal in result.Refusals)
            {
                CliHost.Error.WriteLine(refusal);
            }

            return 1;
        }

        if (dryRun)
        {
            foreach (var path in result.Deleted)
            {
                CliHost.Out.WriteLine($"would delete: {path}");
            }

            foreach (var path in result.Written)
            {
                CliHost.Out.WriteLine($"would write: {path}");
            }

            CliHost.Out.WriteLine($"{result.Deleted.Count} files would be deleted, {result.Written.Count} files would be written.");
            return 0;
        }

        foreach (var path in result.Deleted)
        {
            CliHost.Out.WriteLine($"deleted: {path}");
        }

        foreach (var path in result.Written)
        {
            CliHost.Out.WriteLine($"written: {path}");
        }

        CliHost.Out.WriteLine($"{result.Deleted.Count + result.Written.Count} files adopted.");
        return 0;
    }

    /// <summary>The JSON form of one audit report: its entries, its suppressed pairs and its per-status counts.</summary>
    /// <param name="report">The audit report to serialize.</param>
    /// <param name="root">The consumer root the pair paths are relative to.</param>
    /// <returns>The JSON object.</returns>
    private static JsonObject AuditJson(SyncAudit.AuditReport report, string root)
    {
        var entries = new JsonArray();
        foreach (var entry in report.Entries)
        {
            entries.Add((JsonNode)new JsonObject
            {
                ["kind"] = entry.Kind,
                ["module"] = entry.Module,
                ["recordId"] = entry.RecordId,
                ["targetPath"] = entry.TargetPath,
                ["status"] = entry.Status,
                ["suppressorPath"] = (JsonNode?)entry.SuppressorPath,
                ["trigger"] = (JsonNode?)entry.Trigger,
                ["reason"] = (JsonNode?)entry.Reason,
            });
        }

        var suppressed = new JsonArray();
        foreach (var pair in report.Suppressed)
        {
            suppressed.Add((JsonNode)new JsonObject
            {
                ["kind"] = pair.Kind,
                ["module"] = pair.Module,
                ["recordId"] = pair.RecordId,
                ["targetPath"] = PathText.Relative(root, pair.GeneratedPath),
                ["status"] = "suppressed",
                ["suppressorPath"] = PathText.Relative(root, pair.SuppressorPath),
                ["trigger"] = pair.Trigger,
                ["preserved"] = pair.PreservesSuppressor,
            });
        }

        return new JsonObject
        {
            ["entries"] = entries,
            ["suppressed"] = suppressed,
            ["summary"] = new JsonObject
            {
                ["generated"] = CountOf(report, "generated"),
                ["suppressed"] = CountOf(report, "suppressed"),
                ["shapeRefused"] = CountOf(report, "shape-refused"),
                ["unconfigured"] = CountOf(report, "unconfigured"),
            },
        };
    }

    /// <summary>The number of audit entries with one status.</summary>
    /// <param name="report">The audit report.</param>
    /// <param name="status">The status to count.</param>
    /// <returns>The entry count.</returns>
    private static int CountOf(SyncAudit.AuditReport report, string status) =>
        report.Entries.Count(entry => string.Equals(entry.Status, status, StringComparison.Ordinal));

    /// <summary>
    ///     Runs each configured client's OpenAPI export and regeneration steps in
    ///     its package folder: the package export script when one is configured
    ///     (<c>api:export</c>, <c>openapi:export</c>, or <c>export:openapi</c>),
    ///     then the <c>api:codegen</c> script, or <c>openapi-ts</c> against the
    ///     package <c>openapi.config.ts</c> when the package declares no script.
    /// </summary>
    /// <param name="config">The consumer declaration holding the frontend clients.</param>
    /// <returns>True when every configured client regenerated; otherwise false.</returns>
    private static bool RegenerateClients(ConsumerConfig config)
    {
        var packages = ClientPackages(config);

        if (packages.Count == 0)
        {
            CliHost.Error.WriteLine(
                "No configured frontend client to regenerate: name a frontend client contract and generated folder in the project file.");
            return false;
        }

        var regenerated = true;
        foreach (var package in packages)
        {
            var relative = PathText.Relative(config.Root, package);
            var scripts = ReadScripts(package, relative, ref regenerated);

            if (scripts is null)
            {
                continue;
            }

            var exportScript = ExportScriptOf(scripts);
            if (exportScript is not null
                && !RunStep(package, relative, "pnpm", ["run", exportScript], ref regenerated))
            {
                continue;
            }

            if (scripts.Contains("api:codegen"))
            {
                RunStep(package, relative, "pnpm", ["run", "api:codegen"], ref regenerated);
            }
            else if (File.Exists(Path.Combine(package, "openapi.config.ts")))
            {
                RunStep(package, relative, "pnpm", ["exec", "openapi-ts", "-c", "openapi.config.ts"], ref regenerated);
            }
            else
            {
                CliHost.Error.WriteLine(
                    $"Cannot regenerate the client in '{relative}': no api:codegen script and no openapi.config.ts configure the @hey-api/openapi-ts generator there.");
                regenerated = false;
            }
        }

        return regenerated;
    }

    /// <summary>The package folders holding a configured client, in path order, without duplicates.</summary>
    /// <param name="config">The consumer declaration holding the frontend clients.</param>
    /// <returns>The client package folders.</returns>
    private static List<string> ClientPackages(ConsumerConfig config)
    {
        var seeds = new List<string>();

        foreach (var frontend in config.Frontends)
        {
            if (frontend.Client is { } client)
            {
                seeds.Add(Path.GetDirectoryName(client.Contract) ?? client.Contract);
                seeds.Add(client.Generated);
            }
        }

        if (config.ContractPath is { } contract)
        {
            seeds.Add(Path.GetDirectoryName(contract) ?? contract);
        }

        if (config.ApiClientSrc.Length > 0)
        {
            seeds.Add(config.ApiClientSrc);
        }

        var packages = new List<string>();
        foreach (var seed in seeds)
        {
            if (PackageOf(seed, config.Root) is { } package
                && !packages.Contains(package, StringComparer.Ordinal))
            {
                packages.Add(package);
            }
        }

        packages.Sort(StringComparer.Ordinal);
        return packages;
    }

    /// <summary>
    ///     The folder holding <c>openapi.config.ts</c> at or above a seed folder,
    ///     up to and including the consumer root, or null when none holds one.
    /// </summary>
    /// <param name="seed">The folder to start from: a contract folder, a generated folder, or the client sources.</param>
    /// <param name="root">The consumer root the walk stops at.</param>
    /// <returns>The package folder, or null.</returns>
    private static string? PackageOf(string seed, string root)
    {
        for (var folder = Path.GetFullPath(seed); ; folder = Path.GetDirectoryName(folder) ?? folder)
        {
            if (File.Exists(Path.Combine(folder, "openapi.config.ts")))
            {
                return folder;
            }

            if (string.Equals(folder, Path.GetFullPath(root), StringComparison.Ordinal)
                || Path.GetDirectoryName(folder) is null)
            {
                return null;
            }
        }
    }

    /// <summary>The script names a package folder declares, or null when its package file cannot be read.</summary>
    /// <param name="package">The client package folder.</param>
    /// <param name="relative">The package folder relative to the consumer root, for messages.</param>
    /// <param name="regenerated">Set false when the package file cannot be read.</param>
    /// <returns>The script names, or null.</returns>
    private static HashSet<string>? ReadScripts(string package, string relative, ref bool regenerated)
    {
        var file = Path.Combine(package, "package.json");
        var scripts = new HashSet<string>(StringComparer.Ordinal);

        if (!File.Exists(file))
        {
            return scripts;
        }

        try
        {
            if (JsonNode.Parse(File.ReadAllText(file)) is JsonObject document
                && document["scripts"] is JsonObject declared)
            {
                foreach (var pair in declared)
                {
                    scripts.Add(pair.Key);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        {
            CliHost.Error.WriteLine($"Cannot read '{relative}/package.json': {exception.Message}");
            regenerated = false;
            return null;
        }

        return scripts;
    }

    /// <summary>The configured OpenAPI export script name, or null when the package declares none.</summary>
    /// <param name="scripts">The script names the package declares.</param>
    /// <returns>The export script name, or null.</returns>
    private static string? ExportScriptOf(HashSet<string> scripts)
    {
        foreach (var candidate in new[] { "api:export", "openapi:export", "export:openapi" })
        {
            if (scripts.Contains(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Runs one client step in its package folder and reports the outcome.</summary>
    /// <param name="package">The client package folder.</param>
    /// <param name="relative">The package folder relative to the consumer root, for messages.</param>
    /// <param name="file">The program to run.</param>
    /// <param name="args">The program arguments, in order.</param>
    /// <param name="regenerated">Set false when the step fails.</param>
    /// <returns>True when the step exits 0; otherwise false.</returns>
    private static bool RunStep(
        string package, string relative, string file, IReadOnlyList<string> args, ref bool regenerated)
    {
        var result = ProcessRunner.Capture(file, args, package, TimeSpan.FromMinutes(5));
        var command = file + " " + string.Join(" ", args);

        if (result.Status == 0)
        {
            CliHost.Out.WriteLine($"{relative}: ran {command}.");
            return true;
        }

        var detail = result.Error.Trim().Length > 0 ? result.Error.Trim() : result.Stdout.Trim();
        CliHost.Error.WriteLine(detail.Length > 0
            ? $"Cannot regenerate the client in '{relative}': {command} failed: {TailOf(detail)}"
            : $"Cannot regenerate the client in '{relative}': {command} failed.");
        regenerated = false;
        return false;
    }

    /// <summary>The last lines of a step failure, kept short enough for one message.</summary>
    /// <param name="detail">The captured failure text.</param>
    /// <returns>The last three non-empty lines.</returns>
    private static string TailOf(string detail)
    {
        var lines = detail.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .TakeLast(3)
            .ToList();
        return string.Join(" ", lines);
    }

    /// <summary>Whether the finding reports a file the reader could not read, rather than a record the file holds.</summary>
    /// <param name="finding">The record-invalid finding.</param>
    /// <returns>True when the file does not parse.</returns>
    private static bool IsParseFailure(Finding finding) =>
        finding.Message.Contains("could not be read", StringComparison.Ordinal)
        || finding.Message.StartsWith("The glossary is not YAML", StringComparison.Ordinal);
}
