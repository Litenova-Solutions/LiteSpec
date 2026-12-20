using System.ComponentModel;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves post-sync Fuse verification runs chunked checks, propagates failures, and reports a missing fuse program without throwing.</summary>
public sealed class SyncVerifyRunnerTests
{
    /// <summary>Verification with no changed C# files passes cleanly and never starts the fuse program.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyWithNoChangedFilesPassesWithoutRunningFuse()
    {
        var fake = new RecordingRunner();

        var result = SyncVerifyRunner.Verify("consumer-root", [], runner: fake.Runner);

        Assert.True(result.Passed);
        Assert.False(result.FuseUnavailable);
        Assert.Equal(0, result.ChunksRun);
        Assert.Equal(string.Empty, result.Output);
        Assert.Equal(string.Empty, result.Error);
        Assert.Empty(fake.Calls);
    }

    /// <summary>Verification passes when one fuse check over the changed files exits 0, and the invocation names the files between check and --brief in the consumer root.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyPassesWhenFuseCheckSucceeds()
    {
        var fake = new RecordingRunner { Respond = _ => (0, "fuse-check-ok", "") };

        var result = SyncVerifyRunner.Verify(
            "consumer-root",
            ["src/Application/Refusals/RefusalCodes.generated.cs", "src/Application/Security/Permissions.generated.cs"],
            runner: fake.Runner);

        Assert.True(result.Passed);
        Assert.False(result.FuseUnavailable);
        Assert.Equal(1, result.ChunksRun);
        Assert.Contains("fuse-check-ok", result.Output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, result.Error);

        var call = Assert.Single(fake.Calls);
        Assert.Equal("fuse", call.FileName);
        Assert.Equal("consumer-root", call.WorkingDirectory);
        Assert.Equal(
            ["check", "src/Application/Refusals/RefusalCodes.generated.cs", "src/Application/Security/Permissions.generated.cs", "--brief"],
            call.Arguments);
    }

