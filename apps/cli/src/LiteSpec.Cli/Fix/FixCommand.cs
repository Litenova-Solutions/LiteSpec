using System.Text;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.CommandLine;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Fix
{
    /// <summary>
    ///     The <c>litespec fix</c> command: applies one deterministic Roslyn codemod to the consumer
    ///     C# files under the declared code roots, or under every root when none exist. Each run
    ///     takes exactly one mode: <c>--messages-to-init</c> converts positional message
    ///     constructions to object initializers across source and test roots;
    ///     <c>--split-validators</c> moves custom validator checks into
    ///     <c>partial void ValidateAdditional</c> companions so the generated validators own the
    ///     structural checks; <c>--partialize-repositories</c> makes concrete repositories partial,
    ///     renames them to the configured sync prefix, and deletes only standard CRUD bodies;
    ///     <c>--extract-audit-hooks</c> moves inline audit calls of command handlers into
    ///     <c>partial void ConfigureAudit</c> companion files. Generated files are never rewritten.
    ///     <c>--module</c> limits the scan to files under a module folder and <c>--dry-run</c>
    ///     reports the files that would change without writing.
    /// </summary>
    /// <follows>litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate</follows>
    static class FixCommand
    {
        /// <summary>The usage text for the fix command, printed on help and on usage errors.</summary>
        public const string Usage = """
            Usage:
              litespec fix <mode> [--root <consumer>] [--module <module>] [--dry-run]
              litespec fix --help

            Applies one deterministic Roslyn codemod to the consumer C# files. Exactly one mode
            applies per run.

              --messages-to-init        Rewrite positional record constructions such as
                                        new BorrowCopyCommand(a, b) as object initializers
                                        across src and tests.
              --split-validators        Move custom ValidateAsync checks into partial void
                                        ValidateAdditional companions and delete the structural
                                        checks the generated validators render.
              --partialize-repositories Make concrete repositories partial, rename them to the
                                        configured sync prefix, and delete standard CRUD methods
                                        whose bodies match the standard patterns.
              --extract-audit-hooks     Move inline _audit.WithProperty calls of command handlers
                                        into partial void ConfigureAudit companion files.

              --root                    The consumer repository to read. Defaults to the working directory.
              --module                  Limit the scan to files under this module folder.
              --dry-run                 Report the files that would change without writing.
              --help                    Print this text and exit.

            Exit codes: 0 the codemod ran, 1 a file could not be read or written, 2 the options are invalid or the project file is missing.
            """;

        /// <summary>The mode flags, in usage order.</summary>
        static readonly string[] ModeFlags = ["--messages-to-init", "--split-validators", "--partialize-repositories", "--extract-audit-hooks"];

        /// <summary>Runs the fix command.</summary>
        /// <param name="args">The command arguments.</param>
        /// <returns>The exit code: 0 the codemod ran, 1 an I/O failure, 2 usage error or unreadable consumer.</returns>
        public static int Run(string[] args)
        {
            if (args is ["--help"] or ["-h"] or ["help"])
            {
                CliHost.Out.WriteLine(Usage);
                return 0;
            }

            var parsed = CliArgs.Parse(
                args,
                [.. ModeFlags, "--dry-run"],
                ["--root", "--module"],
                maxPositionals: 0);

            if (parsed.Help && parsed.Error is null)
            {
                CliHost.Out.WriteLine(Usage);
                return 0;
            }

            if (parsed.Error is { } error)
            {
                return CommandFailure.UsageError(error, Usage, json: false);
            }

            var modes = ModeFlags.Where(flag => parsed.Has(flag)).ToList();

            if (modes.Count != 1)
            {
                return CommandFailure.UsageError(
                    modes.Count == 0
                        ? "Fix needs one mode: --messages-to-init, --split-validators, --partialize-repositories or --extract-audit-hooks."
                        : "Fix takes exactly one mode per run.",
                    Usage,
                    json: false);
            }

            var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

            if (config is null)
            {
                return openExit;
            }

            var dryRun = parsed.Has("--dry-run");

            try
            {
                var outcome = modes[0] switch
                {
                    "--messages-to-init" => MessagesToInit(config, parsed.Value("--module"), dryRun),
                    "--split-validators" => SplitValidators(config, parsed.Value("--module"), dryRun),
                    "--partialize-repositories" => PartializeRepositories(config, parsed.Value("--module"), dryRun),
                    _ => ExtractAuditHooks(config, parsed.Value("--module"), dryRun),
                };
                Print(modes[0], outcome, dryRun);
                return 0;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return CommandFailure.Fail($"Cannot apply the fix codemod: {exception.Message}", json: false, code: 1);
            }
        }

        /// <summary>One codemod outcome: changed files, created files, moved files and skip notes.</summary>
        /// <param name="ChangedFiles">The consumer-relative files changed, or that a dry run would change.</param>
        /// <param name="CreatedFiles">The consumer-relative companion files created, or that a dry run would create.</param>
        /// <param name="MovedFiles">The renames applied, as "from -&gt; to" consumer-relative lines.</param>
        /// <param name="Skipped">One note per skipped class or file, in path order.</param>
        sealed record Outcome(
            List<string> ChangedFiles,
            List<string> CreatedFiles,
            List<string> MovedFiles,
            List<string> Skipped);

        /// <summary>Runs the messages-to-init codemod over source and test roots.</summary>
        /// <param name="config">The consumer configuration.</param>
        /// <param name="module">The optional module folder filter.</param>
        /// <param name="dryRun">True to report without writing.</param>
        /// <returns>The outcome.</returns>
        static Outcome MessagesToInit(ConsumerConfig config, string? module, bool dryRun)
        {
            var files = FilesOf(config, includeTests: true, module);
            var trees = files.ToDictionary(file => file.Path, file => Parse(file.Text), StringComparer.Ordinal);
            var index = MessagesToInitRewriter.IndexOf(trees.Values);
            var outcome = new Outcome([], [], [], []);

            foreach (var file in files)
            {
                var rewriter = new MessagesToInitRewriter(index);
                var newText = rewriter.Visit(trees[file.Path].GetRoot()).ToString();

                if (rewriter.RewrittenCount > 0 && !string.Equals(newText, file.Text, StringComparison.Ordinal))
                {
                    outcome.ChangedFiles.Add(RelativeOf(config, file.Path));

                    if (!dryRun)
                    {
                        Write(file.Path, newText, file.HasBom);
                    }
                }
            }

            return outcome;
        }

        /// <summary>Runs the split-validators codemod over the code roots.</summary>
        /// <param name="config">The consumer configuration.</param>
        /// <param name="module">The optional module folder filter.</param>
        /// <param name="dryRun">True to report without writing.</param>
        /// <returns>The outcome.</returns>
        static Outcome SplitValidators(ConsumerConfig config, string? module, bool dryRun)
        {
            var outcome = new Outcome([], [], [], []);

            foreach (var file in FilesOf(config, includeTests: false, module))
            {
                var skipped = new List<string>();
                var newText = SplitValidatorsRewriter.Rewrite(file.Text, skipped);
                outcome.Skipped.AddRange(skipped.Select(reason => $"{RelativeOf(config, file.Path)}: {reason}"));

                if (!string.Equals(newText, file.Text, StringComparison.Ordinal))
                {
                    outcome.ChangedFiles.Add(RelativeOf(config, file.Path));

                    if (!dryRun)
                    {
                        Write(file.Path, newText, file.HasBom);
                    }
                }
            }

            return outcome;
        }

        /// <summary>Runs the partialize-repositories codemod over the code roots.</summary>
        /// <param name="config">The consumer configuration.</param>
        /// <param name="module">The optional module folder filter.</param>
        /// <param name="dryRun">True to report without writing.</param>
        /// <returns>The outcome.</returns>
        static Outcome PartializeRepositories(ConsumerConfig config, string? module, bool dryRun)
        {
            var prefixes = PrefixesOf(config);
            var files = FilesOf(config, includeTests: false, module);
            var trees = files.ToDictionary(file => file.Path, file => Parse(file.Text), StringComparer.Ordinal);
            var renameMap = PartializeRepositoriesRewriter.RenameMapOf(trees.Values, prefixes);
            var outcome = new Outcome([], [], [], []);

            foreach (var file in files)
            {
                var newText = new PartializeRepositoriesRewriter(renameMap).Visit(trees[file.Path].GetRoot()).ToString();
                var targetPath = TargetPathOf(file.Path, trees[file.Path], renameMap);

                if (string.Equals(newText, file.Text, StringComparison.Ordinal) && targetPath == file.Path)
                {
                    continue;
                }

                outcome.ChangedFiles.Add(RelativeOf(config, targetPath));

                if (targetPath != file.Path)
                {
                    outcome.MovedFiles.Add($"{RelativeOf(config, file.Path)} -> {RelativeOf(config, targetPath)}");
                }

                if (dryRun)
                {
                    continue;
                }

                if (targetPath != file.Path && !File.Exists(targetPath))
                {
                    Write(targetPath, newText, file.HasBom);
                    File.Delete(file.Path);
                }
                else
                {
                    if (targetPath != file.Path)
                    {
                        outcome.Skipped.Add($"{RelativeOf(config, file.Path)}: skipped the file rename because {RelativeOf(config, targetPath)} already exists.");
                    }

                    Write(file.Path, newText, file.HasBom);
                }
            }

            return outcome;
        }

        /// <summary>Runs the extract-audit-hooks codemod over the code roots.</summary>
        /// <param name="config">The consumer configuration.</param>
        /// <param name="module">The optional module folder filter.</param>
        /// <param name="dryRun">True to report without writing.</param>
        /// <returns>The outcome.</returns>
        static Outcome ExtractAuditHooks(ConsumerConfig config, string? module, bool dryRun)
        {
            var outcome = new Outcome([], [], [], []);

            foreach (var file in FilesOf(config, includeTests: false, module))
            {
                var skipped = new List<string>();
                var (newText, companionText, handlerName) = ExtractAuditHooksRewriter.Rewrite(file.Text, skipped);
                outcome.Skipped.AddRange(skipped.Select(reason => $"{RelativeOf(config, file.Path)}: {reason}"));

                if (companionText is null || handlerName is null || string.Equals(newText, file.Text, StringComparison.Ordinal))
                {
                    continue;
                }

                var companionPath = Path.Combine(
                    Path.GetDirectoryName(file.Path)!,
                    handlerName + ".ConfigureAudit.cs");

                if (File.Exists(companionPath))
                {
                    outcome.Skipped.Add($"{RelativeOf(config, file.Path)}: skipped because {RelativeOf(config, companionPath)} already exists.");
                    continue;
                }

                outcome.ChangedFiles.Add(RelativeOf(config, file.Path));
                outcome.CreatedFiles.Add(RelativeOf(config, companionPath));

                if (!dryRun)
                {
                    Write(file.Path, newText, file.HasBom);
                    Write(companionPath, companionText, hasBom: false);
                }
            }

            return outcome;
        }

        /// <summary>Prints one codemod outcome as text.</summary>
        /// <param name="mode">The mode flag that ran.</param>
        /// <param name="outcome">The outcome.</param>
        /// <param name="dryRun">Whether the run only reported.</param>
        static void Print(string mode, Outcome outcome, bool dryRun)
        {
            var verb = dryRun ? "would change" : "changed";
            CliHost.Out.WriteLine(
                $"{mode}: {outcome.ChangedFiles.Count} file(s) {verb}, {outcome.CreatedFiles.Count} created, {outcome.MovedFiles.Count} moved, {outcome.Skipped.Count} skipped.");

            foreach (var file in outcome.ChangedFiles)
            {
                CliHost.Out.WriteLine($"  {(dryRun ? "would change" : "changed")} {file}");
            }

            foreach (var file in outcome.CreatedFiles)
            {
                CliHost.Out.WriteLine($"  {(dryRun ? "would create" : "created")} {file}");
            }

            foreach (var move in outcome.MovedFiles)
            {
                CliHost.Out.WriteLine($"  {(dryRun ? "would move" : "moved")} {move}");
            }

            foreach (var skipped in outcome.Skipped)
            {
                CliHost.Out.WriteLine($"  skipped {skipped}");
            }
        }

        /// <summary>Reads the repository prefix options from the sync targets.</summary>
        /// <param name="config">The consumer configuration.</param>
        /// <returns>The prefix options for the two repository kinds.</returns>
        static PartializeRepositoriesRewriter.PrefixOptions PrefixesOf(ConsumerConfig config)
        {
            var marten = config.Sync.FirstOrDefault(target => target.Kind == "marten-repositories");
            var efCore = config.Sync.FirstOrDefault(target => target.Kind == "efcore-repositories");
            return new PartializeRepositoriesRewriter.PrefixOptions(
                marten is not null,
                marten?.ClassPrefix,
                efCore is not null,
                efCore?.ClassPrefix);
        }

        /// <summary>The file path a renamed repository class moves to, or the same path when no class renames.</summary>
        /// <param name="path">The current file path.</param>
        /// <param name="tree">The file syntax tree.</param>
        /// <param name="renameMap">The rename map.</param>
        /// <returns>The target path.</returns>
        static string TargetPathOf(string path, SyntaxTree tree, IReadOnlyDictionary<string, string> renameMap)
        {
            var fileName = Path.GetFileNameWithoutExtension(path);

            foreach (var oldName in PartializeRepositoriesRewriter.RepositoryClassesOf(tree))
            {
                if (string.Equals(fileName, oldName, StringComparison.Ordinal)
                    && renameMap.TryGetValue(oldName, out var newName))
                {
                    return Path.Combine(Path.GetDirectoryName(path)!, newName + ".cs");
                }
            }

            return path;
        }

        /// <summary>One scanned C# file.</summary>
        /// <param name="Path">The absolute file path.</param>
        /// <param name="Text">The file text without any byte-order mark.</param>
        /// <param name="HasBom">Whether the file begins with a UTF-8 byte-order mark.</param>
        sealed record SourceFile(string Path, string Text, bool HasBom);

        /// <summary>The C# files a codemod scans, in path order.</summary>
        /// <param name="config">The consumer configuration.</param>
        /// <param name="includeTests">Whether test roots are included.</param>
        /// <param name="module">The optional module folder filter.</param>
        /// <returns>The scanned files.</returns>
        static List<SourceFile> FilesOf(ConsumerConfig config, bool includeTests, string? module)
        {
            var roots = new List<string>();

            foreach (var root in config.ModulesRoots
                .Concat(config.WebApiRoots)
                .Concat(config.WorkerRoots)
                .Concat([config.KernelRoot, config.PlatformRoot])
                .Concat(includeTests ? config.TestRoots : []))
            {
                if (root.Length > 0 && Directory.Exists(root) && !roots.Contains(root, StringComparer.Ordinal))
                {
                    roots.Add(root);
                }
            }

            if (roots.Count == 0)
            {
                roots.Add(config.Root);
            }

            var files = new List<SourceFile>();

            foreach (var root in roots)
            {
                foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
                {
                    if (IsExcluded(path, config.Root, module))
                    {
                        continue;
                    }

                    var (text, hasBom) = Read(path);
                    files.Add(new SourceFile(path, text, hasBom));
                }
            }

            return files.DistinctBy(file => file.Path, StringComparer.Ordinal).OrderBy(file => file.Path, StringComparer.Ordinal).ToList();
        }

        /// <summary>Whether a file is generated, under a build folder, or outside the module filter.</summary>
        /// <param name="path">The absolute file path.</param>
        /// <param name="consumerRoot">The consumer root.</param>
        /// <param name="module">The optional module folder filter.</param>
        /// <returns>True when the file is excluded from the scan.</returns>
        static bool IsExcluded(string path, string consumerRoot, string? module)
        {
            var relative = Path.GetRelativePath(consumerRoot, path);
            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);

            if (segments.Any(segment => segment is "bin" or "obj" or ".git" or ConsumerRoot.FolderName))
            {
                return true;
            }

            var name = Path.GetFileName(path);

            if (name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.IsNullOrEmpty(module))
            {
                return false;
            }

            return !segments.Any(segment => segment.Split('.').Any(part =>
                string.Equals(part, module, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>Parses one source text.</summary>
        /// <param name="text">The C# text.</param>
        /// <returns>The syntax tree.</returns>
        static SyntaxTree Parse(string text) => CSharpSyntaxTree.ParseText(text);

        /// <summary>Reads one file, reporting its byte-order mark.</summary>
        /// <param name="path">The absolute file path.</param>
        /// <returns>The text without the mark and whether it carried one.</returns>
        static (string Text, bool HasBom) Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            var offset = hasBom ? 3 : 0;
            return (Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset), hasBom);
        }

        /// <summary>Writes one file, restoring its byte-order mark when it had one.</summary>
        /// <param name="path">The absolute file path.</param>
        /// <param name="text">The text to write.</param>
        /// <param name="hasBom">Whether to write the mark.</param>
        static void Write(string path, string text, bool hasBom)
        {
            var bytes = Encoding.UTF8.GetBytes(text);

            if (hasBom)
            {
                var withBom = new byte[bytes.Length + 3];
                withBom[0] = 0xEF;
                withBom[1] = 0xBB;
                withBom[2] = 0xBF;
                bytes.CopyTo(withBom, 3);
                File.WriteAllBytes(path, withBom);
            }
            else
            {
                File.WriteAllBytes(path, bytes);
            }
        }

        /// <summary>The consumer-relative path of one absolute path, with forward slashes.</summary>
        /// <param name="config">The consumer configuration.</param>
        /// <param name="path">The absolute path.</param>
        /// <returns>The relative path.</returns>
        static string RelativeOf(ConsumerConfig config, string path) =>
            Path.GetRelativePath(config.Root, path).Replace('\\', '/');
    }

}
#pragma warning disable SA1402 // The dispatch link lives beside its command in this file by the wave contract.
namespace LiteSpec.Cli
{
    /// <summary>The fix dispatch linked from the CLI entry.</summary>
    static partial class CliEntry
    {
        /// <summary>Runs the Roslyn cutover codemods when linked.</summary>
        /// <param name="args">The fix command arguments.</param>
        /// <param name="exitCode">The exit code populated by the linked implementation.</param>
        static partial void RunFix(string[] args, ref int? exitCode) =>
            exitCode = LiteSpec.Cli.Fix.FixCommand.Run(args);
    }
}
#pragma warning restore SA1402
