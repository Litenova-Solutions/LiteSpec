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

    /// <summary>The self-check passes a generated file that carries the unified header, a nullable directive, a descriptive summary, a trace mark, and only a top-level type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SelfCheckPassesACompliantGeneratedFile()
    {
        var errors = SyncVerifyRunner.SelfCheckFile("src/LoanRow.generated.cs", GeneratedFile());

        Assert.Empty(errors);
    }

    /// <summary>The self-check reports the spaced header, the missing nullable directive, the nested type, the placeholder summary, and the missing trace mark, each under its stable code naming the file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SelfCheckReportsEveryViolationKind()
    {
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile("src/LoanRow.generated.cs", GeneratedFile(headerLine: "// <auto-generated />")),
            error => error.Contains(SyncVerifyRunner.SelfCheckMissingHeaderCode, StringComparison.Ordinal)
                && error.Contains("LoanRow.generated.cs", StringComparison.Ordinal));
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile("src/LoanRow.generated.cs", GeneratedFile(nullable: false)),
            error => error.Contains(SyncVerifyRunner.SelfCheckMissingNullableCode, StringComparison.Ordinal)
                && error.Contains("LoanRow.generated.cs", StringComparison.Ordinal));
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile(
                "src/LoanRow.generated.cs",
                GeneratedFile(declaration: "public sealed class LoanRow\n{\n    /// <summary>One inner part.</summary>\n    public sealed class InnerPart\n    {\n    }\n}\n")),
            error => error.Contains(SyncVerifyRunner.SelfCheckNestedTypeCode, StringComparison.Ordinal)
                && error.Contains("InnerPart", StringComparison.Ordinal));
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile("src/LoanRow.generated.cs", GeneratedFile(summary: "LoanRow.")),
            error => error.Contains(SyncVerifyRunner.SelfCheckPlaceholderSummaryCode, StringComparison.Ordinal)
                && error.Contains("LoanRow", StringComparison.Ordinal));
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile("src/LoanRow.generated.cs", GeneratedFile(traceLine: null)),
            error => error.Contains(SyncVerifyRunner.SelfCheckMissingTraceCode, StringComparison.Ordinal)
                && error.Contains("LoanRow.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>The self-check reports a placeholder summary on a property, a constructor, a method, and an enum member, each under the placeholder code naming the member.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SelfCheckReportsPlaceholderSummariesOnMembers()
    {
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile(
                "src/LoanRow.generated.cs",
                GeneratedFile(declaration: "public sealed class LoanRow\n{\n    /// <summary>LoanRow.</summary>\n    public int Fee { get; init; }\n}\n")),
            error => error.Contains(SyncVerifyRunner.SelfCheckPlaceholderSummaryCode, StringComparison.Ordinal)
                && error.Contains("Fee", StringComparison.Ordinal));
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile(
                "src/LoanRow.generated.cs",
                GeneratedFile(declaration: "public sealed class LoanRow\n{\n    /// <summary>LoanRow.</summary>\n    public LoanRow(int fee)\n    {\n        Fee = fee;\n    }\n\n    /// <summary>The fee.</summary>\n    public int Fee { get; init; }\n}\n")),
            error => error.Contains(SyncVerifyRunner.SelfCheckPlaceholderSummaryCode, StringComparison.Ordinal)
                && error.Contains("LoanRow", StringComparison.Ordinal));
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile(
                "src/LoanRow.generated.cs",
                GeneratedFile(declaration: "public sealed class LoanRow\n{\n    /// <summary>LoanRow.</summary>\n    public int Total() => Fee;\n\n    /// <summary>The fee.</summary>\n    public int Fee { get; init; }\n}\n")),
            error => error.Contains(SyncVerifyRunner.SelfCheckPlaceholderSummaryCode, StringComparison.Ordinal)
                && error.Contains("Total", StringComparison.Ordinal));
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile(
                "src/LoanKind.generated.cs",
                GeneratedFile(declaration: "public enum LoanKind\n{\n    /// <summary>LoanKind.</summary>\n    Active,\n}\n")),
            error => error.Contains(SyncVerifyRunner.SelfCheckPlaceholderSummaryCode, StringComparison.Ordinal)
                && error.Contains("Active", StringComparison.Ordinal));
    }

    /// <summary>The self-check reports a type that carries a trace mark but no summary element, under the placeholder code naming the type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SelfCheckReportsTypeWithNoSummary()
    {
        var content =
            "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n"
            + "// <auto-generated/>\n"
            + "#nullable enable\n"
            + "\nnamespace Library.Lending;\n\n"
            + "/// <implements>rule-table/lending.loan-kind#row</implements>\n"
            + "public sealed class LoanRow\n{\n}\n";

        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile("src/LoanRow.generated.cs", content),
            error => error.Contains(SyncVerifyRunner.SelfCheckPlaceholderSummaryCode, StringComparison.Ordinal)
                && error.Contains("LoanRow", StringComparison.Ordinal));
    }

    /// <summary>The self-check reports a delegate declared inside a type as a nested type, under the nested code naming the delegate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SelfCheckReportsNestedDelegate()
    {
        Assert.Contains(
            SyncVerifyRunner.SelfCheckFile(
                "src/LoanRow.generated.cs",
                GeneratedFile(declaration: "public sealed class LoanRow\n{\n    /// <summary>One handler of loan rows.</summary>\n    public delegate void Handler();\n}\n")),
            error => error.Contains(SyncVerifyRunner.SelfCheckNestedTypeCode, StringComparison.Ordinal)
                && error.Contains("Handler", StringComparison.Ordinal));
    }

    /// <summary>The self-check leaves hand-written C# files and generated files of other languages untouched.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SelfCheckIgnoresFilesOutsideRenderedGeneratedCSharp()
    {
        var handWritten = "public sealed class LoanRow\n{\n    public sealed class InnerPart\n    {\n    }\n}\n";

        Assert.Empty(SyncVerifyRunner.SelfCheckFile("src/LoanRow.cs", handWritten));
        Assert.Empty(SyncVerifyRunner.SelfCheckFile("src/loan-row.generated.ts", GeneratedFile(traceLine: null)));
    }

    /// <summary>The self-check over a whole plan reports every bad rendered file and skips the compliant ones.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SelfCheckFilesReportsEveryBadRenderedFile()
    {
        var errors = SyncVerifyRunner.SelfCheckFiles(
        [
            new SyncPlan.SyncedFile("src/Good.generated.cs", GeneratedFile()),
            new SyncPlan.SyncedFile("src/Bad.generated.cs", GeneratedFile(traceLine: null)),
            new SyncPlan.SyncedFile("src/notes.txt", "anything"),
        ]);

        var error = Assert.Single(errors);
        Assert.Contains(SyncVerifyRunner.SelfCheckMissingTraceCode, error, StringComparison.Ordinal);
        Assert.Contains("Bad.generated.cs", error, StringComparison.Ordinal);
    }

    /// <summary>Verification blocks on a self-check failure in a changed generated file on disk and never starts the fuse program.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyBlocksOnSelfCheckFailureWithoutRunningFuse()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-selfcheck-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            File.WriteAllText(Path.Combine(root, "LoanRow.generated.cs"), GeneratedFile(traceLine: null));
            var fake = new RecordingRunner { Respond = _ => (0, "", "") };

            var result = SyncVerifyRunner.Verify(root, ["LoanRow.generated.cs"], runner: fake.Runner);

            Assert.False(result.Passed);
            Assert.False(result.FuseUnavailable);
            Assert.Equal(0, result.ChunksRun);
            Assert.Contains(SyncVerifyRunner.SelfCheckMissingTraceCode, result.Error, StringComparison.Ordinal);
            Assert.Empty(fake.Calls);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Verification still runs the fuse program when the changed generated file on disk passes the self-check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void VerifyRunsFuseWhenTheOnDiskGeneratedFilePassesTheSelfCheck()
    {
        var root = Path.Combine(Path.GetTempPath(), "litespec-selfcheck-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            File.WriteAllText(Path.Combine(root, "LoanRow.generated.cs"), GeneratedFile());
            var fake = new RecordingRunner { Respond = _ => (0, "fuse-check-ok", "") };

            var result = SyncVerifyRunner.Verify(root, ["LoanRow.generated.cs"], runner: fake.Runner);

            Assert.True(result.Passed);
            Assert.Equal(1, result.ChunksRun);
            Assert.Single(fake.Calls);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Builds one rendered generated C# file text with the given header, nullable, summary, trace, and declaration parts.</summary>
    /// <param name="headerLine">The auto-generated header line.</param>
    /// <param name="nullable">Whether the nullable directive line stands.</param>
    /// <param name="summary">The type summary text.</param>
    /// <param name="traceLine">The trace mark line, or null for none.</param>
    /// <param name="declaration">The type declaration text.</param>
    /// <returns>The rendered file text.</returns>
    private static string GeneratedFile(
        string headerLine = "// <auto-generated/>",
        bool nullable = true,
        string summary = "One kept loan row.",
        string? traceLine = "/// <implements>rule-table/lending.loan-kind#row</implements>",
        string declaration = "public sealed class LoanRow\n{\n}\n") =>
        "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n"
        + headerLine + "\n"
        + (nullable ? "#nullable enable\n" : "")
        + "\nnamespace Library.Lending;\n\n"
        + $"/// <summary>{summary}</summary>\n"
        + (traceLine is null ? "" : traceLine + "\n")
        + declaration;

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