    /// <summary>Verification fails, without reporting fuse unavailable, when fuse check exits non-zero, and the failure text reaches the caller.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyPropagatesFailureWhenFuseCheckFails()
    {
        var fake = new RecordingRunner { Respond = _ => (1, "", "error CS1001: Syntax error") };

        var result = SyncVerifyRunner.Verify(
            "consumer-root",
            ["src/Application/Refusals/RefusalCodes.generated.cs"],
            runner: fake.Runner);

        Assert.False(result.Passed);
        Assert.False(result.FuseUnavailable);
        Assert.Equal(1, result.ChunksRun);
        Assert.Contains("CS1001", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Verification splits the changed files into chunks whose command lines fit the budget, keeping every file exactly once and in order.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyChunksPathsWhenCommandWouldExceedBudget()
    {
        var paths = new[]
        {
            "src/File01.generated.cs",
            "src/File02.generated.cs",
            "src/File03.generated.cs",
            "src/File04.generated.cs",
            "src/File05.generated.cs",
        };
        var fake = new RecordingRunner { Respond = _ => (0, "", "") };

        var result = SyncVerifyRunner.Verify("consumer-root", paths, runner: fake.Runner, maxCommandLength: 70);

        Assert.True(result.Passed);
        Assert.Equal(3, result.ChunksRun);
        Assert.Equal(3, fake.Calls.Count);

        foreach (var call in fake.Calls)
        {
            Assert.Equal("check", call.Arguments[0]);
            Assert.Equal("--brief", call.Arguments[^1]);
            Assert.True(
                $"fuse {string.Join(' ', call.Arguments)}".Length <= 70,
                $"chunk command line stays within the budget: {string.Join(' ', call.Arguments)}");
        }

        var checkedPaths = fake.Calls.SelectMany(call => call.Arguments.Skip(1).SkipLast(1)).ToArray();
        Assert.Equal(paths, checkedPaths);
    }

    /// <summary>Verification runs every chunk after a failure and aggregates the output of the passing and failing chunks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyRunsAllChunksAndAggregatesFailureOutput()
    {
        var attempts = 0;
        var fake = new RecordingRunner
        {
            Respond = _ => ++attempts == 1
                ? (1, "first-output", "first-error")
                : (0, "second-output", ""),
        };

        var result = SyncVerifyRunner.Verify(
            "consumer-root",
            ["src/File01.generated.cs", "src/File02.generated.cs", "src/File03.generated.cs"],
            runner: fake.Runner,
            maxCommandLength: 70);

        Assert.False(result.Passed);
        Assert.False(result.FuseUnavailable);
        Assert.Equal(2, result.ChunksRun);
        Assert.Contains("first-output", result.Output, StringComparison.Ordinal);
        Assert.Contains("second-output", result.Output, StringComparison.Ordinal);
        Assert.Contains("first-error", result.Error, StringComparison.Ordinal);
    }

    /// <summary>A single changed file longer than the budget still runs, alone in its chunk, instead of being dropped or refused.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyRunsAnOversizedPathAloneInItsChunk()
    {
        var longPath = "src/" + new string('a', 120) + ".cs";
        var fake = new RecordingRunner { Respond = _ => (0, "", "") };

        var result = SyncVerifyRunner.Verify(
            "consumer-root",
            [longPath, "src/Short.cs"],
            runner: fake.Runner,
            maxCommandLength: 64);

        Assert.True(result.Passed);
        Assert.Equal(2, result.ChunksRun);
        Assert.Equal(["check", longPath, "--brief"], fake.Calls[0].Arguments);
        Assert.Equal(["check", "src/Short.cs", "--brief"], fake.Calls[1].Arguments);
    }

    /// <summary>Verification reports fuse unavailable, without throwing, when the runner cannot start the program, for both start failure shapes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyReportsFuseUnavailableWhenTheProgramCannotStart()
    {
        foreach (var failure in new Func<Exception>[]
        {
            () => new Win32Exception("No such file or directory"),
            () => new FileNotFoundException("No such file or directory"),
        })
        {
            var fake = new RecordingRunner { Respond = _ => throw failure() };

            var result = SyncVerifyRunner.Verify(
                "consumer-root",
                ["src/Application/Refusals/RefusalCodes.generated.cs"],
                runner: fake.Runner);

            Assert.False(result.Passed);
            Assert.True(result.FuseUnavailable);
            Assert.Equal(1, result.ChunksRun);
            Assert.Contains("fuse is not available", result.Error, StringComparison.Ordinal);
            Assert.Single(fake.Calls);
        }
    }

    /// <summary>Verification checks only the distinct C# paths, dropping blank entries, other file kinds, and duplicates.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyIgnoresBlankNonCsAndDuplicatePaths()
    {
        var fake = new RecordingRunner { Respond = _ => (0, "", "") };

        var result = SyncVerifyRunner.Verify(
            "consumer-root",
            ["notes.txt", " src/One.cs ", "src/One.cs", "src/Two.CS", "  "],
            runner: fake.Runner);

        Assert.True(result.Passed);
        var call = Assert.Single(fake.Calls);
        Assert.Equal(["check", "src/One.cs", "src/Two.CS", "--brief"], call.Arguments);
    }

    /// <summary>Verification refuses a non-positive command budget and a missing changed-file list instead of guessing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyRejectsInvalidArguments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SyncVerifyRunner.Verify("consumer-root", ["src/One.cs"], maxCommandLength: 0));
        Assert.Throws<ArgumentNullException>(
            () => SyncVerifyRunner.Verify("consumer-root", null!));
    }

    /// <summary>Verification uses the test runner hook when no runner is given, and an explicit runner takes precedence over the hook.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyUsesTestRunnerHookUnlessARunnerIsGiven()
    {
        var hooked = new RecordingRunner { Respond = _ => (0, "hooked-ok", "") };
        var previous = SyncVerifyRunner.TestRunner.Value;

        try
        {
            SyncVerifyRunner.TestRunner.Value = hooked.Runner;

            var hookedResult = SyncVerifyRunner.Verify("consumer-root", ["src/One.cs"]);
            Assert.True(hookedResult.Passed);
            Assert.Contains("hooked-ok", hookedResult.Output, StringComparison.Ordinal);
            Assert.Single(hooked.Calls);

            var explicitFake = new RecordingRunner { Respond = _ => (0, "explicit-ok", "") };
            var explicitResult = SyncVerifyRunner.Verify("consumer-root", ["src/One.cs"], runner: explicitFake.Runner);
            Assert.True(explicitResult.Passed);
            Assert.Contains("explicit-ok", explicitResult.Output, StringComparison.Ordinal);
            Assert.Single(explicitFake.Calls);
            Assert.Single(hooked.Calls);
        }
        finally
        {
            SyncVerifyRunner.TestRunner.Value = previous;
        }
    }

    /// <summary>Sync --verify exits 0 and prints the fuse output when the hooked fuse check passes over the generated C# files sync wrote.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncVerifyExitsZeroWhenFuseCheckPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        File.Delete(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Refusals", "LendingRefusalCodes.generated.cs"));

        var fake = new RecordingRunner { Respond = _ => (0, "fuse-check-ok", "") };
        var previous = SyncVerifyRunner.TestRunner.Value;

        try
        {
            SyncVerifyRunner.TestRunner.Value = fake.Runner;
            var result = TestCli.RunInProcess("sync", "--root", temp.Path, "--verify");

            Assert.Equal(0, result.Status);
            Assert.Contains("fuse-check-ok", result.Stdout, StringComparison.Ordinal);
            Assert.NotEmpty(fake.Calls);

            var checkedPaths = fake.Calls.SelectMany(call => call.Arguments.Skip(1).SkipLast(1)).ToArray();
            Assert.Contains(checkedPaths, path => path.EndsWith("LendingRefusalCodes.generated.cs", StringComparison.Ordinal));
            Assert.All(checkedPaths, path => Assert.EndsWith(".cs", path, StringComparison.OrdinalIgnoreCase));
            Assert.All(fake.Calls, call => Assert.Equal(temp.Path, call.WorkingDirectory));
        }
        finally
        {
            SyncVerifyRunner.TestRunner.Value = previous;
        }
    }

