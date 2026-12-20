using System.ComponentModel;
using System.Text;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Runs chunked <c>fuse check &lt;paths&gt; --brief</c> verification over generated C# files
///     written by <c>litespec sync --verify</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SyncVerifyRunner
{
    /// <summary>The default character budget per <c>fuse check</c> invocation to stay well below OS command-line limits.</summary>
    internal const int DefaultMaxCommandLength = 16_000;

    /// <summary>The program name invoked for post-sync verification.</summary>
    const string FuseProgram = "fuse";

    /// <summary>The longest time one <c>fuse check</c> invocation may run before it is killed and reported as failed.</summary>
    static readonly TimeSpan FuseTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     Test hook replacing the real process runner inside <see cref="Verify"/> when no
    ///     explicit runner is given, so CLI end-to-end tests can inject a fake without a
    ///     <c>fuse</c> executable on PATH.
    /// </summary>
    internal static readonly AsyncLocal<ProcessRunner?> TestRunner = new();

    /// <summary>Delegate executing an external process for testability.</summary>
    /// <param name="fileName">The executable name to launch.</param>
    /// <param name="arguments">The argument list passed to the executable.</param>
    /// <param name="workingDirectory">The working directory for the process.</param>
    /// <returns>The exit code, standard output, and standard error.</returns>
    internal delegate (int ExitCode, string Stdout, string Stderr) ProcessRunner(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory);

    /// <summary>The outcome of running post-sync Fuse verification.</summary>
    /// <param name="Passed">True when verification passed or no generated C# files needed checking.</param>
    /// <param name="FuseUnavailable">True when the <c>fuse</c> executable could not be found on PATH.</param>
    /// <param name="ChunksRun">The number of <c>fuse check</c> invocations executed.</param>
    /// <param name="Output">Combined standard output across chunks.</param>
    /// <param name="Error">Combined standard error or diagnostic message across chunks.</param>
    internal sealed record Result(
        bool Passed,
        bool FuseUnavailable,
        int ChunksRun,
        string Output,
        string Error);

    /// <summary>Verifies changed generated C# files with chunked <c>fuse check --brief</c>.</summary>
    /// <param name="root">The consumer repository root directory.</param>
    /// <param name="changedCsFiles">The changed or newly written C# file paths (relative to root or absolute).</param>
    /// <param name="runner">Optional custom process runner for tests.</param>
    /// <param name="maxCommandLength">Maximum argument length per chunk invocation.</param>
    /// <returns>The verification result.</returns>
    internal static Result Verify(
        string root,
        IReadOnlyList<string> changedCsFiles,
        ProcessRunner? runner = null,
        int maxCommandLength = DefaultMaxCommandLength)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(changedCsFiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCommandLength);

        var paths = ChangedCsPaths(changedCsFiles);

        if (paths.Count == 0)
        {
            return new Result(Passed: true, FuseUnavailable: false, ChunksRun: 0, Output: string.Empty, Error: string.Empty);
        }

        var run = runner ?? TestRunner.Value ?? DefaultRunner;
        var chunks = ChunkPaths(paths, maxCommandLength);
        var output = new StringBuilder();
        var error = new StringBuilder();
        var chunksRun = 0;
        var passed = true;

        foreach (var chunk in chunks)
        {
            chunksRun++;

            (int ExitCode, string Stdout, string Stderr) invocation;
            try
            {
                invocation = run(FuseProgram, ChunkArguments(chunk), root);
            }
            catch (Exception exception) when (exception is Win32Exception or FileNotFoundException)
            {
                AppendBlock(error, UnavailableMessage(exception));
                return new Result(
                    Passed: false,
                    FuseUnavailable: true,
                    ChunksRun: chunksRun,
                    Output: output.ToString(),
                    Error: error.ToString());
            }

            AppendBlock(output, invocation.Stdout);
            AppendBlock(error, invocation.Stderr);

            if (invocation.ExitCode != 0)
            {
                passed = false;
            }
        }

        return new Result(
            Passed: passed,
            FuseUnavailable: false,
            ChunksRun: chunksRun,
            Output: output.ToString(),
            Error: error.ToString());
    }

    /// <summary>The distinct C# paths in input order, with blank and non-C# entries dropped.</summary>
    /// <param name="changedCsFiles">The changed or newly written file paths.</param>
    /// <returns>The C# paths to verify.</returns>
    static List<string> ChangedCsPaths(IReadOnlyList<string> changedCsFiles)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in changedCsFiles)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                continue;
            }

            var path = entry.Trim();

            if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (seen.Add(path))
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    /// <summary>
    ///     Splits paths into chunks whose <c>fuse check &lt;paths&gt; --brief</c> command line
    ///     fits the budget. A single path longer than the budget still forms a chunk alone,
    ///     because a path cannot be split across invocations.
    /// </summary>
    /// <param name="paths">The C# paths to verify, in order.</param>
    /// <param name="maxCommandLength">Maximum command-line length per invocation.</param>
    /// <returns>The path chunks, in order.</returns>
    static List<List<string>> ChunkPaths(IReadOnlyList<string> paths, int maxCommandLength)
    {
        var overhead = FuseProgram.Length + 1 + "check".Length + 1 + "--brief".Length;
        var chunks = new List<List<string>>();
        var current = new List<string>();
        var currentLength = overhead;

        foreach (var path in paths)
        {
            var cost = 1 + QuotedLength(path);

            if (current.Count > 0 && currentLength + cost > maxCommandLength)
            {
                chunks.Add(current);
                current = [];
                currentLength = overhead;
            }

            current.Add(path);
            currentLength += cost;
        }

        if (current.Count > 0)
        {
            chunks.Add(current);
        }

        return chunks;
    }

    /// <summary>The length of a path as it appears on a command line, with quotes when it holds a space or a quote.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The command-line length of the path.</returns>
    static int QuotedLength(string path) =>
        path.Length + (path.Contains(' ') || path.Contains('"') ? 2 : 0);

    /// <summary>The <c>fuse check</c> arguments for one chunk: the chunk paths between <c>check</c> and <c>--brief</c>.</summary>
    /// <param name="chunk">The paths in the chunk.</param>
    /// <returns>The argument list for one invocation.</returns>
    static List<string> ChunkArguments(IReadOnlyList<string> chunk)
    {
        var arguments = new List<string> { "check" };
        arguments.AddRange(chunk);
        arguments.Add("--brief");
        return arguments;
    }

    /// <summary>
    ///     Diagnostic reported when the <c>fuse</c> program could not be started, naming the
    ///     manual command that verifies the changed files instead.
    /// </summary>
    /// <param name="exception">The start failure reported by the process runner.</param>
    /// <returns>The diagnostic message.</returns>
    static string UnavailableMessage(Exception exception)
    {
        const string message = "fuse is not available on PATH, so post-sync verification did not run. "
            + "Install fuse, then run 'fuse check <changed-files> --brief' on the changed files manually.";
        var detail = exception.Message.Trim();
        return detail.Length == 0 ? message : $"{message} ({detail})";
    }

    /// <summary>Appends one chunk output block, starting it on a new line when another block precedes it.</summary>
    /// <param name="buffer">The accumulated output.</param>
    /// <param name="text">The chunk output to append, or null.</param>
    static void AppendBlock(StringBuilder buffer, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (buffer.Length > 0 && buffer[^1] != '\n')
        {
            buffer.Append('\n');
        }

        buffer.Append(text);
    }

    /// <summary>
    ///     Runs the real <c>fuse</c> program through the shared process runner. The shared
    ///     runner reports a missing program as exit code 1 with an <c>is not available</c>
    ///     message instead of throwing, so that message is raised here as a
    ///     <see cref="Win32Exception"/> and reported by <see cref="Verify"/> as unavailable.
    /// </summary>
    /// <param name="fileName">The executable name to launch.</param>
    /// <param name="arguments">The argument list passed to the executable.</param>
    /// <param name="workingDirectory">The working directory for the process.</param>
    /// <returns>The exit code, standard output, and standard error.</returns>
    static (int ExitCode, string Stdout, string Stderr) DefaultRunner(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory)
    {
        var result = LiteSpec.Cli.Model.ProcessRunner.Capture(fileName, arguments, workingDirectory, FuseTimeout);

        if (result.Status != 0
            && string.Equals(result.Error.Trim(), $"{fileName} is not available.", StringComparison.Ordinal))
        {
            throw new Win32Exception($"The program '{fileName}' could not be started.");
        }

        return (result.Status, result.Stdout, result.Error);
    }
}
