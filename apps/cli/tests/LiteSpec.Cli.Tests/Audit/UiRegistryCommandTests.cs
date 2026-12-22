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
        Assert.Contains("Name a registry operation: list, show, add, diff or upgrade.", result.Stderr, StringComparison.Ordinal);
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
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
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
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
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

    /// <summary>An edited dependency file does not stop the install: the rest of the closure is written, the edited file stays, and the summary names the skip.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
    [Fact(DisplayName = "an edited dependency file is skipped and the rest of the closure is installed")]
    public void EditedDependencyIsSkippedAndTheRestIsInstalled()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        Assert.Equal(0, TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path).Status);
        var edited = At(consumer.Path, "src/lib/components/blocks/StatusBadge.svelte");
        var installedText = File.ReadAllText(edited);
        File.AppendAllText(edited, "<!-- local edit -->\n");

        var result = TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Equal(installedText + "<!-- local edit -->\n", File.ReadAllText(edited));
        Assert.True(File.Exists(At(consumer.Path, "src/lib/components/blocks/AttentionChips.svelte")));
        Assert.Contains("added\tsrc/lib/components/blocks/AttentionChips.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("Skipped locally modified dependencies:", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("  src/lib/components/blocks/StatusBadge.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("ui registry add litespec-attention-chips --force", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>In JSON, a non-blocking add lists the skipped locally modified dependency files and the installed files.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
    [Fact(DisplayName = "add in JSON lists skipped locally modified dependency files")]
    public void AddJsonListsSkippedLocallyModifiedDependencies()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        var differing = At(consumer.Path, "src/lib/components/blocks/StatusBadge.svelte");
        Directory.CreateDirectory(Path.GetDirectoryName(differing)!);
        File.WriteAllText(differing, "local edit\n");

        var result = TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path, "--format", "json");

        Assert.Equal(0, result.Status);
        var json = System.Text.Json.Nodes.JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Contains("src/lib/components/blocks/StatusBadge.svelte", json["skippedLocallyModified"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Contains("src/lib/components/blocks/AttentionChips.svelte", json["added"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Equal("local edit\n", File.ReadAllText(differing));
    }

    /// <summary>With --force, add overwrites an edited dependency file instead of skipping it.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
    [Fact(DisplayName = "add --force overwrites an edited dependency file")]
    public void AddForceOverwritesEditedDependency()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        Assert.Equal(0, TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path).Status);
        var edited = At(consumer.Path, "src/lib/components/blocks/StatusBadge.svelte");
        File.AppendAllText(edited, "<!-- local edit -->\n");
        var bundled = Path.Combine(TestCli.Repository, "registry", "blocks", "StatusBadge.svelte");

        var result = TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path, "--force");

        Assert.Equal(0, result.Status);
        Assert.Equal(File.ReadAllBytes(bundled), File.ReadAllBytes(edited));
        Assert.Contains("updated\tsrc/lib/components/blocks/StatusBadge.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("Skipped locally modified", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>An edited file of the named item itself still refuses the whole add before any file is written.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
    [Fact(DisplayName = "an edited file of the named item refuses the whole add")]
    public void EditedRequestedItemFileRefusesWholeClosure()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        var differing = At(consumer.Path, "src/lib/components/blocks/AttentionChips.svelte");
        Directory.CreateDirectory(Path.GetDirectoryName(differing)!);
        File.WriteAllText(differing, "local edit\n");

        var result = TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("already exists with different content", result.Stderr, StringComparison.Ordinal);
        Assert.Equal("local edit\n", File.ReadAllText(differing));
        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/StatusBadge.svelte")));
    }

    /// <summary>A closure lists each upstream primitive and npm package the consumer lacks, and exits zero.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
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
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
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
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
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

    /// <summary>Writes a carried LiteSpec release that holds one project extension and four items: a core item, an extension item that depends on it, a core item that depends on the extension item, and the files the items copy.</summary>
    /// <returns>The release folder, which the test disposes.</returns>
    static TempFolder ExtensionRelease()
    {
        var home = TestCli.Temp("registry-extension-home");
        File.WriteAllText(
            Path.Combine(home.Path, "litespec.manifest.yaml"),
            """{"version":"7.0.0","extensions":{"fixture-ext":{"path":"docs/ext/fixture-ext.md","activationScope":"project","registryItems":["litespec-fixture-ext"]}}}""");
        Directory.CreateDirectory(Path.Combine(home.Path, "registry", "blocks"));
        File.WriteAllText(
            Path.Combine(home.Path, "registry", "registry.json"),
            """
            {"name":"litespec","items":[
              {"name":"litespec-fixture-core","type":"registry:block","title":"Fixture Core","description":"A core item.","dependencies":[],"registryDependencies":[],"files":[{"path":"registry/blocks/FixtureCore.svelte","target":"src/lib/components/blocks/FixtureCore.svelte"}]},
              {"name":"litespec-fixture-ext","type":"registry:block","title":"Fixture Extension","description":"An extension item.","dependencies":[],"registryDependencies":["litespec-fixture-core"],"files":[{"path":"registry/blocks/FixtureExt.svelte","target":"src/lib/components/blocks/FixtureExt.svelte"}],"meta":{"pattern":"Fixture pattern","source":"Fixture source, read 2026-12-13","extension":"fixture-ext"}},
              {"name":"litespec-fixture-bad","type":"registry:block","title":"Fixture Bad","description":"A core item that depends on an extension item.","dependencies":[],"registryDependencies":["litespec-fixture-ext"],"files":[{"path":"registry/blocks/FixtureBad.svelte","target":"src/lib/components/blocks/FixtureBad.svelte"}]}
            ]}
            """);
        foreach (var file in new[] { "FixtureCore", "FixtureExt", "FixtureBad" })
        {
            File.WriteAllText(Path.Combine(home.Path, "registry", "blocks", file + ".svelte"), "<div>" + file + " block.</div>\n");
        }

        return home;
    }

    /// <summary>Runs a registry operation against a carried release folder.</summary>
    /// <param name="home">The carried release folder.</param>
    /// <param name="args">The registry operation and its arguments.</param>
    /// <returns>The exit code and the output of the run.</returns>
    static CliResult RunRegistry(TempFolder home, params string[] args) =>
        TestCli.Run(["ui", "registry", .. args], environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });

    /// <summary>Writes a consumer project file that selects the given extensions.</summary>
    /// <param name="consumer">The consumer folder.</param>
    /// <param name="extension">The extension the project selects.</param>
    static void SelectExtension(TempFolder consumer, string extension)
    {
        Directory.CreateDirectory(Path.Combine(consumer.Path, ".litespec"));
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec", "project.yaml"), "selectedExtensions:\n- " + extension + "\n");
    }

    /// <summary>List in JSON carries an extension field on every item: the owning extension, or empty for a core item.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list in JSON names the extension of each item, empty for core")]
    public void ListJsonNamesTheExtension()
    {
        using var home = ExtensionRelease();

        var result = RunRegistry(home, "list", "--format", "json");

        Assert.Equal(0, result.Status);
        var items = System.Text.Json.Nodes.JsonNode.Parse(result.Stdout)!.AsArray();
        var extensions = items.ToDictionary(item => item!["name"]!.GetValue<string>(), item => item!["extension"]!.GetValue<string>(), StringComparer.Ordinal);
        Assert.Equal("fixture-ext", extensions["litespec-fixture-ext"]);
        Assert.Equal("", extensions["litespec-fixture-core"]);
    }

    /// <summary>List in text prints the extension of each item, and a dash for a core item.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list in text prints the extension of each item")]
    public void ListTextPrintsTheExtension()
    {
        using var home = ExtensionRelease();

        var result = RunRegistry(home, "list");

        Assert.Equal(0, result.Status);
        var lines = result.Stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains(lines, line => line.StartsWith("litespec-fixture-ext\t", StringComparison.Ordinal) && line.EndsWith("extension: fixture-ext", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("litespec-fixture-core\t", StringComparison.Ordinal) && line.EndsWith("extension: -", StringComparison.Ordinal));
    }

    /// <summary>Show prints the extension of an extension item and its page from the manifest.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "show prints the extension of an item and its page")]
    public void ShowPrintsTheExtensionAndPage()
    {
        using var home = ExtensionRelease();

        var result = RunRegistry(home, "show", "litespec-fixture-ext");

        Assert.Equal(0, result.Status);
        Assert.Contains("Extension: fixture-ext", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("Extension page: docs/ext/fixture-ext.md", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Show of a core item names no extension and no page.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "show of a core item names no extension")]
    public void ShowOfCoreItemNamesNoExtension()
    {
        using var home = ExtensionRelease();

        var result = RunRegistry(home, "show", "litespec-fixture-core");

        Assert.Equal(0, result.Status);
        Assert.Contains("Extension: -", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("Extension page: -", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Add refuses an extension item when the project does not select its extension, names the extension and its page, and writes nothing.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add refuses an extension item the project does not select")]
    public void AddRefusesUnselectedExtensionItem()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        var target = At(consumer.Path, "src/lib/components/blocks/FixtureExt.svelte");

        var result = RunRegistry(home, "add", "litespec-fixture-ext", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("fixture-ext", result.Stderr, StringComparison.Ordinal);
        Assert.Contains("docs/ext/fixture-ext.md", result.Stderr, StringComparison.Ordinal);
        Assert.Contains("selectedExtensions", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(target));
    }

    /// <summary>Add installs an extension item once the project selects its extension.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add installs an extension item once the project selects its extension")]
    public void AddInstallsSelectedExtensionItem()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        SelectExtension(consumer, "fixture-ext");
        var target = At(consumer.Path, "src/lib/components/blocks/FixtureExt.svelte");

        var result = RunRegistry(home, "add", "litespec-fixture-ext", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(target));
        Assert.Equal(File.ReadAllBytes(Path.Combine(home.Path, "registry", "blocks", "FixtureExt.svelte")), File.ReadAllBytes(target));
        Assert.True(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte")));
    }

    /// <summary>Add of a core item needs no extension selection, so a project that selects none still installs it.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add installs a core item without any extension selected")]
    public void AddInstallsCoreItemWithoutSelection()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");

        var result = RunRegistry(home, "add", "litespec-fixture-core", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte")));
    }

    /// <summary>A closure that reaches an extension item the project does not select is refused before any file is written.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "a closure reaching an unselected extension item is refused before writing")]
    public void ClosureReachingUnselectedExtensionItemIsRefused()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");

        var result = RunRegistry(home, "add", "litespec-fixture-bad", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("fixture-ext", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureBad.svelte")));
        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte")));
        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureExt.svelte")));
    }

    /// <summary>Diff with --all checks only the items the project may install: core items, and extension items of selected extensions.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff --all skips extension items the project does not select")]
    public void DiffAllSkipsUnselectedExtensionItems()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");

        var unselected = RunRegistry(home, "diff", "--all", "--root", consumer.Path);

        Assert.Contains("missing\tsrc/lib/components/blocks/FixtureCore.svelte", unselected.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("FixtureExt.svelte", unselected.Stdout, StringComparison.Ordinal);

        SelectExtension(consumer, "fixture-ext");
        var selected = RunRegistry(home, "diff", "--all", "--root", consumer.Path);

        Assert.Contains("missing\tsrc/lib/components/blocks/FixtureExt.svelte", selected.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Diff of a named extension item the project does not select says so, names the extension and its page, and exits one.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff of a named extension item the project does not select is refused")]
    public void DiffNamedUnselectedExtensionItemIsRefused()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");

        var result = RunRegistry(home, "diff", "litespec-fixture-ext", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("fixture-ext", result.Stderr, StringComparison.Ordinal);
        Assert.Contains("docs/ext/fixture-ext.md", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>The SHA-256 hash of one file in the lock file form, computed independently of the tool.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The hash as <c>sha256:&lt;hex&gt;</c>.</returns>
    static string Sha256Hex(string path) =>
        "sha256:" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));

    /// <summary>The lock file path inside a consumer folder.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The lock file path.</returns>
    static string LockPathOf(string root) => Path.Combine(root, ".litespec", "ui-registry.lock.yaml");

    /// <summary>Add records each installed file and its upstream SHA-256 base hash in the lock file, and a later add keeps the earlier entries.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "add writes the lock file with the upstream base hashes")]
    public void AddWritesLockfileWithBaseHashes()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        var bundled = Path.Combine(TestCli.Repository, "registry", "blocks", "StatusBadge.svelte");

        var result = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        var lockText = File.ReadAllText(LockPathOf(consumer.Path));
        Assert.Contains("schemaVersion: 1", lockText, StringComparison.Ordinal);
        Assert.Contains("litespecVersion:", lockText, StringComparison.Ordinal);
        Assert.Contains("litespec-status-badge:", lockText, StringComparison.Ordinal);
        Assert.Contains("src/lib/components/blocks/StatusBadge.svelte: " + Sha256Hex(bundled), lockText, StringComparison.Ordinal);

        var second = TestCli.Run("ui", "registry", "add", "litespec-attention-chips", "--root", consumer.Path);

        Assert.Equal(0, second.Status);
        var updatedLock = File.ReadAllText(LockPathOf(consumer.Path));
        Assert.Contains("litespec-attention-chips:", updatedLock, StringComparison.Ordinal);
        Assert.Contains("src/lib/components/blocks/StatusBadge.svelte: " + Sha256Hex(bundled), updatedLock, StringComparison.Ordinal);
    }

    /// <summary>Upgrade fast-forwards an unmodified file whose on-disk hash equals its lock file base hash, and records the new base hash.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade fast-forwards an unmodified file to the current release copy")]
    public void UpgradeFastForwardsUnmodifiedFile()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        var upstream = Path.Combine(home.Path, "registry", "blocks", "FixtureCore.svelte");
        var firstHash = Sha256Hex(upstream);
        Assert.Equal(0, RunRegistry(home, "add", "litespec-fixture-core", "--root", consumer.Path).Status);
        File.WriteAllText(upstream, "<div>FixtureCore version two.</div>\n");
        var secondHash = Sha256Hex(upstream);
        var target = At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte");

        var result = RunRegistry(home, "upgrade", "litespec-fixture-core", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("upgraded\tsrc/lib/components/blocks/FixtureCore.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.Equal("<div>FixtureCore version two.</div>\n", File.ReadAllText(target));
        var lockText = File.ReadAllText(LockPathOf(consumer.Path));
        Assert.Contains(secondHash, lockText, StringComparison.Ordinal);
        Assert.DoesNotContain(firstHash, lockText, StringComparison.Ordinal);
    }

    /// <summary>Upgrade preserves a locally edited file, keeps its recorded base hash, and prints how to compare and merge it.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade preserves a locally edited file and prints merge instructions")]
    public void UpgradePreservesLocallyEditedFile()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        var upstream = Path.Combine(home.Path, "registry", "blocks", "FixtureCore.svelte");
        var firstHash = Sha256Hex(upstream);
        Assert.Equal(0, RunRegistry(home, "add", "litespec-fixture-core", "--root", consumer.Path).Status);
        var target = At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte");
        File.AppendAllText(target, "<!-- local edit -->\n");
        var editedText = File.ReadAllText(target);
        File.WriteAllText(upstream, "<div>FixtureCore version two.</div>\n");
        var secondHash = Sha256Hex(upstream);

        var result = RunRegistry(home, "upgrade", "litespec-fixture-core", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Equal(editedText, File.ReadAllText(target));
        Assert.Contains("locally modified\tsrc/lib/components/blocks/FixtureCore.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("ui registry diff litespec-fixture-core", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("merge the upstream changes manually", result.Stdout, StringComparison.Ordinal);
        var lockText = File.ReadAllText(LockPathOf(consumer.Path));
        Assert.Contains(firstHash, lockText, StringComparison.Ordinal);
        Assert.DoesNotContain(secondHash, lockText, StringComparison.Ordinal);
    }

    /// <summary>Upgrade without a name upgrades every item the lock file records.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade without a name upgrades the recorded items")]
    public void UpgradeWithoutNameUpgradesRecordedItems()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        Assert.Equal(0, RunRegistry(home, "add", "litespec-fixture-core", "--root", consumer.Path).Status);
        File.WriteAllText(Path.Combine(home.Path, "registry", "blocks", "FixtureCore.svelte"), "<div>FixtureCore version two.</div>\n");

        var result = RunRegistry(home, "upgrade", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("upgraded\tsrc/lib/components/blocks/FixtureCore.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.Equal("<div>FixtureCore version two.</div>\n", File.ReadAllText(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte")));
    }

    /// <summary>Upgrade reports a file unchanged when this release still carries the installed copy.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade reports unchanged when the release copy matches")]
    public void UpgradeReportsUnchangedWhenReleaseMatches()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        Assert.Equal(0, RunRegistry(home, "add", "litespec-fixture-core", "--root", consumer.Path).Status);

        var result = RunRegistry(home, "upgrade", "litespec-fixture-core", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("unchanged\tsrc/lib/components/blocks/FixtureCore.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("locally modified", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Upgrade in JSON lists the upgraded, unchanged, added and locally modified files.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade in JSON lists the four file groups")]
    public void UpgradeJsonListsFileGroups()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        Assert.Equal(0, RunRegistry(home, "add", "litespec-fixture-core", "--root", consumer.Path).Status);
        File.AppendAllText(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte"), "<!-- local edit -->\n");

        var result = RunRegistry(home, "upgrade", "litespec-fixture-core", "--root", consumer.Path, "--format", "json");

        Assert.Equal(0, result.Status);
        var json = System.Text.Json.Nodes.JsonNode.Parse(result.Stdout)!.AsObject();
        Assert.Empty(json["upgraded"]!.AsArray());
        Assert.Empty(json["unchanged"]!.AsArray());
        Assert.Empty(json["added"]!.AsArray());
        Assert.Contains("src/lib/components/blocks/FixtureCore.svelte", json["locallyModified"]!.AsArray().Select(node => node!.GetValue<string>()));
    }

    /// <summary>Upgrade of a named item installs a file that is missing on disk and records its base hash.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade installs a missing file of the named item")]
    public void UpgradeInstallsMissingFileOfNamedItem()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");

        var result = RunRegistry(home, "upgrade", "litespec-fixture-core", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("added\tsrc/lib/components/blocks/FixtureCore.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.True(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte")));
        Assert.Contains(Sha256Hex(Path.Combine(home.Path, "registry", "blocks", "FixtureCore.svelte")), File.ReadAllText(LockPathOf(consumer.Path)), StringComparison.Ordinal);
    }

    /// <summary>Upgrading an unknown UI Registry item is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrading an unknown UI Registry item is a usage error")]
    public void UpgradeUnknownItemIsAUsageError()
    {
        var result = TestCli.Run("ui", "registry", "upgrade", "no-such-block");

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown UI Registry item 'no-such-block'.", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Upgrade without a name and with no lock file records nothing to upgrade and writes no lock file.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade with no lock file reports nothing to upgrade")]
    public void UpgradeWithNoLockfileReportsNothingToUpgrade()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "upgrade", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("nothing to upgrade", result.Stdout, StringComparison.Ordinal);
        Assert.False(File.Exists(LockPathOf(consumer.Path)));
    }

    /// <summary>Upgrade of a core item whose closure reaches an extension item the project does not select is refused before any file is written, matching add.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade of a closure reaching an unselected extension item is refused before writing")]
    public void UpgradeClosureReachingUnselectedExtensionItemIsRefused()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");

        var result = RunRegistry(home, "upgrade", "litespec-fixture-bad", "--root", consumer.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("litespec-fixture-ext", result.Stderr, StringComparison.Ordinal);
        Assert.Contains("fixture-ext", result.Stderr, StringComparison.Ordinal);
        Assert.Contains("docs/ext/fixture-ext.md", result.Stderr, StringComparison.Ordinal);
        Assert.Contains("selectedExtensions", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureBad.svelte")));
        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte")));
        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureExt.svelte")));
        Assert.False(File.Exists(LockPathOf(consumer.Path)));
    }

    /// <summary>Upgrade of a core item whose closure reaches an extension item installs every file in the closure once the project selects its extension.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade of a closure reaching a selected extension item installs the whole closure")]
    public void UpgradeClosureReachingSelectedExtensionItemInstallsWholeClosure()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        SelectExtension(consumer, "fixture-ext");

        var result = RunRegistry(home, "upgrade", "litespec-fixture-bad", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureBad.svelte")));
        Assert.True(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureExt.svelte")));
        Assert.True(File.Exists(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte")));
    }

    /// <summary>Writes a consumer project file with the given text.</summary>
    /// <param name="consumer">The consumer folder.</param>
    /// <param name="project">The project file text.</param>
    static void WriteProjectFile(TempFolder consumer, string project)
    {
        Directory.CreateDirectory(Path.Combine(consumer.Path, ".litespec"));
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec", "project.yaml"), project);
    }

    /// <summary>List accepts --root and prints the UI Registry items of this release.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "list accepts --root")]
    public void ListAcceptsRoot()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "list", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("litespec-data-table", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Show accepts --root and prints one UI Registry item's usage contract and provenance.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "show accepts --root")]
    public void ShowAcceptsRoot()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "show", "litespec-data-table", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Regions: results", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>In a monorepo layout, add writes the copied files under the declared Svelte frontend folder and keeps the lock file at the consumer root.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
    [Fact(DisplayName = "add in a monorepo writes under the declared Svelte frontend and locks at the root")]
    public void AddInMonorepoWritesUnderDeclaredFrontend()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        WriteProjectFile(consumer, "frontends:\n- name: web\n  path: apps/web\n  platform: svelte\n");

        var result = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(At(consumer.Path, "apps/web/src/lib/components/blocks/StatusBadge.svelte")));
        Assert.False(File.Exists(At(consumer.Path, "src/lib/components/blocks/StatusBadge.svelte")));
        Assert.True(File.Exists(LockPathOf(consumer.Path)));
        Assert.Contains("litespec-status-badge:", File.ReadAllText(LockPathOf(consumer.Path)), StringComparison.Ordinal);
    }

    /// <summary>When the project file declares no Svelte frontend, add falls back to the consumer root.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
    [Fact(DisplayName = "add falls back to the consumer root when no Svelte frontend is declared")]
    public void AddFallsBackToRootWhenNoFrontendDeclared()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        WriteProjectFile(consumer, "selectedExtensions: []\n");

        var result = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(At(consumer.Path, "src/lib/components/blocks/StatusBadge.svelte")));
        Assert.True(File.Exists(LockPathOf(consumer.Path)));
    }

    /// <summary>With several Svelte frontends, --frontend selects the named frontend; without it, the first declared frontend receives the files.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
    [Fact(DisplayName = "--frontend selects the named Svelte frontend")]
    public void FrontendFlagSelectsTheNamedFrontend()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        WriteProjectFile(
            consumer,
            "frontends:\n- name: web\n  path: apps/web\n  platform: svelte\n- name: admin\n  path: apps/admin\n  platform: svelte\n");

        var byDefault = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path);
        Assert.Equal(0, byDefault.Status);
        Assert.True(File.Exists(At(consumer.Path, "apps/web/src/lib/components/blocks/StatusBadge.svelte")));

        var named = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path, "--frontend", "admin");
        Assert.Equal(0, named.Status);
        Assert.True(File.Exists(At(consumer.Path, "apps/admin/src/lib/components/blocks/StatusBadge.svelte")));
    }

    /// <summary>Naming a frontend the project does not declare is a usage error and writes nothing.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "an unknown --frontend name is a usage error")]
    public void UnknownFrontendIsAUsageError()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        WriteProjectFile(consumer, "frontends:\n- name: web\n  path: apps/web\n  platform: svelte\n");

        var result = TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path, "--frontend", "nope");

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown frontend 'nope'.", result.Stderr, StringComparison.Ordinal);
        Assert.False(File.Exists(At(consumer.Path, "apps/web/src/lib/components/blocks/StatusBadge.svelte")));
    }

    /// <summary>In a monorepo layout, add reads package.json and the ui primitives folder from the declared Svelte frontend folder.</summary>
    /// <proves>litespec/packs/svelte/ui-package#install-ui-registry-items-as-editable-source</proves>
    [Fact(DisplayName = "add in a monorepo reads package.json and primitives from the Svelte frontend")]
    public void AddInMonorepoReadsFrontendPackageJsonAndPrimitives()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        WriteProjectFile(consumer, "frontends:\n- name: web\n  path: apps/web\n  platform: svelte\n");
        Directory.CreateDirectory(At(consumer.Path, "apps/web/src/lib/components/ui/button"));
        File.WriteAllText(
            At(consumer.Path, "apps/web/package.json"),
            """{ "devDependencies": { "@lucide/svelte": "1.0.0" } }""");

        var result = TestCli.Run("ui", "registry", "add", "litespec-date-input", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(At(consumer.Path, "apps/web/src/lib/components/blocks/DateInput.svelte")));
        Assert.DoesNotContain("needs primitive button", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("needs primitive popover", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("needs package @lucide/svelte", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("needs package @internationalized/date", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>In a monorepo layout, diff compares the files under the declared Svelte frontend folder.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff in a monorepo compares files under the Svelte frontend")]
    public void DiffInMonorepoComparesFrontendFiles()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        WriteProjectFile(consumer, "frontends:\n- name: web\n  path: apps/web\n  platform: svelte\n");
        Assert.Equal(0, TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path).Status);
        var target = At(consumer.Path, "apps/web/src/lib/components/blocks/StatusBadge.svelte");

        var same = TestCli.Run("ui", "registry", "diff", "litespec-status-badge", "--root", consumer.Path);
        Assert.Equal(0, same.Status);
        Assert.Contains("same", same.Stdout, StringComparison.Ordinal);

        File.AppendAllText(target, "<!-- local edit -->\n");
        var different = TestCli.Run("ui", "registry", "diff", "litespec-status-badge", "--root", consumer.Path);
        Assert.Equal(1, different.Status);
        Assert.Contains("different", different.Stdout, StringComparison.Ordinal);
    }

    /// <summary>In a monorepo layout, upgrade restores a missing file under the declared Svelte frontend folder and keeps the lock file at the consumer root.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "upgrade in a monorepo restores a missing file under the Svelte frontend")]
    public void UpgradeInMonorepoRestoresMissingFrontendFile()
    {
        using var consumer = TestCli.Temp("registry-consumer");
        WriteProjectFile(consumer, "frontends:\n- name: web\n  path: apps/web\n  platform: svelte\n");
        Assert.Equal(0, TestCli.Run("ui", "registry", "add", "litespec-status-badge", "--root", consumer.Path).Status);
        var target = At(consumer.Path, "apps/web/src/lib/components/blocks/StatusBadge.svelte");
        File.Delete(target);

        var result = TestCli.Run("ui", "registry", "upgrade", "litespec-status-badge", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("added\tsrc/lib/components/blocks/StatusBadge.svelte", result.Stdout, StringComparison.Ordinal);
        Assert.True(File.Exists(target));
        Assert.True(File.Exists(LockPathOf(consumer.Path)));
    }

    /// <summary>Diff without a name compares only the items the lock file records; diff with --all also compares items that were never added.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff without a name checks only recorded items; --all checks the full catalog")]
    public void DiffWithoutNameChecksOnlyRecordedItems()
    {
        using var home = ExtensionRelease();
        using var consumer = TestCli.Temp("registry-extension-consumer");
        Assert.Equal(0, RunRegistry(home, "add", "litespec-fixture-core", "--root", consumer.Path).Status);

        var recorded = RunRegistry(home, "diff", "--root", consumer.Path);
        Assert.Equal(0, recorded.Status);
        Assert.Contains("same\tsrc/lib/components/blocks/FixtureCore.svelte", recorded.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("FixtureBad.svelte", recorded.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("FixtureExt.svelte", recorded.Stdout, StringComparison.Ordinal);

        var all = RunRegistry(home, "diff", "--all", "--root", consumer.Path);
        Assert.Equal(1, all.Status);
        Assert.Contains("same\tsrc/lib/components/blocks/FixtureCore.svelte", all.Stdout, StringComparison.Ordinal);
        Assert.Contains("missing\tsrc/lib/components/blocks/FixtureBad.svelte", all.Stdout, StringComparison.Ordinal);

        File.AppendAllText(At(consumer.Path, "src/lib/components/blocks/FixtureCore.svelte"), "<!-- local edit -->\n");
        var drifted = RunRegistry(home, "diff", "--root", consumer.Path);
        Assert.Equal(1, drifted.Status);
        Assert.Contains("different\tsrc/lib/components/blocks/FixtureCore.svelte", drifted.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Diff without a name and with no lock file records nothing to compare and exits zero, matching upgrade.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff without a name and no lock file reports nothing to compare")]
    public void DiffWithoutNameAndNoLockfileReportsNothingToCompare()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "diff", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("No UI Registry items are recorded", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("nothing to compare", result.Stdout, StringComparison.Ordinal);

        var json = TestCli.Run("ui", "registry", "diff", "--root", consumer.Path, "--format", "json");

        Assert.Equal(0, json.Status);
        Assert.Equal("[]", json.Stdout.Trim());
    }

    /// <summary>Diff with both an item name and --all is a usage error.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact(DisplayName = "diff with a name and --all is a usage error")]
    public void DiffWithNameAndAllIsAUsageError()
    {
        using var consumer = TestCli.Temp("registry-consumer");

        var result = TestCli.Run("ui", "registry", "diff", "litespec-status-badge", "--all", "--root", consumer.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("takes either an item name or --all, not both", result.Stderr, StringComparison.Ordinal);
    }
}
