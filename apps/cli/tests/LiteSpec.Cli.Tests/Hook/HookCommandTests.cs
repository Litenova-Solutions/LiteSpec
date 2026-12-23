using System.Diagnostics;
using System.Text.Json;
using LiteSpec.Cli.Hook;
using LiteSpec.Cli.Tests.Model;

namespace LiteSpec.Cli.Tests.Hook;

/// <summary>Proves <c>litespec hook post-edit</c> prints the judgment provisions and the open findings for the edited file.</summary>
[Collection("ConsoleCapture")]
public sealed class HookCommandTests
{
    /// <summary>The console gate: command runs write to the process console, so only one runs at once.</summary>
    static readonly object ConsoleGate = new();

    /// <summary>Post-edit with a sample PostToolUse payload prints the judgment provisions within the line cap.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void PostEditPrintsJudgmentProvisionsWithinTheLineCap()
    {
        using var temp = ModelFixture.Prepare("small");
        var handler = WriteHandler(temp.Path);
        var payload = JsonSerializer.Serialize(new { tool_input = new { file_path = handler } });

        var (status, stdout, _) = RunHook(["post-edit", "--root", temp.Path], new StringReader(payload));

        Assert.Equal(0, status);
        var lines = stdout.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0).ToList();
        Assert.True(lines.Count > 0, "post-edit prints the provisions for the edited file");
        Assert.True(lines.Count <= 40, $"post-edit prints at most 40 lines, printed {lines.Count}");
        Assert.Contains(lines, line => line.Contains("litespec/", StringComparison.Ordinal));
    }

    /// <summary>Post-edit with no file path stays silent and exits 0.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void PostEditWithNoFilePathStaysSilent()
    {
        using var temp = ModelFixture.Prepare("small");

        var (status, stdout, _) = RunHook(["post-edit", "--root", temp.Path], new StringReader("{}"));

        Assert.Equal(0, status);
        Assert.Equal("", stdout);
    }

    /// <summary>Post-edit --help prints the usage text, and an unknown hook or option is a usage error.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void HookHelpAndUsageErrors()
    {
        using var temp = ModelFixture.Prepare("small");

        var help = RunHook(["--help"], new StringReader(""));
        Assert.Equal(0, help.Status);
        Assert.Contains("litespec hook", help.Stdout, StringComparison.Ordinal);

        Assert.Equal(2, RunHook(["bogus"], new StringReader("")).Status);
        Assert.Equal(2, RunHook(["post-edit", "--bogus", "--root", temp.Path], new StringReader("{}")).Status);
    }

    /// <summary>Pre-stop fails closed with exit 2 when git cannot name a head commit to diff against, instead of passing silently.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void PreStopFailsClosedWhenGitCannotDetermineChangedFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        Git(temp.Path, "init");

        var (status, stdout, stderr) = RunHook(["pre-stop", "--root", temp.Path], new StringReader(""));

        Assert.Equal(2, status);
        Assert.Contains("failed closed", stderr, StringComparison.Ordinal);
        Assert.Contains("could not determine the changed files", stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("skipped", stdout + stderr, StringComparison.Ordinal);
    }

    /// <summary>Pre-stop on a clean tree reports no changed files, and on a valid diff runs the scoped check over the change set.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void PreStopRunsScopedCheckOnValidDiff()
    {
        using var temp = ModelFixture.Prepare("small");
        Git(temp.Path, "init");
        Git(temp.Path, "add", "-A");
        Git(temp.Path, "-c", "user.email=tests@example.invalid", "-c", "user.name=LiteSpec Tests", "commit", "-m", "fixture");

        var clean = RunHook(["pre-stop", "--root", temp.Path], new StringReader(""));

        Assert.Equal(0, clean.Status);
        Assert.Contains("no changed files since HEAD", clean.Stdout, StringComparison.Ordinal);
        Assert.Equal("", clean.Stderr);

        _ = WriteHandler(temp.Path);

        var (status, stdout, stderr) = RunHook(["pre-stop", "--root", temp.Path], new StringReader(""));

        Assert.Equal("", stderr);
        Assert.Contains("change set", stdout, StringComparison.Ordinal);
        Assert.True(status is 0 or 2, $"pre-stop exits 0 or 2 on a valid diff, exited {status}: {stdout}");
    }

    /// <summary>Runs one git command in the prepared root and requires it to succeed.</summary>
    /// <param name="root">The prepared fixture folder, already a repository root after init.</param>
    /// <param name="args">The git arguments.</param>
    static void Git(string root, params string[] args)
    {
        var start = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = root,
        };

        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), "git finishes within a minute");
        Assert.True(
            process.ExitCode == 0,
            $"git {string.Join(" ", args)} exits 0, exited {process.ExitCode}: {stdout.GetAwaiter().GetResult()}{stderr.GetAwaiter().GetResult()}");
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
