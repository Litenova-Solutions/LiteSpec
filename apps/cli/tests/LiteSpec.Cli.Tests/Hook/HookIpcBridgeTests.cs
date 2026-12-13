using System.Text.Json;
using LiteSpec.Cli.Hook;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;

namespace LiteSpec.Cli.Tests.Hook;

/// <summary>Proves the hook reaches the warm serve socket when a session listens, and falls back to the cold build when none does.</summary>
[Collection("ConsoleCapture")]
public sealed class HookIpcBridgeTests
{
    /// <summary>The console gate: command runs write to the process console, so only one runs at once.</summary>
    static readonly object ConsoleGate = new();

    /// <summary>A warm post-edit request answers the judgment provisions from the listening session, inside the line cap.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void WarmPostEditRequestAnswersFromTheListeningSession()
    {
        using var temp = ModelFixture.Prepare("small");
        var handler = WriteHandler(temp.Path);
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        var answered = ServeIpcServer.TryWarmRequest(temp.Path, "post-edit", [handler], out var exit, out var output);

        Assert.True(answered, "the listening session answers the warm request");
        Assert.Equal(0, exit);
        Assert.Contains("litespec/", output, StringComparison.Ordinal);
        Assert.True(output.Split('\n').Length is >= 1 and <= 40, "the warm post-edit output stays inside the 40-line cap");

        if (!OperatingSystem.IsWindows())
        {
            Assert.True(File.Exists(ServeIpcServer.SocketPathFor(temp.Path)), "the session bound its temp socket");
            Assert.True(File.Exists(ServeIpcServer.WorkspaceSocketPathFor(temp.Path)), "the session bound its workspace socket");
        }
    }

    /// <summary>Hook post-edit through the command asks the listening session and prints its answer.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void HookPostEditUsesTheListeningSession()
    {
        using var temp = ModelFixture.Prepare("small");
        var handler = WriteHandler(temp.Path);
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);
        var payload = JsonSerializer.Serialize(new { tool_input = new { file_path = handler } });

        var (status, stdout, _) = RunHook(["post-edit", "--root", temp.Path], new StringReader(payload));

