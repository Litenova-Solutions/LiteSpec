using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the internal sync audit and adoption build reports and replaces hand-written suppressor files without touching partial companions, and that the removed scoped sync options are usage errors.</summary>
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

    /// <summary>Restores the hand-written borrow-copy command suppressor and removes its generated counterpart the fixture now ships.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void RestoreHandWrittenBorrowCopyMessage(string root)
    {
        File.WriteAllText(
            HandCommand(root),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\npublic sealed record BorrowCopyCommand(Guid CopyId, Guid ReaderId);\n");
        File.Delete(GeneratedCommand(root));
    }

    /// <summary>Appends the use-case-messages sync target, with no namespace when the test names none.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="withNamespace">Whether the target declares its namespace.</param>
    static void AppendMessagesTarget(string root, bool withNamespace = true) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n"
            + (withNamespace ? "  namespace: Library.{Module}\n" : "")
            + "\n");

    /// <summary>The audit build reports the suppressed message against its suppressor and the generated result, and writes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditBuildReportsSuppressedMessageAndGeneratedResult()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var report = SyncAudit.Build(
            model,
            new SyncPlan.SyncBuildOptions(
                FilterKind: "use-case-messages",
                FilterModule: "lending",
                FilterRecord: "use-case/lending.borrow-copy"));

        var suppressed = Assert.Single(
            report.Entries,
            entry => entry.Status == "suppressed" && entry.TargetPath == GeneratedCommandRelative);
        Assert.Equal("use-case-messages", suppressed.Kind);
        Assert.Equal("use-case/lending.borrow-copy", suppressed.RecordId);
        Assert.Equal(HandCommandRelative, suppressed.SuppressorPath);
        Assert.Equal("file-name", suppressed.Trigger);
        Assert.Contains(
            report.Entries,
            entry => entry.Status == "generated"
                && entry.TargetPath == "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "audit writes nothing");
        Assert.Contains("Guid CopyId", File.ReadAllText(HandCommand(temp.Path)));
    }

    /// <summary>The audit build for a kind with no derived target reports one unconfigured entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditBuildReportsUnconfiguredKind()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var report = SyncAudit.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "no-such-kind", FilterModule: "lending"));

        var unconfigured = Assert.Single(report.Entries, entry => entry.Status == "unconfigured");
        Assert.Equal("no-such-kind", unconfigured.Kind);
        Assert.Contains("No sync target of kind 'no-such-kind' is configured.", unconfigured.Reason);
    }

    /// <summary>The unified diff from the hand-written suppressor to its generated replacement carries the replacement hunk, and building it writes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SuppressedDiffShowsReplacementHunkAndWritesNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var report = SyncAudit.Build(
            model,
            new SyncPlan.SyncBuildOptions(
                FilterKind: "use-case-messages",
                FilterModule: "lending",
                FilterRecord: "use-case/lending.borrow-copy"));
        var pair = Assert.Single(
            report.Suppressed,
            candidate => candidate.GeneratedPath.EndsWith(GeneratedCommandRelative.Replace('/', Path.DirectorySeparatorChar), StringComparison.Ordinal));
        Assert.Equal(HandCommand(temp.Path), pair.SuppressorPath);

        var handText = File.ReadAllText(pair.SuppressorPath);
        var diff = SyncAudit.UnifiedDiff(handText, pair.GeneratedContent, HandCommandRelative, GeneratedCommandRelative);

        Assert.Contains($"--- {HandCommandRelative}\n", diff);
        Assert.Contains($"+++ {GeneratedCommandRelative}\n", diff);
        Assert.Contains("@@ -", diff);
        Assert.Contains("-public sealed record BorrowCopyCommand(Guid CopyId, Guid ReaderId);", diff);
        Assert.Contains("+    public CopyId CopyId { get; init; }", diff);
        Assert.True(File.Exists(HandCommand(temp.Path)), "diff writes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "diff writes nothing");
    }

    /// <summary>The audit build for a kind nothing suppresses verifies no suppressed pair in that scope.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditBuildReportsScopeWithoutSuppressors()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var report = SyncAudit.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "refusal-codes", FilterModule: "lending"));

        Assert.DoesNotContain(report.Suppressed, pair => pair.Kind == "refusal-codes");
        Assert.Contains(
            report.Entries,
            entry => entry.Status == "generated"
                && entry.TargetPath == "apps/api/src/Modules/Library.Lending/Application/Refusals/LendingRefusalCodes.generated.cs");
    }

    /// <summary>A dry-run adoption lists the exact files it would delete and write and changes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptDryRunListsFilesAndChangesNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var result = SyncAudit.Adopt(
            model,
            new SyncPlan.SyncBuildOptions(
                FilterKind: "use-case-messages",
                FilterModule: "lending",
                FilterRecord: "use-case/lending.borrow-copy"),
            dryRun: true);

        Assert.Empty(result.Refusals);
        Assert.Contains(HandCommandRelative, result.Deleted);
        Assert.Contains(GeneratedCommandRelative, result.Written);
        Assert.True(File.Exists(HandCommand(temp.Path)), "dry run deletes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "dry run writes nothing");
    }

    /// <summary>Adoption deletes the verified suppressor, writes its generated replacement, and preserves a partial companion beside it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptReplacesSuppressorAndPreservesCompanion()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        var companion = Path.Combine(
            Path.GetDirectoryName(HandCommand(temp.Path))!, "BorrowCopyCommand.Note.cs");
        const string companionText =
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\n"
            + "partial record BorrowCopyCommand\n{\n    /// <summary>The note a reader adds when borrowing.</summary>\n    public string? Note { get; init; }\n}\n";
        File.WriteAllText(companion, companionText);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var result = SyncAudit.Adopt(
            model,
            new SyncPlan.SyncBuildOptions(
                FilterKind: "use-case-messages",
                FilterModule: "lending",
                FilterRecord: "use-case/lending.borrow-copy"),
            dryRun: false);

        Assert.Empty(result.Refusals);
        Assert.Contains(HandCommandRelative, result.Deleted);
        Assert.Contains(GeneratedCommandRelative, result.Written);
        Assert.False(File.Exists(HandCommand(temp.Path)), "suppressor deleted");
        var generated = File.ReadAllText(GeneratedCommand(temp.Path));
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", generated);
        Assert.Contains("CopyId CopyId", generated);
        Assert.Contains("<implements>use-case/lending.borrow-copy#inputs</implements>", generated);
        Assert.Equal(companionText, File.ReadAllText(companion));
    }

    /// <summary>Adoption without a module filter adopts repo-wide across every derived target module.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptWithoutModuleAdoptsRepoWide()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var result = SyncAudit.Adopt(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages"),
            dryRun: false);

        Assert.Empty(result.Refusals);
        Assert.Contains(HandCommandRelative, result.Deleted);
        Assert.Contains(GeneratedCommandRelative, result.Written);
        Assert.False(File.Exists(HandCommand(temp.Path)), "repo-wide adopt deletes suppressor");
        Assert.True(File.Exists(GeneratedCommand(temp.Path)), "repo-wide adopt writes generated file");
    }

    /// <summary>Adoption of a kind with no derived target refuses and deletes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AdoptUnconfiguredKindRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var result = SyncAudit.Adopt(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "no-such-kind", FilterModule: "lending"),
            dryRun: false);

        Assert.Contains(result.Refusals, refusal => refusal.Contains("No sync target of kind 'no-such-kind' is configured.", StringComparison.Ordinal));
        Assert.True(File.Exists(HandCommand(temp.Path)), "refusal deletes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "refusal writes nothing");
    }

    /// <summary>A target slice that cannot render is shape-refused in the audit build, and adoption refuses it without deleting the suppressor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ShapeRefusedSliceIsAuditedAndAdoptRefuses()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        var projectPath = Path.Combine(temp.Path, ".litespec", "project.yaml");
        var projectYaml = File.ReadAllText(projectPath)
            .Replace("- dotnet\n", "- dotnet\n- svelte\n", StringComparison.Ordinal)
            .Replace(
                "frontends: []",
                """
                frontends:
                - name: web
                  path: apps/web
                  platform: svelte
                """,
                StringComparison.Ordinal);
        File.WriteAllText(projectPath, projectYaml);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var options = new SyncPlan.SyncBuildOptions(FilterKind: "screen-data-slices");

        var report = SyncAudit.Build(model, options);

        var refused = Assert.Single(report.Entries, entry => entry.Status == "shape-refused");
        Assert.Equal("screen-data-slices", refused.Kind);

        var result = SyncAudit.Adopt(model, options, dryRun: false);

        Assert.Contains(result.Refusals, refusal => refusal.Contains("Refusing to adopt", StringComparison.Ordinal));
        Assert.True(File.Exists(HandCommand(temp.Path)), "refusal deletes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "refusal writes nothing");
    }

    /// <summary>The removed scoped sync options are usage errors naming the unknown option, and combining --clients with --check remains a usage error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RemovedSyncOptionsAreUsageErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);

        foreach (var (option, value) in new[]
        {
            ("--audit", (string?)null),
            ("--diff-suppressed", (string?)null),
            ("--adopt", (string?)null),
            ("--dry-run", (string?)null),
            ("--record", "use-case/lending.borrow-copy"),
            ("--format", "json"),
        })
        {
            var args = new List<string> { "sync", "--root", temp.Path, option };
            if (value is not null)
            {
                args.Add(value);
            }

            var result = TestCli.Run(args);

            Assert.Equal(2, result.Status);
            Assert.Contains($"Unknown option '{option}'.", result.Stderr);
        }

        var combined = TestCli.Run("sync", "--root", temp.Path, "--check", "--clients");
        Assert.Equal(2, combined.Status);
        Assert.Contains("--clients cannot be combined with --check", combined.Stderr);

        Assert.True(File.Exists(HandCommand(temp.Path)), "usage errors change nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "usage errors change nothing");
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
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var options = new SyncPlan.SyncBuildOptions(
            FilterKind: "use-case-messages",
            FilterModule: "lending",
            FilterRecord: "use-case/lending.borrow-copy");

        var report = SyncAudit.Build(model, options);

        Assert.DoesNotContain(report.Suppressed, pair => pair.SuppressorPath == handlerPath);
        Assert.DoesNotContain(
            report.Entries,
            entry => entry.SuppressorPath is not null
                && entry.SuppressorPath.EndsWith("BorrowCopyHandlerReference.cs", StringComparison.Ordinal));

        var result = SyncAudit.Adopt(model, options, dryRun: false);

        Assert.Empty(result.Refusals);
        Assert.True(File.Exists(handlerPath), "referencing file must never be deleted");
        Assert.Equal(handlerSource, File.ReadAllText(handlerPath));
    }

    /// <summary>The domain-exceptions audit reports the generated shell as generated beside the hand-written exception file, and adoption in that scope deletes and writes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DomainExceptionsAuditReportsGeneratedShellAndAdoptionLeavesHandWrittenFiles()
    {
        using var temp = ModelFixture.Prepare("small");

        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var suppressor = Path.Combine(moduleFolder, "Domain", "Loans", "Exceptions", "LoanCopyNotAvailableDomainException.cs");
        var generated = Path.Combine(moduleFolder, "Domain", "Loans", "Exceptions", "LoanCopyNotAvailableDomainException.generated.cs");
        File.WriteAllText(
            suppressor,
            """
            namespace Library.Lending.Domain.Loans.Exceptions;

            /// <summary>The copy is not available.</summary>
            /// <implements>rule/loan.has-one-borrower</implements>
            public sealed class LoanCopyNotAvailableDomainException()
                : DomainException("The copy is not available.")
            {
                /// <summary>The stable failure code.</summary>
                public override string Code => "lending.copy-not-available";
            }
            """);
        Assert.True(File.Exists(suppressor), "hand-written exception file stands beside the generated shell");
        File.Delete(generated);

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
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var options = new SyncPlan.SyncBuildOptions(FilterKind: "domain-exceptions", FilterModule: "lending");

        var report = SyncAudit.Build(model, options);

        Assert.Contains(
            report.Entries,
            entry => entry.Status == "generated"
                && entry.TargetPath == "apps/api/src/Modules/Library.Lending/Domain/Loans/Exceptions/LoanCopyNotAvailableDomainException.generated.cs");
        Assert.DoesNotContain(report.Suppressed, pair => pair.GeneratedPath == generated);
        var shell = Assert.Single(report.Plan.Files, file => file.AbsolutePath == generated);
        Assert.Contains("internal sealed class LoanCopyNotAvailableDomainException : DomainException", shell.Content);

        var result = SyncAudit.Adopt(model, options, dryRun: false);

        Assert.Empty(result.Refusals);
        Assert.Empty(result.Deleted);
        Assert.Empty(result.Written);
        Assert.True(File.Exists(suppressor), "hand-written exception file must survive adoption");
        Assert.False(File.Exists(generated), "adoption writes nothing in this scope");
        Assert.True(File.Exists(referencingHandler), "referencing file must survive adoption");
        Assert.Equal(handlerCode, File.ReadAllText(referencingHandler));
    }

    /// <summary>Filtering a multi-module sync plan with <c>FilterModule</c> skips non-<c>{Module}</c> targets and matches the unfiltered output of the filtered module verbatim.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void FilterModuleMatchesUnfilteredOutputForTargetModuleAndSkipsNonModuleTargets()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var unfiltered = SyncPlan.Build(model);
        Assert.True(unfiltered.Errors.Count == 0, string.Join(" | ", unfiltered.Errors));

        foreach (var module in new[] { "lending", "catalog" })
        {
            var pascal = SyncNaming.ModulePascal(module);
            var expected = unfiltered.Files
                .Where(file => file.AbsolutePath.Contains(pascal, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(file => file.AbsolutePath, file => file.Content, StringComparer.Ordinal);

            var filtered = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterModule: module));
            Assert.True(filtered.Errors.Count == 0, string.Join(" | ", filtered.Errors));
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
    /// <summary>A non-partial hand-written message that suppresses its generated message reports sync-suppressed at blocking level S and no unauthorized partial finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NonPartialSuppressorReportsSyncSuppressed()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        AppendMessagesTarget(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "sync-suppressed"
                && candidate.Message.Contains("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("BorrowCopyCommand.cs", finding.Message);
        Assert.DoesNotContain(findings, candidate => candidate.Code == "generated-partial-unauthorized"
            && candidate.Message.Contains("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written message beside its generated message reports generated-partial-unauthorized at blocking level S and no sync-suppressed finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialMessageCompanionReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        File.WriteAllText(
            HandCommand(temp.Path),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\npublic sealed partial record BorrowCopyCommand;\n");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("BorrowCopyCommand.cs", finding.Message);
        Assert.Contains("BorrowCopyCommand.generated.cs", finding.Message);
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written reaction handler beside its generated handler reports generated-partial-unauthorized and no sync-suppressed finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialReactionHandlerReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionTarget(temp.Path);
        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        File.WriteAllText(
            Path.Combine(handlerDir, "NoteBorrowOnLoanBorrowedEventHandler.cs"),
            "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed partial class NoteBorrowOnLoanBorrowedEventHandler { }\n");
        var model = ReactionSyncModel(temp.Path);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("NoteBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("NoteBorrowOnLoanBorrowedEventHandler.cs", finding.Message);
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("NoteBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written validator in the sanctioned cross-field validation slot beside its generated validator reports no sync-suppressed or unauthorized finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialValidatorCompanionInSanctionedSlotReportsNoFinding()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: typed-ids
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(model);
        var generatedValidator = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandValidator.generated.cs", StringComparison.Ordinal));
        Assert.Contains("partial void ValidateCrossFieldRules(", generatedValidator.Content);

        var validatorDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "BorrowCopy");
        File.WriteAllText(
            Path.Combine(validatorDir, "BorrowCopyCommandValidator.cs"),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;\ninternal sealed partial class BorrowCopyCommandValidator { }\n");

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(findings, candidate => candidate.Code == "generated-partial-unauthorized"
            && candidate.Message.Contains("BorrowCopyCommandValidator", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("BorrowCopyCommandValidator", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written aggregate root in the sanctioned behavior slot beside its generated root declaring <c>partial void</c> body hooks reports no sync-suppressed or unauthorized finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialAggregateRootCompanionInSanctionedSlotReportsNoFinding()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTarget(temp.Path, "aggregate-transition-guards");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(model);
        var generated = Assert.Single(plan.Files, file => Path.GetFileName(file.AbsolutePath) == "Loan.generated.cs");
        Assert.Contains("partial void BorrowCopyBody(", generated.Content);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(findings, candidate => candidate.Code == "generated-partial-unauthorized"
            && candidate.Message.Contains("Loan.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("Loan.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written aggregate root beside a generated root that declares no <c>partial void</c> body hook reports generated-partial-unauthorized at blocking level S.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialAggregateRootCompanionWithoutBodyHookReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTarget(temp.Path, "aggregate-transition-guards");
        var aggregatePath = Path.Combine(
            temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");
        var aggregateText = File.ReadAllText(aggregatePath);
        var transitionsAt = aggregateText.IndexOf("\ntransitions:", StringComparison.Ordinal);
        Assert.True(transitionsAt >= 0, "fixture aggregate declares transitions");
        File.WriteAllText(aggregatePath, aggregateText[..transitionsAt] + "\n");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(model);
        var generated = Assert.Single(plan.Files, file => Path.GetFileName(file.AbsolutePath) == "Loan.generated.cs");
        Assert.DoesNotContain("partial void", generated.Content);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("Loan.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("Loan.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written custom handler in the sanctioned slot under <c>customHandler: true</c> generates no conflicting handler file and reports no sync-suppressed or unauthorized finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialCustomHandlerCompanionInSanctionedSlotReportsNoFinding()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTarget(temp.Path, "command-handlers");
        var extendYaml = Path.Combine(
            temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml");
        PatchFirst(extendYaml, "kind: command\n", "kind: command\ncustomHandler: true\nwrites:\n- aggregate/lending.loan\n");
        PatchFirst(
            extendYaml,
            "inputs:\n",
            "outputs:\n- name: loanId\n  meaning: The extended loan.\n  type: id\n  identifies: aggregate/lending.loan\n  required: true\n- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\ninputs:\n");
        var handlerDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "ExtendLoan");
        File.WriteAllText(
            Path.Combine(handlerDir, "ExtendLoanCommandHandler.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed partial class ExtendLoanCommandHandler
            {
                partial Task<ExtendLoanCommandResult> ExecuteAsync(ExtendLoanCommand command, CancellationToken cancellationToken) =>
                    Task.FromResult(new ExtendLoanCommandResult(command.LoanId, command.Days));
            }
            """);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(model);
        Assert.DoesNotContain(plan.Files, file => Path.GetFileName(file.AbsolutePath) == "ExtendLoanCommandHandler.generated.cs");

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(findings, candidate => candidate.Code == "generated-partial-unauthorized"
            && candidate.Message.Contains("ExtendLoanCommandHandler", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("ExtendLoanCommandHandler", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written handler companion without <c>customHandler: true</c> beside its generated handler, which declares no <c>ExecuteAsync</c> hook, reports generated-partial-unauthorized at blocking level S.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialCustomHandlerCompanionWithoutOptInReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTarget(temp.Path, "command-handlers");
        var extendYaml = Path.Combine(
            temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml");
        PatchFirst(extendYaml, "kind: command\n", "kind: command\nwrites:\n- aggregate/lending.loan\n");
        PatchFirst(
            extendYaml,
            "inputs:\n",
            "outputs:\n- name: loanId\n  meaning: The extended loan.\n  type: id\n  identifies: aggregate/lending.loan\n  required: true\n- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\ninputs:\n");
        var handlerDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "ExtendLoan");
        File.WriteAllText(
            Path.Combine(handlerDir, "ExtendLoanCommandHandler.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed partial class ExtendLoanCommandHandler
            {
                partial Task<ExtendLoanCommandResult> ExecuteAsync(ExtendLoanCommand command, CancellationToken cancellationToken) =>
                    Task.FromResult(new ExtendLoanCommandResult(command.LoanId, command.Days));
            }
            """);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var bypass = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true, DotnetOnly: true, SkipDeletions: true));
        var generated = Assert.Single(bypass.Files, file => Path.GetFileName(file.AbsolutePath) == "ExtendLoanCommandHandler.generated.cs");
        Assert.DoesNotContain("partial Task", generated.Content);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("ExtendLoanCommandHandler.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("ExtendLoanCommandHandler.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written module file at the module root beside its generated entry declaring <c>partial void ConfigureCustomAdapters</c> reports no sync-suppressed or unauthorized finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialModuleCompanionAtModuleRootReportsNoFinding()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTarget(temp.Path, "module-wiring");
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        File.WriteAllText(
            Path.Combine(moduleFolder, "LendingModule.cs"),
            """
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;

            namespace Library.Lending;

            public partial class LendingModule
            {
                partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration)
                {
                }
            }
            """);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(model);
        var generated = Assert.Single(plan.Files, file => Path.GetFileName(file.AbsolutePath) == "LendingModule.generated.cs");
        Assert.Contains("partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration);", generated.Content);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(findings, candidate => candidate.Code == "generated-partial-unauthorized"
            && candidate.Message.Contains("LendingModule.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("LendingModule.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written module file inside the <c>Generated</c> folder instead of the module root reports generated-partial-unauthorized at blocking level S.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialModuleCompanionInsideGeneratedReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTarget(temp.Path, "module-wiring");
        var moduleFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        var handModule = Path.Combine(moduleFolder, "LendingModule.cs");
        if (File.Exists(handModule))
        {
            File.Delete(handModule);
        }
        var generatedDir = Path.Combine(moduleFolder, "Generated");
        Directory.CreateDirectory(generatedDir);
        File.WriteAllText(
            Path.Combine(generatedDir, "LendingModule.cs"),
            "namespace Library.Lending;\npublic partial class LendingModule { }\n");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(model);
        var generated = Assert.Single(plan.Files, file => Path.GetFileName(file.AbsolutePath) == "LendingModule.generated.cs");
        Assert.Contains("partial void ConfigureCustomAdapters(IServiceCollection services, IConfiguration configuration);", generated.Content);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("LendingModule.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("LendingModule.cs", finding.Message);
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("LendingModule.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A partial hand-written companion in a subfolder of the generated folder reports generated-partial-unauthorized at blocking level S and no sync-suppressed finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialCompanionInSubfolderReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        var notesDir = Path.Combine(Path.GetDirectoryName(HandCommand(temp.Path))!, "Notes");
        Directory.CreateDirectory(notesDir);
        File.WriteAllText(
            Path.Combine(notesDir, "BorrowCopyCommand.cs"),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\npublic sealed partial record BorrowCopyCommand;\n");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("BorrowCopyCommand.cs", finding.Message);
        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed"
            && candidate.Message.Contains("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A nested type in another module sharing a generated aggregate's simple name never pairs as its suppressor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NestedTypeInAnotherModuleNeverPairsAsSuppressor()
    {
        using var temp = ModelFixture.Prepare("small");
        var otherModuleDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Catalog", "Domain", "Kinds");
        Directory.CreateDirectory(otherModuleDir);
        var nestedFile = Path.Combine(otherModuleDir, "ItemKind.cs");
        File.WriteAllText(
            nestedFile,
            "namespace Library.Catalog.Domain.Kinds;\n\ninternal abstract record ItemKind { public sealed record Loan : ItemKind; }\n");

        var generatedTarget = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Loan.generated.cs");
        var candidates = new SyncAudit.CandidateIndex([nestedFile]);
        var suppressor = SyncAudit.BestSuppressor(
            new SyncPlan.SyncedFile(generatedTarget, ""),
            candidates,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        Assert.Null(suppressor);
    }

    /// <summary>A hand-written partial type with no generated counterpart outside the four sanctioned partial hook slots reports generated-partial-unauthorized at blocking level S.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OrphanPartialTypeWithoutGeneratedCounterpartReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        var orphan = Path.Combine(Path.GetDirectoryName(HandCommand(temp.Path))!, "ScribbleNote.cs");
        File.WriteAllText(
            orphan,
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\ninternal sealed partial class ScribbleNote { }\n");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("ScribbleNote.cs", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("ScribbleNote", finding.Message);
        Assert.Contains("no generated counterpart", finding.Message);
    }

    /// <summary>A hand-written partial validator type with no generated validator counterpart reports generated-partial-unauthorized at blocking level S.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OrphanValidatorPartialWithoutGeneratedCounterpartReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        var validatorDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "BorrowCopy");

        File.WriteAllText(
            Path.Combine(validatorDir, "PhantomCommandValidator.cs"),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;\ninternal sealed partial class PhantomCommandValidator { }\n");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("PhantomCommandValidator", StringComparison.Ordinal)
                && candidate.Message.Contains("no generated counterpart", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
    }

    /// <summary>A hand-written partial module type with no generated module counterpart reports generated-partial-unauthorized at blocking level S.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OrphanModulePartialWithoutGeneratedCounterpartReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        var orphan = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "OrphanModule.cs");
        File.WriteAllText(
            orphan,
            "namespace Library.Lending.Application;\npublic partial class OrphanModule { }\n");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("OrphanModule", StringComparison.Ordinal)
                && candidate.Message.Contains("no generated counterpart", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
    }

    /// <summary>A hand-written partial aggregate root with no generated root counterpart reports generated-partial-unauthorized at blocking level S.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OrphanAggregateRootPartialWithoutGeneratedCounterpartReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        var rootDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Zebras");
        Directory.CreateDirectory(rootDir);
        File.WriteAllText(
            Path.Combine(rootDir, "Zebra.cs"),
            "namespace Library.Lending.Domain.Zebras;\ninternal sealed partial class Zebra { }\n");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("Zebra.cs", StringComparison.Ordinal)
                && candidate.Message.Contains("no generated counterpart", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("Zebra", finding.Message);
    }

    /// <summary>A hand-written partial custom handler in the wrong folder under <c>customHandler: true</c>, with no generated handler counterpart, reports generated-partial-unauthorized at blocking level S.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WrongFolderCustomHandlerPartialWithoutGeneratedCounterpartReportsGeneratedPartialUnauthorized()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendTarget(temp.Path, "command-handlers");
        var extendYaml = Path.Combine(
            temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml");
        PatchFirst(extendYaml, "kind: command\n", "kind: command\ncustomHandler: true\nwrites:\n- aggregate/lending.loan\n");
        PatchFirst(
            extendYaml,
            "inputs:\n",
            "outputs:\n- name: loanId\n  meaning: The extended loan.\n  type: id\n  identifies: aggregate/lending.loan\n  required: true\n- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\ninputs:\n");
        var wrongDir = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "ExtendLoan", "Inputs");
        Directory.CreateDirectory(wrongDir);
        File.WriteAllText(
            Path.Combine(wrongDir, "ExtendLoanCommandHandler.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed partial class ExtendLoanCommandHandler
            {
                partial Task<ExtendLoanCommandResult> ExecuteAsync(ExtendLoanCommand command, CancellationToken cancellationToken) =>
                    Task.FromResult(new ExtendLoanCommandResult(command.LoanId, command.Days));
            }
            """);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "generated-partial-unauthorized"
                && candidate.Message.Contains("ExtendLoanCommandHandler", StringComparison.Ordinal)
                && candidate.Message.Contains("no generated counterpart", StringComparison.Ordinal));
        Assert.Equal("S", finding.Tier);
    }

    /// <summary>Appends one dotnet sync target for a module kind to the prepared fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="kind">The sync target kind.</param>
    static void AppendTarget(string root, string kind) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            $"\nsync:\n- kind: {kind}\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{{Module}}\n  namespace: Library.{{Module}}\n");

    /// <summary>An EF Core repository partial custom-finder companion beside a generated partial repository reports neither generated-partial-unauthorized nor code-placement-drift, while overriding generated CRUD methods still reports generated-partial-unauthorized.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreRepositoryQueriesPartialCompanionRespectsGeneratedCrudBoundary()
    {
        using var temp = ModelFixture.Prepare("small");
        var repoInterfaceDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans");
        Directory.CreateDirectory(repoInterfaceDir);
        File.WriteAllText(
            Path.Combine(repoInterfaceDir, "ILoanRepository.cs"),
            "using System.Threading;\nusing System.Threading.Tasks;\nnamespace Library.Lending.Domain.Loans;\ninternal interface ILoanRepository { Task<Loan?> FindByCodeAsync(string code, CancellationToken cancellationToken); }\n");

        var persistenceDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Persistence", "Loans");
        Directory.CreateDirectory(persistenceDir);
        File.WriteAllText(
            Path.Combine(persistenceDir, "EfCoreLoanRepository.generated.cs"),
            "namespace Library.Lending.Infrastructure.Persistence.Loans;\ninternal sealed partial class EfCoreLoanRepository { }\n");
        var queriesFile = Path.Combine(persistenceDir, "EfCoreLoanRepository.Queries.cs");
        File.WriteAllText(
            queriesFile,
            "using System.Threading;\nusing System.Threading.Tasks;\nnamespace Library.Lending.Infrastructure.Persistence.Loans;\ninternal sealed partial class EfCoreLoanRepository { public Task<object?> FindByCodeAsync(string code, CancellationToken cancellationToken) => Task.FromResult<object?>(null); }\n");

        var projectYaml = Path.Combine(temp.Path, ".litespec", "project.yaml");
        var yamlText = File.ReadAllText(projectYaml);
        if (yamlText.Contains("stackConfig:", StringComparison.Ordinal))
        {
            PatchFirst(projectYaml, "  dotnet:", "  dotnet:\n    persistence:\n      provider: postgresql\n      orm: efcore");
        }
        else
        {
            File.AppendAllText(projectYaml, "\nstackConfig:\n  dotnet:\n    persistence:\n      provider: postgresql\n      orm: efcore\n");
        }

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(findings, candidate => candidate.Code == "generated-partial-unauthorized"
            && candidate.Message.Contains("EfCoreLoanRepository.Queries.cs", StringComparison.Ordinal));

        File.WriteAllText(
            queriesFile,
            "namespace Library.Lending.Infrastructure.Persistence.Loans;\ninternal sealed partial class EfCoreLoanRepository { public void Store(object loan) { } }\n");
        var badModel = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var badFindings = new List<Finding>();
        SyncFileChecks.Run(badModel, badFindings);

        Assert.Contains(badFindings, candidate => candidate.Code == "generated-partial-unauthorized"
            && candidate.Message.Contains("EfCoreLoanRepository.Queries.cs", StringComparison.Ordinal));
    }

    /// <summary>Replaces the first occurrence of one text in one fixture file, requiring the text to be present.</summary>
    /// <param name="path">The fixture file to patch.</param>
    /// <param name="oldText">The text to replace, first occurrence only.</param>
    /// <param name="newText">The replacement text.</param>
    static void PatchFirst(string path, string oldText, string newText)
    {
        var text = File.ReadAllText(path);
        var index = text.IndexOf(oldText, StringComparison.Ordinal);
        Assert.True(index >= 0, $"patch anchor missing in {path}: {oldText}");
        File.WriteAllText(path, text[..index] + newText + text[(index + oldText.Length)..]);
    }

    /// <summary>Enables the reaction-dispatch sync target on the prepared fixture, clearing its seeded domain events first.</summary>
    /// <param name="root">The fixture root folder.</param>
    static void EnableReactionTarget(string root)
    {
        var fixtureEvents = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events");

        if (Directory.Exists(fixtureEvents))
        {
            Directory.Delete(fixtureEvents, recursive: true);
        }

        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: reaction-dispatch\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n");
    }

    /// <summary>The reaction sync model of the prepared fixture: the loans aggregate, the loan-borrowed event and the note-borrow reaction.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel ReactionSyncModel(string root)
    {
        var loan = TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan"}""");
        var borrowed = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);
        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.note-borrow",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "reactions", "note-borrow", "note-borrow.yaml"),
            """
            {
              "title": "Note Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"sends": "notification/lending.notice"}]
            }
            """);

        return TestModel.Model(TestModel.Config(root), loan, borrowed, reaction);
    }
}
