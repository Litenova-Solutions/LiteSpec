using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync --audit</c>, <c>--diff-suppressed</c> and <c>--adopt</c> report and replace hand-written suppressor files without touching partial companions.</summary>
public sealed class SyncAuditAndAdoptTests
{
    /// <summary>The hand-written message file the fixture already carries for the borrow-copy command, suppressing its generated message.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The absolute path to the hand-written command file.</returns>
    static string HandCommand(string root) => Path.Combine(
        root, "apps", "api", "src", "Modules", "Library.Lending",
        "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.cs");

    /// <summary>The generated replacement path of the suppressed borrow-copy command message.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The absolute path to the generated command file.</returns>
    static string GeneratedCommand(string root) => Path.Combine(
        root, "apps", "api", "src", "Modules", "Library.Lending",
        "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.generated.cs");

    /// <summary>The consumer-relative hand-written borrow-copy command path the command prints.</summary>
    const string HandCommandRelative =
        "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Inputs/BorrowCopyCommand.cs";

    /// <summary>The consumer-relative generated borrow-copy command path the command prints.</summary>
    const string GeneratedCommandRelative =
        "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Inputs/BorrowCopyCommand.generated.cs";

    /// <summary>Appends the use-case-messages sync target, with no namespace when the test names none.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="withNamespace">Whether the target declares its namespace.</param>
    static void AppendMessagesTarget(string root, bool withNamespace = true) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n"
            + (withNamespace ? "  namespace: Library.{Module}\n" : "")
            + "\n");

    /// <summary><c>--audit</c> in text form reports the suppressed message against its suppressor and the generated result, and writes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditTextReportsSuppressedMessageAndGeneratedResult()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--audit",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        Assert.Contains("use-case-messages lending use-case/lending.borrow-copy suppressed " + GeneratedCommandRelative, result.Stdout);
        Assert.Contains("suppressor=" + HandCommandRelative, result.Stdout);
        Assert.Contains("trigger=file-name", result.Stdout);
        Assert.Contains("generated apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs", result.Stdout);
        Assert.Contains("audit:", result.Stdout);
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "audit writes nothing");
        Assert.Contains("Guid CopyId", File.ReadAllText(HandCommand(temp.Path)));
    }

    /// <summary><c>--audit --format json</c> reports the same entries as JSON with the suppressor path and trigger, and writes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditJsonReportsSuppressedEntry()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--audit", "--format", "json",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        var document = JsonNode.Parse(result.Stdout)!.AsObject();
        var entries = document["entries"]!.AsArray();
        var suppressed = entries
            .Select(entry => entry!.AsObject())
            .Single(entry => entry["status"]!.GetValue<string>() == "suppressed");
        Assert.Equal(GeneratedCommandRelative, suppressed["targetPath"]!.GetValue<string>());
        Assert.Equal(HandCommandRelative, suppressed["suppressorPath"]!.GetValue<string>());
        Assert.Equal("file-name", suppressed["trigger"]!.GetValue<string>());
        Assert.Equal("use-case/lending.borrow-copy", suppressed["recordId"]!.GetValue<string>());
        Assert.True(document["summary"]!.AsObject()["suppressed"]!.GetValue<int>() >= 1);
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "audit writes nothing");
    }

    /// <summary><c>--audit</c> for a kind with no configured target reports one unconfigured entry and still exits 0.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditReportsUnconfiguredKind()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run("sync", "--root", temp.Path, "--audit", "--kind", "refusal-codes", "--module", "lending");

        Assert.Equal(0, result.Status);
        Assert.Contains("unconfigured", result.Stdout);
        Assert.Contains("refusal-codes", result.Stdout);
    }

    /// <summary><c>--diff-suppressed</c> prints a unified diff from the hand-written suppressor to the generated replacement and writes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DiffSuppressedPrintsUnifiedDiffAndWritesNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--diff-suppressed",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        Assert.Contains($"diff --git a/{HandCommandRelative} b/{GeneratedCommandRelative}", result.Stdout);
        Assert.Contains($"--- a/{HandCommandRelative}", result.Stdout);
        Assert.Contains($"+++ b/{GeneratedCommandRelative}", result.Stdout);
        Assert.Contains("@@ -", result.Stdout);
        Assert.Contains("-public sealed record BorrowCopyCommand(Guid CopyId, Guid ReaderId);", result.Stdout);
        Assert.Contains("+    CopyId CopyId,", result.Stdout);
        Assert.True(File.Exists(HandCommand(temp.Path)), "diff writes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "diff writes nothing");
    }

    /// <summary><c>--diff-suppressed</c> for a kind nothing suppresses prints that no suppressed file stands in scope.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DiffSuppressedReportsScopeWithoutSuppressors()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--diff-suppressed", "--kind", "refusal-codes", "--module", "lending");

        Assert.Equal(0, result.Status);
        Assert.Contains("No suppressed files in scope.", result.Stdout);
    }

    /// <summary><c>--adopt --dry-run</c> prints the exact files adoption would delete and write and changes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptDryRunListsFilesAndChangesNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt", "--dry-run",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        Assert.Contains($"would delete: {HandCommandRelative}", result.Stdout);
        Assert.Contains($"would write: {GeneratedCommandRelative}", result.Stdout);
        Assert.True(File.Exists(HandCommand(temp.Path)), "dry run deletes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "dry run writes nothing");
    }

    /// <summary><c>--adopt</c> deletes the verified suppressor, writes its generated replacement, and preserves a partial companion beside it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptReplacesSuppressorAndPreservesCompanion()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        var companion = Path.Combine(
            Path.GetDirectoryName(HandCommand(temp.Path))!, "BorrowCopyCommand.Note.cs");
        const string companionText =
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\n"
            + "partial record BorrowCopyCommand\n{\n    /// <summary>The note a reader adds when borrowing.</summary>\n    public string? Note { get; init; }\n}\n";
        File.WriteAllText(companion, companionText);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        Assert.Contains($"deleted: {HandCommandRelative}", result.Stdout);
        Assert.Contains($"written: {GeneratedCommandRelative}", result.Stdout);
        Assert.False(File.Exists(HandCommand(temp.Path)), "suppressor deleted");
        var generated = File.ReadAllText(GeneratedCommand(temp.Path));
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", generated);
        Assert.Contains("CopyId CopyId", generated);
        Assert.Contains("<implements>use-case/lending.borrow-copy#inputs</implements>", generated);
        Assert.Equal(companionText, File.ReadAllText(companion));
    }

    /// <summary><c>--adopt</c> without a module adopts repo-wide across every configured target module.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptWithoutModuleAdoptsRepoWide()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run("sync", "--root", temp.Path, "--adopt", "--kind", "use-case-messages");

        Assert.Equal(0, result.Status);
        Assert.Contains($"deleted: {HandCommandRelative}", result.Stdout);
        Assert.Contains($"written: {GeneratedCommandRelative}", result.Stdout);
        Assert.False(File.Exists(HandCommand(temp.Path)), "repo-wide adopt deletes suppressor");
        Assert.True(File.Exists(GeneratedCommand(temp.Path)), "repo-wide adopt writes generated file");
    }

    /// <summary><c>--adopt</c> of a kind with no configured target refuses and deletes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptUnconfiguredKindRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt", "--kind", "refusal-codes", "--module", "lending");

        Assert.Equal(1, result.Status);
        Assert.Contains("sync target of kind 'refusal-codes' is configured", result.Stderr);
        Assert.True(File.Exists(HandCommand(temp.Path)), "refusal deletes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "refusal writes nothing");
    }

    /// <summary>A target slice that cannot render is shape-refused in the audit, and adoption refuses it without deleting the suppressor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ShapeRefusedSliceIsAuditedAndAdoptRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path, withNamespace: false);

        var audit = TestCli.Run(
            "sync", "--root", temp.Path, "--audit",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");
        Assert.Equal(0, audit.Status);
        Assert.Contains("shape-refused", audit.Stdout);

        var adopt = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");
        Assert.Equal(1, adopt.Status);
        Assert.Contains("Refusing to adopt", adopt.Stderr);
        Assert.True(File.Exists(HandCommand(temp.Path)), "refusal deletes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "refusal writes nothing");
    }

    /// <summary>Invalid scoped-mode options are usage errors: an unknown format, a dry run without adopt, and a combined mode.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScopedModeOptionsAreValidated()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var format = TestCli.Run("sync", "--root", temp.Path, "--audit", "--format", "bogus");
        Assert.Equal(2, format.Status);
        Assert.Contains("Unknown format 'bogus'", format.Stderr);

        var dryRun = TestCli.Run("sync", "--root", temp.Path, "--audit", "--dry-run");
        Assert.Equal(2, dryRun.Status);
        Assert.Contains("--dry-run only applies with --adopt.", dryRun.Stderr);

        var combined = TestCli.Run(
            "sync", "--root", temp.Path, "--audit", "--adopt", "--kind", "use-case-messages", "--module", "lending");
        Assert.Equal(2, combined.Status);
        Assert.Contains("cannot be combined", combined.Stderr);

        var diffScope = TestCli.Run("sync", "--root", temp.Path, "--diff-suppressed", "--kind", "use-case-messages");
        Assert.Equal(2, diffScope.Status);
        Assert.Contains("--diff-suppressed needs --kind and --module.", diffScope.Stderr);

        Assert.True(File.Exists(HandCommand(temp.Path)), "usage errors change nothing");
    }

    /// <summary>The unified diff of two texts carries one replacement hunk, and equal texts diff to an empty string.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnifiedDiffShowsReplacementHunk()
    {
        var diff = SyncAudit.UnifiedDiff("one\ntwo\nthree\n", "one\nchanged\nthree\n", "a/file.cs", "b/file.generated.cs");

        Assert.Contains("--- a/file.cs\n", diff);
        Assert.Contains("+++ b/file.generated.cs\n", diff);
        Assert.Contains("@@ -1,3 +1,3 @@\n", diff);
        Assert.Contains("-two\n", diff);
        Assert.Contains("+changed\n", diff);
        Assert.Equal("", SyncAudit.UnifiedDiff("same\n", "same\n", "a/file.cs", "b/file.cs"));
    }

    /// <summary>A file that merely references a generated type name without declaring it is never flagged as a suppressor or deleted by adoption.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptDoesNotFlagFileThatMerelyReferencesGeneratedType()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        File.Delete(HandCommand(temp.Path));

        var handlerPath = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyHandlerReference.cs");
        const string handlerSource = """
            namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;

            internal sealed class BorrowCopyHandlerReference
            {
                public static string Describe(Inputs.BorrowCopyCommand command) => command.ToString();
            }
            """;
        File.WriteAllText(handlerPath, handlerSource);

        var audit = TestCli.Run(
            "sync", "--root", temp.Path, "--audit",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");
        Assert.Equal(0, audit.Status);
        Assert.DoesNotContain("BorrowCopyHandlerReference.cs", audit.Stdout);

        var adopt = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");
        Assert.Equal(0, adopt.Status);
        Assert.True(File.Exists(handlerPath), "referencing file must never be deleted");
        Assert.Equal(handlerSource, File.ReadAllText(handlerPath));
    }

    /// <summary><c>--adopt --kind domain-exceptions</c> deletes hand-written domain exception suppressors and writes their <c>.generated.cs</c> replacements, without touching referencing files.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptDomainExceptionsDeletesSuppressorsAndWritesGeneratedFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "\nsync:\n- kind: domain-exceptions\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n\n");

        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var suppressor = Path.Combine(moduleFolder, "Domain", "Loans", "Exceptions", "LoanCopyNotAvailableDomainException.cs");
        var generated = Path.Combine(moduleFolder, "Domain", "Loans", "Exceptions", "LoanCopyNotAvailableDomainException.generated.cs");
        Assert.True(File.Exists(suppressor), "fixture ships hand-written suppressor");

        var referencingHandler = Path.Combine(moduleFolder, "Application", "UseCases", "Loans", "BorrowCopy", "ThrowsCopyUnavailable.cs");
        const string handlerCode = """
            using Library.Lending.Domain.Loans.Exceptions;

            namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;

            internal static class ThrowsCopyUnavailable
            {
                public static Exception Create() => new LoanCopyNotAvailableDomainException();
            }
            """;
        File.WriteAllText(referencingHandler, handlerCode);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt",
            "--kind", "domain-exceptions", "--module", "lending");

        Assert.Equal(0, result.Status);
        Assert.False(File.Exists(suppressor), "suppressor must be deleted");
        Assert.True(File.Exists(generated), $"generated replacement must be written; stdout={result.Stdout}; stderr={result.Stderr}");
        Assert.Contains("internal sealed partial class LoanCopyNotAvailableDomainException : DomainException", File.ReadAllText(generated));
        Assert.Contains("written: apps/api/src/Modules/Library.Lending/Domain/Loans/Exceptions/LoanCopyNotAvailableDomainException.generated.cs", result.Stdout);
        Assert.True(File.Exists(referencingHandler), "referencing file must survive adoption");
        Assert.Equal(handlerCode, File.ReadAllText(referencingHandler));
    }

    /// <summary>Filtering a multi-module sync plan with <c>FilterModule</c> skips non-<c>{Module}</c> targets and matches the unfiltered output of the filtered module verbatim.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FilterModuleMatchesUnfilteredOutputForTargetModuleAndSkipsNonModuleTargets()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """

            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: permissions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: domain-events
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: domain-exceptions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: typed-ids
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: aggregate-states
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: pipeline-definitions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: webapi-transport
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: module-wiring
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: telemetry-wiring
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: closed-sets
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: cast
              stack: dotnet
              path: apps/api/src/Library.Kernel
              namespace: Library.Kernel
            - kind: svelte-use-case-hooks
              stack: svelte
              path: apps/web/src/lib/generated/hooks
            """);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var unfiltered = SyncPlan.Build(model);
        Assert.Empty(unfiltered.Errors);

        foreach (var module in new[] { "lending", "catalog" })
        {
            var pascal = SyncNaming.ModulePascal(module);
            var marker = Path.DirectorySeparatorChar + $"Library.{pascal}" + Path.DirectorySeparatorChar;
            var expected = unfiltered.Files
                .Where(file => file.AbsolutePath.Contains(marker, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(file => file.AbsolutePath, file => file.Content, StringComparer.Ordinal);

            var filtered = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterModule: module));
            Assert.Empty(filtered.Errors);
            Assert.Equal(expected.Keys.OrderBy(p => p, StringComparer.Ordinal), filtered.Files.Select(f => f.AbsolutePath).OrderBy(p => p, StringComparer.Ordinal));

            foreach (var file in filtered.Files)
            {
                Assert.Equal(expected[file.AbsolutePath], file.Content);
            }

            Assert.DoesNotContain(filtered.Files, file => file.AbsolutePath.Contains("CastData.cs", StringComparison.Ordinal));
            Assert.DoesNotContain(filtered.Files, file => file.AbsolutePath.Contains("hooks", StringComparison.Ordinal));

            var audit = SyncAudit.Build(model, new SyncPlan.SyncBuildOptions(FilterModule: module));
            Assert.DoesNotContain(audit.Entries, entry => entry.Kind is "cast" or "svelte-use-case-hooks");
        }
    }
}