    /// <summary>Sync --verify exits 1 and prints the fuse failure when the hooked fuse check reports compiler errors over the files sync wrote.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncVerifyExitsOneWhenFuseCheckFails()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        File.Delete(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Refusals", "LendingRefusalCodes.generated.cs"));

        var fake = new RecordingRunner { Respond = _ => (1, "", "error CS9999: generated code does not compile") };
        var previous = SyncVerifyRunner.TestRunner.Value;

        try
        {
            SyncVerifyRunner.TestRunner.Value = fake.Runner;
            var result = TestCli.RunInProcess("sync", "--root", temp.Path, "--verify");

            Assert.Equal(1, result.Status);
            Assert.Contains("CS9999", result.Stderr, StringComparison.Ordinal);
            Assert.NotEmpty(fake.Calls);
        }
        finally
        {
            SyncVerifyRunner.TestRunner.Value = previous;
        }
    }

    /// <summary>Records the process invocations verification makes and answers with a scripted result.</summary>
    sealed class RecordingRunner
    {
        /// <summary>Gets the invocations made so far, in order, with the program, arguments, and working directory of each.</summary>
        public List<(string FileName, string[] Arguments, string WorkingDirectory)> Calls { get; } = [];

        /// <summary>Gets or sets the scripted answer for one invocation.</summary>
        public Func<IReadOnlyList<string>, (int ExitCode, string Stdout, string Stderr)> Respond { get; set; } =
            _ => (0, "", "");

        /// <summary>Gets the process runner delegate that records each invocation and answers through <see cref="Respond"/>.</summary>
        public SyncVerifyRunner.ProcessRunner Runner => (fileName, arguments, workingDirectory) =>
        {
            Calls.Add((fileName, arguments.ToArray(), workingDirectory));
            return Respond(arguments);
        };
    }
}
