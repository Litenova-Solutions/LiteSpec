using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for <c>litespec ui registry</c>: list, add and diff against the UI Registry this release carries.</summary>
public sealed class UiRegistryCommandTests
{
    /// <summary>Registry --help prints the usage text and exits zero.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "registry --help prints the usage text and exits zero")]
    public void RegistryHelpPrintsUsage()
    {
        var result = TestCli.Run("ui", "registry", "--help");

        Assert.Equal(0, result.Status);
        Assert.Contains("Usage: litespec ui registry list", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Registry with no operation is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "registry with no operation is a usage error")]
    public void RegistryWithNoOperationIsAUsageError()
    {
        var result = TestCli.Run("ui", "registry");

        Assert.Equal(2, result.Status);
        Assert.Contains("Name a registry operation: list, show, add or diff.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>An unknown registry operation is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "an unknown registry operation is a usage error")]
    public void UnknownRegistryOperationIsAUsageError()
    {
        var result = TestCli.Run("ui", "registry", "frobnicate");

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown registry operation 'frobnicate'.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>List prints the UI Registry items this release carries.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list prints the UI Registry items this release carries")]
    public void ListPrintsBundledItems()
    {
        var result = TestCli.Run("ui", "registry", "list");

        Assert.Equal(0, result.Status);
        Assert.Contains("litespec-data-table", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("litespec-status-badge", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>List prints each item with the regions and archetypes its usage contract names.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list prints each item with the regions and archetypes its usage contract names")]
    public void ListPrintsRegionsAndArchetypes()
    {
        var result = TestCli.Run("ui", "registry", "list");

        Assert.Equal(0, result.Status);
        Assert.Contains("litespec-data-table", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("regions: results", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("archetypes: list, report, workbench", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>List in JSON carries each item's whole meta object.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list in JSON carries each item's whole meta object")]
    public void ListJsonCarriesMeta()
    {
        var result = TestCli.Run("ui", "registry", "list", "--format", "json");

        Assert.Equal(0, result.Status);
        Assert.Contains("\"minContainerWidth\"", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("\"whenNotToUse\"", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Show prints one UI Registry item's usage contract and provenance.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "show prints one UI Registry item's usage contract and provenance")]
    public void ShowPrintsTheUsageContract()
    {
        var result = TestCli.Run("ui", "registry", "show", "litespec-data-table");

        Assert.Equal(0, result.Status);
        Assert.Contains("litespec-data-table", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("Regions: results", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("Archetypes: list, report, workbench", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("Source: shadcn-svelte, Data Table", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("  - What:", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Show of a registry:lib helper prints no usage lines, because a helper carries none.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "show of a library helper prints no usage lines")]
    public void ShowOfLibraryHelperPrintsNoUsageLines()
    {
        var result = TestCli.Run("ui", "registry", "show", "litespec-shell-helpers");

        Assert.Equal(0, result.Status);
        Assert.Contains("When to use:", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("Regions:", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Show without a UI Registry item name is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "show without a UI Registry item name is a usage error")]
    public void ShowWithoutNameIsAUsageError()
    {
        var result = TestCli.Run("ui", "registry", "show");

        Assert.Equal(2, result.Status);
        Assert.Contains("The show operation needs a UI Registry item name.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Showing an unknown UI Registry item is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "showing an unknown UI Registry item is a usage error")]
    public void ShowUnknownItemIsAUsageError()
    {
        var result = TestCli.Run("ui", "registry", "show", "no-such-block");

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown UI Registry item 'no-such-block'.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>List in JSON prints the UI Registry item names as data.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list in JSON prints the UI Registry item names as data")]
    public void ListJsonPrintsItemNames()
    {
        var result = TestCli.Run("ui", "registry", "list", "--format", "json");

        Assert.Equal(0, result.Status);
        Assert.Contains("litespec-data-table", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("\"name\"", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Add without a UI Registry item name is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add without a UI Registry item name is a usage error")]
    public void AddWithoutNameIsAUsageError()
    {
        var result = TestCli.Run("ui", "registry", "add");

        Assert.Equal(2, result.Status);
        Assert.Contains("The add operation needs a UI Registry item name.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Adding an unknown UI Registry item is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "adding an unknown UI Registry item is a usage error")]
    public void AddUnknownItemIsAUsageError()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "add", "no-such-block", "--root", consumer.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown UI Registry item 'no-such-block'.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Add copies the bundled UI Registry item files into the consumer folder, byte for byte.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add copies the bundled UI Registry item files into the consumer folder")]
    public void AddCopiesBundledFiles()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        var target = Path.Combine(consumer.Path, "src", "lib", "components", "blocks", "StatusBadge.svelte");
        var bundled = Path.Combine(TestCli.Repository, "registry", "blocks", "StatusBadge.svelte");

        var result = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("added", result.Stdout, StringComparison.Ordinal);
        Assert.True(File.Exists(target));
        Assert.Equal(File.ReadAllBytes(bundled), File.ReadAllBytes(target));

        var again = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, again.Status);
        Assert.Contains("unchanged", again.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Add refuses to overwrite a target file that holds different content.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add refuses to overwrite a target file with different content")]
    public void AddRefusesDifferentExistingFile()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        var target = Path.Combine(consumer.Path, "src", "lib", "components", "blocks", "StatusBadge.svelte");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, "local edit\n");

        var result = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("already exists with different content", result.Stderr, StringComparison.Ordinal);
        Assert.Equal("local edit\n", File.ReadAllText(target));
    }

    /// <summary>Diff reports same and exits zero after an add.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff reports same and exits zero after an add")]
    public void DiffReportsSameAfterAdd()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        Assert.Equal(0, TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path).Status);

        var result = TestCli.Run("ui", "registry", "diff", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("same", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Diff reports different and exits one after a local edit.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff reports different and exits one after a local edit")]
    public void DiffReportsDifferentAfterEdit()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        Assert.Equal(0, TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path).Status);
        var target = Path.Combine(consumer.Path, "src", "lib", "components", "blocks", "StatusBadge.svelte");
        File.AppendAllText(target, "<!-- local edit -->\n");

        var result = TestCli.Run("ui", "registry", "diff", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("different", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Diff reports missing and exits one before any add.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff reports missing and exits one before any add")]
    public void DiffReportsMissingBeforeAdd()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "diff", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("missing", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Diffing an unknown UI Registry item is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diffing an unknown UI Registry item is a usage error")]
    public void DiffUnknownItemIsAUsageError()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "diff", "no-such-block", "--root", consumer.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown UI Registry item 'no-such-block'.", result.Stderr, StringComparison.Ordinal);
    }
}