        Assert.Equal(0, status);
        var lines = stdout.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0).ToList();
        Assert.True(lines.Count is >= 1 and <= 40, $"post-edit prints at most 40 lines, printed {lines.Count}");
        Assert.Contains(lines, line => line.Contains("litespec/", StringComparison.Ordinal));
    }

    /// <summary>With no session listening, the warm request fails and hook post-edit falls back to the cold build with the same answer shape.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void ColdFallbackWhenNoSessionListens()
    {
        using var temp = ModelFixture.Prepare("small");
        var handler = WriteHandler(temp.Path);

        var answered = ServeIpcServer.TryWarmRequest(temp.Path, "post-edit", [handler], out _, out _);

        Assert.False(answered, "no session listens, so the warm request fails");

        var payload = JsonSerializer.Serialize(new { tool_input = new { file_path = handler } });
        var (status, stdout, _) = RunHook(["post-edit", "--root", temp.Path], new StringReader(payload));

        Assert.Equal(0, status);
        var lines = stdout.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0).ToList();
        Assert.True(lines.Count is >= 1 and <= 40, $"post-edit prints at most 40 lines, printed {lines.Count}");
        Assert.Contains(lines, line => line.Contains("litespec/", StringComparison.Ordinal));
    }

    /// <summary>A warm pre-stop request answers the pre-stop verdict for the named paths, and for no paths at all.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void WarmPreStopRequestAnswersForPathsAndForNone()
    {
        using var temp = ModelFixture.Prepare("small");
        var handler = WriteHandler(temp.Path);
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        var answered = ServeIpcServer.TryWarmRequest(temp.Path, "pre-stop", [handler], out var exit, out var output);

        Assert.True(answered, "the listening session answers the warm pre-stop request");
        Assert.True(exit is 0 or 2, $"pre-stop answers 0 or 2, answered {exit}");
        Assert.True(
            output.Contains("Pre-stop check:", StringComparison.Ordinal) || output.Contains("blocking", StringComparison.Ordinal),
            $"pre-stop answers its verdict, answered: {output}");

        var emptyAnswered = ServeIpcServer.TryWarmRequest(temp.Path, "pre-stop", [], out var emptyExit, out var emptyOutput);

        Assert.True(emptyAnswered, "the listening session answers an empty pre-stop request");
        Assert.Equal(0, emptyExit);
        Assert.Contains("no changed files since HEAD", emptyOutput, StringComparison.Ordinal);
    }

    /// <summary>An unknown warm operation is refused by the session, so the caller falls back.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void UnknownWarmOperationFallsBack()
    {
        using var temp = ModelFixture.Prepare("small");
        var handler = WriteHandler(temp.Path);
        var config = ConsumerConfig.Load(temp.Path);
        using var state = new ServeModel(config);
        using var server = ServeIpcServer.Start(state);

        var answered = ServeIpcServer.TryWarmRequest(temp.Path, "bogus", [handler], out _, out _);

        Assert.False(answered, "the session refuses an unknown operation");
    }

    /// <summary>A stale socket file is replaced at startup, and a clean shutdown deletes the bound socket files.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void StaleSocketFileIsReplacedAndCleanedUpOnShutdown()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var temp = ModelFixture.Prepare("small");
        var handler = WriteHandler(temp.Path);
        var primary = ServeIpcServer.SocketPathFor(temp.Path);
        var workspace = ServeIpcServer.WorkspaceSocketPathFor(temp.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(workspace)!);
        File.WriteAllText(primary, "stale socket file");
        File.WriteAllText(workspace, "stale socket file");

        try
        {
            var config = ConsumerConfig.Load(temp.Path);
            using var state = new ServeModel(config);
            using var server = ServeIpcServer.Start(state);

            var answered = ServeIpcServer.TryWarmRequest(temp.Path, "post-edit", [handler], out var exit, out _);
            Assert.True(answered, "the session bound over the stale socket files");
            Assert.Equal(0, exit);

            server.Dispose();

            Assert.False(File.Exists(primary), "shutdown deletes the temp socket file it bound");
            Assert.False(File.Exists(workspace), "shutdown deletes the workspace socket file it bound");
            Assert.False(
                ServeIpcServer.TryWarmRequest(temp.Path, "post-edit", [handler], out _, out _),
                "nothing listens after shutdown, so the caller falls back");
        }
        finally
        {
            if (File.Exists(primary))
            {
                File.Delete(primary);
            }

            if (File.Exists(workspace))
            {
                File.Delete(workspace);
            }
        }
    }

    /// <summary>A serve session run through RunSession binds over a stale socket file and deletes it when the session ends.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void ServeSessionCleansItsSocketOnShutdown()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var temp = ModelFixture.Prepare("small");
        var primary = ServeIpcServer.SocketPathFor(temp.Path);
        var workspace = ServeIpcServer.WorkspaceSocketPathFor(temp.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(workspace)!);
        File.WriteAllText(primary, "stale socket file");
        File.WriteAllText(workspace, "stale socket file");

        try
        {
            var config = ConsumerConfig.Load(temp.Path);
            using var input = new StringReader("");
            using var output = new StringWriter();

            var exit = ServeCommand.RunSession(input, output, config);

            Assert.Equal(0, exit);
            Assert.False(File.Exists(primary), "the session deleted its temp socket file at shutdown");
            Assert.False(File.Exists(workspace), "the session deleted its workspace socket file at shutdown");
        }
        finally
        {
            if (File.Exists(primary))
            {
                File.Delete(primary);
            }

            if (File.Exists(workspace))
            {
                File.Delete(workspace);
            }
        }
    }

    /// <summary>Socket paths are deterministic per root: the same root names the same endpoint, a different root another.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void SocketPathsAreDeterministicPerRoot()
    {
        using var temp = ModelFixture.Prepare("small");
        var root = temp.Path;
        var other = Path.Combine(root, "elsewhere");

        Assert.Equal(ServeIpcServer.SocketPathFor(root), ServeIpcServer.SocketPathFor(root));
        Assert.Equal(
            ServeIpcServer.SocketPathFor(root),
            ServeIpcServer.SocketPathFor(root + Path.DirectorySeparatorChar));
        Assert.NotEqual(ServeIpcServer.SocketPathFor(root), ServeIpcServer.SocketPathFor(other));
        Assert.Equal(
            ServeIpcServer.SocketPathsFor(root)[0],
            ServeIpcServer.SocketPathFor(root));

        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(
                Path.GetFullPath(Path.Combine(root, ".litespec", ".serve.sock")),
                ServeIpcServer.WorkspaceSocketPathFor(root));
            Assert.Contains("litespec-serve-", ServeIpcServer.SocketPathFor(root), StringComparison.Ordinal);
        }
    }

    /// <summary>Writes a command handler marking the register-copy use case, so the edited file has governing provisions.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The absolute handler path.</returns>
    static string WriteHandler(string root)
    {
        var folder = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Copies", "RegisterCopy");
        Directory.CreateDirectory(folder);
        var handler = Path.Combine(folder, "RegisterCopyCommandHandler.cs");
        File.WriteAllText(handler, "// <implements>use-case/lending.register-copy</implements>\npublic sealed class RegisterCopyCommandHandler { }\n");
        return handler;
    }

    /// <summary>Runs the hook command with the process console redirected, so the case reads the exit code and the output together.</summary>
    /// <param name="args">The command arguments.</param>
    /// <param name="input">The standard input text for post-edit.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    static (int Status, string Stdout, string Stderr) RunHook(string[] args, TextReader input)
    {
        lock (ConsoleGate)
        {
            var stdout = new StringWriter();
            var stderr = new StringWriter();
            var previousOut = Console.Out;
            var previousError = Console.Error;
            Console.SetOut(stdout);
            Console.SetError(stderr);

            try
            {
                var status = HookCommand.Run(args, input);
                stdout.Flush();
                stderr.Flush();
                return (status, stdout.ToString(), stderr.ToString());
            }
            finally
            {
                Console.SetOut(previousOut);
                Console.SetError(previousError);
            }
        }
    }
}
