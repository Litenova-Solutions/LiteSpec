using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves a stood-down recursive orphan sweep reports skipped orphans in the plan and in the bottom sync summary without deleting them.</summary>
public sealed class SyncSummaryAndOrphansTests
{
    /// <summary>The stale orphan path relative to the consumer root, with forward slashes.</summary>
    private const string StaleOrphanRelative =
        "apps/api/src/Modules/Library.Lending/Application/Orphaned/StaleThing.generated.cs";

    /// <summary>When target errors exist, the plan keeps a recursive orphan out of deletions and reports it as a skipped orphan instead.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlanReportsSkippedOrphanWithoutDeletingItWhenTargetErrorsExist()
    {
        using var temp = ModelFixture.Prepare("small");
        var orphan = WriteStaleOrphan(temp.Path);
        WriteInvalidUploadUseCase(temp.Path);

        var plan = BuildPlan(temp.Path);
        var skippedOrphans = plan.SkippedOrphans ?? [];

        Assert.NotEmpty(plan.Errors);
        Assert.Contains(plan.Errors, error => error.Contains("invalid maxSize '5 TB'", StringComparison.Ordinal));
        Assert.DoesNotContain(
            plan.Deletions,
            deletion => deletion.AbsolutePath == Path.GetFullPath(orphan));
        Assert.Contains(StaleOrphanRelative, skippedOrphans);
        Assert.Equal(
            skippedOrphans.OrderBy(path => path, StringComparer.Ordinal),
            skippedOrphans);
    }

    /// <summary>When no target error exists, the recursive sweep schedules the orphan for deletion and reports no skipped orphans.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlanDeletesOrphanAndReportsNoSkippedOrphansWhenNoTargetErrorsExist()
    {
        using var temp = ModelFixture.Prepare("small");
        var orphan = WriteStaleOrphan(temp.Path);

        var plan = BuildPlan(temp.Path);

        Assert.Empty(plan.Errors);
        Assert.Contains(
            plan.Deletions,
            deletion => deletion.AbsolutePath == Path.GetFullPath(orphan));
        Assert.Empty(plan.SkippedOrphans ?? []);
    }

    /// <summary>Sync prints the bottom summary with the exact error, warning, and skipped orphan counts, lists the skipped orphan, and deletes nothing it stood down from deleting.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPrintsBottomSummaryWithErrorAndSkippedOrphanCounts()
    {
        using var temp = ModelFixture.Prepare("small");
        var orphan = WriteStaleOrphan(temp.Path);
        WriteInvalidUploadUseCase(temp.Path);

        var plan = BuildPlan(temp.Path);
        var skippedOrphans = plan.SkippedOrphans ?? [];

        Assert.NotEmpty(plan.Errors);
        Assert.Contains(StaleOrphanRelative, skippedOrphans);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("files rewritten.", result.Stdout);
        Assert.Contains(ExpectedSummary(plan), result.Stderr);
        Assert.Contains(StaleOrphanRelative, result.Stderr);
        Assert.Contains(plan.Errors[0], result.Stderr);
        Assert.True(File.Exists(orphan), "the stood-down orphan is not deleted");

        var summaryIndex = result.Stderr.IndexOf("Summary:", StringComparison.Ordinal);
        var firstErrorIndex = result.Stderr.IndexOf(plan.Errors[0], StringComparison.Ordinal);
        Assert.True(
            firstErrorIndex >= 0 && summaryIndex > firstErrorIndex,
            "the summary stands below the first reported error");
    }

    /// <summary>With no target errors, sync deletes the orphan through the recursive sweep, and the bottom summary matches the plan: it prints only when the plan has warnings.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncDeletesOrphanThroughSweepWhenNoTargetErrorsExist()
    {
        using var temp = ModelFixture.Prepare("small");
        var orphan = WriteStaleOrphan(temp.Path);

        var plan = BuildPlan(temp.Path);

        Assert.Empty(plan.Errors);
        Assert.Contains(
            plan.Deletions,
            deletion => deletion.AbsolutePath == Path.GetFullPath(orphan));

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.False(File.Exists(orphan), "the orphan is deleted through the sweep");

        if (plan.Warnings.Count == 0)
        {
            Assert.DoesNotContain("Summary:", result.Stderr);
        }
        else
        {
            Assert.Contains(ExpectedSummary(plan), result.Stderr);
        }
    }

    /// <summary>Writes one stale generated file in a managed subfolder no rendered file lands in and returns its absolute path.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The absolute path of the stale generated file.</returns>
    private static string WriteStaleOrphan(string root)
    {
        var orphan = Path.Combine(
            root,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "Orphaned",
            "StaleThing.generated.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(orphan)!);
        File.WriteAllText(orphan, "// stale generated file\n");
        return orphan;
    }

    /// <summary>Writes one use case whose file input size is invalid, so a sync target reports an error for it.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void WriteInvalidUploadUseCase(string root)
    {
        var useCaseFile = Path.Combine(
            root,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "use-cases",
            "bad-upload",
            "bad-upload.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(useCaseFile)!);
        File.WriteAllText(
            useCaseFile,
            """
            type: use-case
            id: use-case/lending.bad-upload
            title: Bad upload
            summary: Tests an invalid file size.
            kind: command
            inputs:
            - name: attachment
              meaning: Uploaded file.
              type: file
              contentTypes:
              - application/pdf
              maxSize: 5 TB
              required: true
              origin: caller
              classification: internal
            """);
    }

    /// <summary>Builds the unfiltered sync plan through the for-sync model the sync command builds.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(string root) =>
        SyncPlan.Build(ModelBuilder.Build(TestModel.Config(root), forSync: true));

    /// <summary>The bottom summary line for one plan, built from its error, warning, and skipped orphan counts.</summary>
    /// <param name="plan">The sync plan the summary reports.</param>
    /// <returns>The summary line.</returns>
    private static string ExpectedSummary(SyncPlan.Plan plan)
    {
        var skippedOrphans = plan.SkippedOrphans ?? [];
        var parts = new List<string>();

        if (plan.Errors.Count > 0)
        {
            parts.Add($"{plan.Errors.Count} {(plan.Errors.Count == 1 ? "error" : "errors")}");
        }

        if (plan.Warnings.Count > 0)
        {
            parts.Add($"{plan.Warnings.Count} {(plan.Warnings.Count == 1 ? "warning" : "warnings")}");
        }

        if (skippedOrphans.Count > 0)
        {
            var noun = skippedOrphans.Count == 1 ? "file" : "files";
            parts.Add($"{skippedOrphans.Count} orphan generated {noun} not deleted (target errors stood down recursive sweep)");
        }

        return $"Summary: {string.Join(", ", parts)}.";
    }
}
