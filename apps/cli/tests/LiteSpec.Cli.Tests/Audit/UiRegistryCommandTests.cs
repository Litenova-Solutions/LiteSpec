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

    /// <summary>The files of the attention chips closure: the item, every item it depends on, and their helper modules.</summary>
    static readonly string[] AttentionChipsClosure =
    [
        "src/lib/components/blocks/AttentionChips.svelte",
        "src/lib/components/blocks/StatusBadge.svelte",
        "src/lib/components/blocks/status-tone.ts",
        "src/lib/components/blocks/table-helpers.ts",
        "src/lib/components/blocks/client-table-query.svelte.ts",
        "src/lib/components/blocks/value-format.ts",
        "src/lib/components/blocks/fact-list-helpers.ts",
        "src/lib/components/blocks/template-helpers.ts",
        "src/lib/components/blocks/workflow-helpers.ts",
    ];

    /// <summary>Joins a forward-slash target onto a consumer folder.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="target">The forward-slash target path.</param>
    /// <returns>The native path.</returns>
    static string At(string root, string target) => Path.Combine(root, target.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Add copies the whole closure of an item: its library helpers and the items it depends on, in dependency order.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source</proves>
    [Fact(DisplayName = "add copies the whole closure of an item in dependency order")]
    public void AddCopiesTheClosureInDependencyOrder()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        foreach (var target in AttentionChipsClosure)
        {
            Assert.True(File.Exists(At(consumer.Path, target)), $"missing {target}");
            Assert.Contains($"added\t{target}", result.Stdout, StringComparison.Ordinal);
        }

        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/ListPage.svelte")));
        Assert.True(result.Stdout.IndexOf("StatusBadge.svelte", StringComparison.Ordinal) < result.Stdout.IndexOf("AttentionChips.svelte", StringComparison.Ordinal));
        Assert.True(result.Stdout.IndexOf("table-helpers.ts", StringComparison.Ordinal) < result.Stdout.IndexOf("workflow-helpers.ts", StringComparison.Ordinal));
    }

    /// <summary>A second add of a closure reports every file unchanged and exits zero.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source</proves>
    [Fact(DisplayName = "a second add of a closure reports every file unchanged")]
    public void SecondAddOfClosureReportsUnchanged()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        Assert.Equal(0, TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path).Status);

        var again = TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path);

        Assert.Equal(0, again.Status);
        Assert.DoesNotContain("added\t", again.Stdout, StringComparison.Ordinal);
        foreach (var target in AttentionChipsClosure)
        {
            Assert.Contains($"unchanged\t{target}", again.Stdout, StringComparison.Ordinal);
        }
    }

    /// <summary>One differing target in a closure exits one, names that file and writes none of the closure.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source</proves>
    [Fact(DisplayName = "one differing target in a closure exits one and writes no file")]
    public void DifferingTargetRefusesWholeClosure()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        var differing = At(consumer.Path, "src/lib/components/blocks/StatusBadge.svelte");
        Directory.CreateDirectory(Path.GetDirectoryName(differing)!);
        File.WriteAllText(differing, "local edit\n");

        var result = TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("src/lib/components/blocks/StatusBadge.svelte", result.Stderr, StringComparison.Ordinal);
        Assert.Equal("local edit\n", File.ReadAllText(differing));
        foreach (var target in AttentionChipsClosure.Where(target => !target.EndsWith("StatusBadge.svelte", StringComparison.Ordinal)))
        {
            Assert.False(File.Exists(At(consumer.Path, target)), $"written despite a refusal: {target}");
        }
    }

    /// <summary>A closure lists each upstream primitive and npm package the consumer lacks, and exits zero.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source</proves>
    [Fact(DisplayName = "add lists the primitives and packages the consumer still lacks")]
    public void AddListsMissingPrimitivesAndPackages()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        Directory.CreateDirectory(At(consumer.Path, "src/lib/components/ui/button"));
        File.WriteAllText(
            Path.Combine(consumer.Path, "package.json"),
            """{ "devDependencies": { "@lucide/svelte": "1.0.0" } }""");

        var result = TestCli.Run("ui", "registry", "add", "litespec-date-input", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("needs primitive popover", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("needs primitive calendar", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("needs primitive input", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("needs primitive field", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("needs primitive button", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("needs package @internationalized/date", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("needs package @lucide/svelte", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Without a package.json every package of the closure is reported as needed.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source</proves>
    [Fact(DisplayName = "add without a package.json reports every package as needed")]
    public void AddWithoutPackageJsonNeedsEveryPackage()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "add", "litespec-date-input", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("needs package @internationalized/date", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("needs package @lucide/svelte", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>JSON add carries the added, unchanged, needsPrimitives and needsPackages arrays.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source</proves>
    [Fact(DisplayName = "add in JSON carries the four arrays")]
    public void AddJsonCarriesFourArrays()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "add", "litespec-date-input", "--root", consumer.Path, "--format", "json");

        Assert.Equal(0, result.Status);
        var json = System.Text.Json.Nodes.JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Contains("src/lib/components/blocks/DateInput.svelte", json["added"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Empty(json["unchanged"]!.AsArray());
        Assert.Contains("popover", json["needsPrimitives"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Equal(["@internationalized/date", "@lucide/svelte"], json["needsPackages"]!.AsArray().Select(node => node!.GetValue<string>()).Order());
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
