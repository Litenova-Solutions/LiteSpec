using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for <c>litespec ui blocks</c>: list, add and diff against the registry this release carries.</summary>
public sealed class UiBlocksCommandTests
{
    /// <summary>Blocks --help prints the usage text and exits zero.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "blocks --help prints the usage text and exits zero")]
    public void BlocksHelpPrintsUsage()
    {
        var result = TestCli.Run("ui", "blocks", "--help");

        Assert.Equal(0, result.Status);
        Assert.Contains("Usage: litespec ui blocks list", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Blocks with no operation is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "blocks with no operation is a usage error")]
    public void BlocksWithNoOperationIsAUsageError()
    {
        var result = TestCli.Run("ui", "blocks");

        Assert.Equal(2, result.Status);
        Assert.Contains("Name a blocks operation: list, add or diff.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>An unknown blocks operation is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "an unknown blocks operation is a usage error")]
    public void UnknownBlocksOperationIsAUsageError()
    {
        var result = TestCli.Run("ui", "blocks", "frobnicate");

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown blocks operation 'frobnicate'.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>List prints the blocks this release carries.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list prints the blocks this release carries")]
    public void ListPrintsBundledBlocks()
    {
        var result = TestCli.Run("ui", "blocks", "list");

        Assert.Equal(0, result.Status);
        Assert.Contains("litespec-data-table", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("litespec-status-badge", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>List in JSON prints the block names as data.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list in JSON prints the block names as data")]
    public void ListJsonPrintsBlockNames()
    {
        var result = TestCli.Run("ui", "blocks", "list", "--format", "json");

        Assert.Equal(0, result.Status);
        Assert.Contains("litespec-data-table", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("\"name\"", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Add without a block name is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add without a block name is a usage error")]
    public void AddWithoutNameIsAUsageError()
    {
        var result = TestCli.Run("ui", "blocks", "add");

        Assert.Equal(2, result.Status);
        Assert.Contains("The add operation needs a block name.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Adding an unknown block is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "adding an unknown block is a usage error")]
    public void AddUnknownBlockIsAUsageError()
    {
        using var consumer = TestCli.Temp("blocks-consumer");

        var result = TestCli.Run("ui", "blocks", "add", "no-such-block", "--root", consumer.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown block 'no-such-block'.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Add copies the bundled block files into the consumer folder, byte for byte.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add copies the bundled block files into the consumer folder")]
    public void AddCopiesBundledFiles()
    {
        using var consumer = TestCli.Temp("blocks-consumer");
        var target = Path.Combine(consumer.Path, "src", "lib", "components", "blocks", "StatusBadge.svelte");
        var bundled = Path.Combine(TestCli.Repository, "registry", "blocks", "StatusBadge.svelte");

        var result = TestCli.Run("ui", "blocks", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("added", result.Stdout, StringComparison.Ordinal);
        Assert.True(File.Exists(target));
        Assert.Equal(File.ReadAllBytes(bundled), File.ReadAllBytes(target));

        var again = TestCli.Run("ui", "blocks", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, again.Status);
        Assert.Contains("unchanged", again.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Add refuses to overwrite a target file that holds different content.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add refuses to overwrite a target file with different content")]
    public void AddRefusesDifferentExistingFile()
    {
        using var consumer = TestCli.Temp("blocks-consumer");
        var target = Path.Combine(consumer.Path, "src", "lib", "components", "blocks", "StatusBadge.svelte");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "local edit\n");

        var result = TestCli.Run("ui", "blocks", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("already exists with different content", result.Stderr, StringComparison.Ordinal);
        Assert.Equal("local edit\n", File.ReadAllText(target));
    }

    /// <summary>Diff reports same and exits zero after an add.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff reports same and exits zero after an add")]
    public void DiffReportsSameAfterAdd()
    {
        using var consumer = TestCli.Temp("blocks-consumer");
        Assert.Equal(0, TestCli.Run("ui", "blocks", "add", "litespec-status-badge", "--root", consumer.Path).Status);

        var result = TestCli.Run("ui", "blocks", "diff", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("same", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Diff reports different and exits one after a local edit.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff reports different and exits one after a local edit")]
    public void DiffReportsDifferentAfterEdit()
    {
        using var consumer = TestCli.Temp("blocks-consumer");
        Assert.Equal(0, TestCli.Run("ui", "blocks", "add", "litespec-status-badge", "--root", consumer.Path).Status);
        var target = Path.Combine(consumer.Path, "src", "lib", "components", "blocks", "StatusBadge.svelte");
        File.AppendAllText(target, "<!-- local edit -->\n");

        var result = TestCli.Run("ui", "blocks", "diff", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("different", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Diff reports missing and exits one before any add.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff reports missing and exits one before any add")]
    public void DiffReportsMissingBeforeAdd()
    {
        using var consumer = TestCli.Temp("blocks-consumer");

        var result = TestCli.Run("ui", "blocks", "diff", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("missing", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Diffing an unknown block is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diffing an unknown block is a usage error")]
    public void DiffUnknownBlockIsAUsageError()
    {
        using var consumer = TestCli.Temp("blocks-consumer");

        var result = TestCli.Run("ui", "blocks", "diff", "no-such-block", "--root", consumer.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown block 'no-such-block'.", result.Stderr, StringComparison.Ordinal);
    }
}
