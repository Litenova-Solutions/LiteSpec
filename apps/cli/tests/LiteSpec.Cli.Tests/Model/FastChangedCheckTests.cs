using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>
///     Proves the fast changed-files check: a build given its changed files computes the
///     affected modules before parsing backend source, so unaffected modules' files never
///     parse, a shared or root changed file falls back to the full parse, and scoped
///     findings cache under <c>findings-cache-v6</c> keyed by the changed-file signature.
/// </summary>
public sealed class FastChangedCheckTests
{
    /// <summary>The lending job source file of the large fixture, as a full path under one prepared root.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The full path of the nightly due scan job source file.</returns>
    static string LendingJobSource(string root) =>
        Path.Join(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Jobs", "NightlyDueScan", "NightlyDueScanJob.cs");

    /// <summary>Writes a catalog module source file the full read parses, so a scoped build proves its absence.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The full path of the written catalog source file.</returns>
    static string WriteCatalogSource(string root)
    {
        var projectYaml = Path.Join(root, ".litespec", "project.yaml");
        var yaml = File.ReadAllText(projectYaml).Replace(
            "modules: apps/api/src/Modules/Library.Lending",
            "modules:\n    - apps/api/src/Modules/Library.Lending\n    - apps/api/src/Modules/Library.Catalog",
            StringComparison.Ordinal);
        File.WriteAllText(projectYaml, yaml);

        var projectRoot = Path.Join(root, "apps", "api", "src", "Modules", "Library.Catalog");
        var folder = Path.Join(projectRoot, "Application", "Jobs", "SweepCopies");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Join(projectRoot, "Library.Catalog.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        var file = Path.Join(folder, "SweepCopiesJob.cs");
        File.WriteAllText(file, "public sealed class SweepCopiesJob\n{\n}\n");

        return file;
    }

    /// <summary>Whether the model's parsed trees hold the file, comparing full paths.</summary>
    /// <param name="model">The built project model whose trees are read.</param>
    /// <param name="file">The file path to test.</param>
    /// <returns>True when the file was parsed into the model.</returns>
    static bool ParsedInto(ProjectModel model, string file) =>
        model.SourceTrees.Keys.Any(key => string.Equals(Path.GetFullPath(key), Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase));

    /// <summary>A scoped build parses only the changed module's files: the unaffected catalog file never enters the trees.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void ScopedBuildSkipsUnaffectedModuleFiles()
    {
        using var fixture = ModelFixture.Prepare("large");
        var catalogFile = WriteCatalogSource(fixture.Path);
        var lendingFile = LendingJobSource(fixture.Path);

        var full = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));

        Assert.True(ParsedInto(full, catalogFile), "the full build parses the catalog file");
        Assert.True(ParsedInto(full, lendingFile), "the full build parses the lending file");

        var scoped = ModelBuilder.Build(
            ConsumerConfig.Load(fixture.Path),
            changedFiles: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { lendingFile });

        Assert.True(ParsedInto(scoped, lendingFile), "the scoped build parses the changed lending file");
        Assert.False(ParsedInto(scoped, catalogFile), "the scoped build never parses the unaffected catalog file");
        Assert.Contains(
            ModelBuilder.ChangedFilesOf(scoped)!,
            file => string.Equals(Path.GetFullPath(file), Path.GetFullPath(lendingFile), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(ModelBuilder.ScopedModulesOf(scoped)!, module => string.Equals(module, "lending", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A shared or root changed file falls back to the full parse, so every module's files parse again.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void SharedChangedFileFallsBackToFullParse()
    {
        using var fixture = ModelFixture.Prepare("large");
        var catalogFile = WriteCatalogSource(fixture.Path);
        var rootFile = Path.Join(fixture.Path, "Directory.Build.props");

        var model = ModelBuilder.Build(
            ConsumerConfig.Load(fixture.Path),
            changedFiles: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rootFile });

        Assert.True(ParsedInto(model, catalogFile), "the fallback build parses the catalog file again");
        Assert.True(ParsedInto(model, LendingJobSource(fixture.Path)), "the fallback build parses the lending file");
    }

    /// <summary>A scoped check caches and reuses its findings under findings-cache-v6, keyed by the changed signature; a full check keys separately, so it never reuses the scoped entry and caches under its own key instead.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void ScopedCheckUsesFindingsCacheV6()
    {
        using var fixture = ModelFixture.Prepare("small");
        var lendingFile = Directory.EnumerateFiles(
            Path.Join(fixture.Path, "apps", "api", "src", "Modules", "Library.Lending"),
            "*.cs",
            SearchOption.AllDirectories).First();
        HashSet<string> Changed() => new(StringComparer.OrdinalIgnoreCase) { lendingFile };

        Assert.Equal("findings-cache-v6", Checker.FindingsCacheVersion);

        var firstModel = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path), changedFiles: Changed());
        var (firstFindings, firstCovered) = Checker.Check(firstModel);

        Assert.Equal(0, ModelBuilder.CacheStatsOf(firstModel).FindingsCacheHits);
        Assert.Equal(1, ModelBuilder.CacheStatsOf(firstModel).FindingsCacheWrites);

        var secondModel = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path), changedFiles: Changed());
        var (secondFindings, secondCovered) = Checker.Check(secondModel);

        Assert.Equal(1, ModelBuilder.CacheStatsOf(secondModel).FindingsCacheHits);
        Assert.Equal(
            firstFindings.Select(finding => $"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Subject}|{finding.Message}"),
            secondFindings.Select(finding => $"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Subject}|{finding.Message}"));
        Assert.Equal(firstCovered.Count, secondCovered.Count);

        var fullModel = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        var (fullFindings, _) = Checker.Check(fullModel);

        Assert.Equal(0, ModelBuilder.CacheStatsOf(fullModel).FindingsCacheHits);
        Assert.Equal(1, ModelBuilder.CacheStatsOf(fullModel).FindingsCacheWrites);

        var secondFullModel = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        var (secondFullFindings, _) = Checker.Check(secondFullModel);

        Assert.Equal(1, ModelBuilder.CacheStatsOf(secondFullModel).FindingsCacheHits);
        Assert.Equal(
            fullFindings.Select(finding => $"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Subject}|{finding.Message}"),
            secondFullFindings.Select(finding => $"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Subject}|{finding.Message}"));
    }
}
