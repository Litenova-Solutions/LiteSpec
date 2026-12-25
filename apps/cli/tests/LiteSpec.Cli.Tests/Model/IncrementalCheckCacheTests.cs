using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>
///     Proves incremental checking: a check scoped by changed files or by one module
///     re-evaluates only the affected modules and their direct contract dependents, and
///     unchanged record files load as parsed records from the one combined record cache,
///     unchanged source files reuse their in-process syntax trees, and an unchanged
///     frontend loads its stored screen read from the one screens cache file, with every
///     file hash decided by the stat-and-hash manifest under <c>.litespec/.cache/</c>
///     instead of per-file cache copies, while scoped and full findings each load only
///     from their own key when every check input is unchanged.
/// </summary>
public sealed class IncrementalCheckCacheTests
{
    /// <summary>The lending aggregate record file of the large fixture, as a full path under one prepared root.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The full path of the loans aggregate record file.</returns>
    static string LendingAggregateFile(string root) =>
        Path.Join(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");

    /// <summary>The lending job source file of the large fixture, as a full path under one prepared root.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The full path of the nightly due scan job source file.</returns>
    static string LendingJobSource(string root) =>
        Path.Join(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Jobs", "NightlyDueScan", "NightlyDueScanJob.cs");

    /// <summary>Declares the catalog module with one record file the reader refuses, so it reports a finding of its own.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    static void WriteCatalogWithBrokenFile(string root)
    {
        TestRecords.Write(root, ".litespec/behavior/modules/catalog/module.yaml", """
            {
              "type": "module",
              "id": "module/catalog",
              "title": "Catalog",
              "dependsOn": [],
              "covers": ["The catalog lists every copy for readers."],
              "excludes": ["The catalog tracks no loans."]
            }
            """);

        var broken = Path.Join(root, ".litespec", "behavior", "modules", "catalog", "jobs", "sweep", "sweep.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(broken)!);
        File.WriteAllText(broken, "---\ntype: job\nid: job/catalog.sweep\ntitle: Sweep\n---\n");
    }

    /// <summary>Declares the catalog module with a job that runs a lending use case, so catalog directly cites lending.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    static void WriteCatalogCitingLending(string root)
    {
        TestRecords.Write(root, ".litespec/behavior/modules/catalog/module.yaml", """
            {
              "type": "module",
              "id": "module/catalog",
              "title": "Catalog",
              "dependsOn": [],
              "covers": ["The catalog lists every copy for readers."],
              "excludes": ["The catalog tracks no loans."]
            }
            """);

        TestRecords.Write(root, ".litespec/behavior/modules/catalog/jobs/sweep-copies/sweep-copies.yaml", """
            {
              "type": "job",
              "id": "job/catalog.sweep-copies",
              "title": "Sweep copies",
              "kind": "scheduled",
              "runs": ["use-case/lending.place-hold"]
            }
            """);
    }

    /// <summary>Declares the catalog module with a job that writes a lending aggregate, so catalog directly cites lending through writes.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    static void WriteCatalogCitingByWrites(string root)
    {
        TestRecords.Write(root, ".litespec/behavior/modules/catalog/module.yaml", """
            {
              "type": "module",
              "id": "module/catalog",
              "title": "Catalog",
              "dependsOn": [],
              "covers": ["The catalog lists every copy for readers."],
              "excludes": ["The catalog tracks no loans."]
            }
            """);

        TestRecords.Write(root, ".litespec/behavior/modules/catalog/jobs/restock/restock.yaml", """
            {
              "type": "job",
              "id": "job/catalog.restock",
              "title": "Restock",
              "kind": "scheduled",
              "writes": ["aggregate/lending.loan"]
            }
            """);
    }

    /// <summary>Declares the archive module with a job that governs a lending aggregate, so archive directly cites lending through governs.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    static void WriteArchiveGoverningLending(string root)
    {
        TestRecords.Write(root, ".litespec/behavior/modules/archive/module.yaml", """
            {
              "type": "module",
              "id": "module/archive",
              "title": "Archive",
              "dependsOn": [],
              "covers": ["The archive keeps every retired copy."],
              "excludes": ["The archive lends no copy."]
            }
            """);

        TestRecords.Write(root, ".litespec/behavior/modules/archive/jobs/purge/purge.yaml", """
            {
              "type": "job",
              "id": "job/archive.purge",
              "title": "Purge",
              "kind": "scheduled",
              "governs": ["aggregate/lending.loan"]
            }
            """);
    }

    /// <summary>The module one file path names through its own segments alone: the folder after a modules segment, or the folder after a Modules segment without its Library prefix.</summary>
    /// <param name="path">The finding path to read.</param>
    /// <returns>The module name the path names, or null when no segment names one.</returns>
    static string? PathModule(string path)
    {
        var segments = path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);

        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index] == "modules")
            {
                return segments[index + 1];
            }
        }

        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index] == "Modules")
            {
                var folder = segments[index + 1];

                return folder.StartsWith("Library.", StringComparison.Ordinal) ? folder["Library.".Length..] : folder;
            }
        }

        return null;
    }

    /// <summary>The module one finding belongs to, computed here from the finding subject and path alone, without the production scope filter.</summary>
    /// <param name="model">The full model resolving the finding subject.</param>
    /// <param name="finding">The finding to attribute.</param>
    /// <returns>The module name, or null when no subject or path folder names one.</returns>
    static string? FindingModule(ProjectModel model, Finding finding)
    {
        if (finding.Subject is not null
            && model.ById.TryGetValue(Identifiers.BaseId(finding.Subject), out var subject)
            && subject.Module is { Length: > 0 } module)
        {
            return module;
        }

        return PathModule(finding.Path);
    }

    /// <summary>
    ///     The finding keys a scoped run must report, computed here without the production scope
    ///     filter: a finding on a changed file, a finding whose module sits in the scope, and a
    ///     finding no module or subject attributes to any module.
    /// </summary>
    /// <param name="model">The full model resolving finding subjects.</param>
    /// <param name="findings">The full-run findings to filter.</param>
    /// <param name="scope">The scoped module names.</param>
    /// <param name="changedFiles">The changed file paths of the scoped run.</param>
    /// <returns>The expected finding identity keys.</returns>
    static HashSet<string> ExpectedScopedKeys(ProjectModel model, IEnumerable<Finding> findings, HashSet<string> scope, IReadOnlyCollection<string> changedFiles)
    {
        bool OnChangedFile(string file) =>
            file.Length > 0 && changedFiles.Any(changed => string.Equals(Path.GetFullPath(changed), Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase));

        var expected = new HashSet<string>(StringComparer.Ordinal);

        foreach (var finding in findings)
        {
            var subjectFile = finding.Subject is not null
                && model.ById.TryGetValue(Identifiers.BaseId(finding.Subject), out var subject)
                    ? subject.File
                    : "";

            if (OnChangedFile(finding.Path) || OnChangedFile(subjectFile))
            {
                expected.Add($"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Subject}|{finding.Message}");
                continue;
            }

            var module = FindingModule(model, finding);

            if (module is null || HasModule(scope, module))
            {
                expected.Add($"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Subject}|{finding.Message}");
            }
        }

        return expected;
    }

    /// <summary>Runs one scoped check over a freshly built model with the given changed files.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    /// <param name="changedFiles">The changed file paths scoping the check.</param>
    /// <returns>The built model and its scoped check result.</returns>
    static (ProjectModel Model, IReadOnlyList<Finding> Findings, IReadOnlyList<Finding> Covered) RunScopedCheck(string root, params string[] changedFiles)
    {
        var model = ModelBuilder.Build(ConsumerConfig.Load(root));
        ModelBuilder.SetChangedFiles(model, changedFiles.ToHashSet(StringComparer.OrdinalIgnoreCase));
        var (findings, covered) = Checker.Check(model);

        return (model, findings, covered);
    }

    /// <summary>Roots one root-relative model file path under the fixture root.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    /// <param name="file">The file path the model recorded.</param>
    /// <returns>The full file path.</returns>
    static string RootedPath(string root, string file) =>
        Path.IsPathRooted(file) ? file : Path.Join(root, file);

    /// <summary>The identity keys of one findings list, for comparing two runs finding by finding.</summary>
    /// <param name="findings">The findings to key.</param>
    /// <returns>The finding identity keys.</returns>
    static HashSet<string> Keys(IEnumerable<Finding> findings) =>
        findings
            .Select(finding => $"{finding.Code}|{finding.Path}|{finding.Line}|{finding.Subject}|{finding.Message}")
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>Whether the scoped modules hold one module under any spelling of its name.</summary>
    /// <param name="scope">The scoped module names.</param>
    /// <param name="module">The module name to find.</param>
    /// <returns>True when the scope holds the module.</returns>
    static bool HasModule(HashSet<string> scope, string module) =>
        scope.Any(candidate => ModelOptions.ModuleMatches(candidate, module));

    /// <summary>A changed lending record scopes the check to lending and to catalog, whose job directly cites a lending use case.</summary>
    [Fact]
    public void ChangedFileScopesToItsModuleAndDirectDependents()
    {
        using var fixture = ModelFixture.Prepare("large");
        WriteCatalogCitingLending(fixture.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        ModelBuilder.SetChangedFiles(
            model,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LendingAggregateFile(fixture.Path) });

        var scope = ModelBuilder.ScopedModulesOf(model);

        Assert.NotNull(scope);
        Assert.True(HasModule(scope!, "lending"));
        Assert.True(HasModule(scope!, "catalog"));
    }

    /// <summary>A module filter scopes the check to that module and to catalog, whose job directly cites a lending use case.</summary>
    [Fact]
    public void ModuleFilterScopesToThatModuleAndDirectDependents()
    {
        using var fixture = ModelFixture.Prepare("large");
        WriteCatalogCitingLending(fixture.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path), "lending");

        var scope = ModelBuilder.ScopedModulesOf(model);

        Assert.NotNull(scope);
        Assert.True(HasModule(scope!, "lending"));
        Assert.True(HasModule(scope!, "catalog"));
    }

    /// <summary>
    ///     A check scoped to a changed lending file reports the lending finding a full run
    ///     reports, holds no catalog finding, and matches the full run's findings scoped to
    ///     the same modules exactly.
    /// </summary>
    [Fact]
    public void ScopedCheckReportsOnlyAffectedScopeFindingsIdenticalToFullRun()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");
        WriteCatalogWithBrokenFile(fixture.Path);

        var fullModel = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        var (fullFindings, _) = Checker.Check(fullModel);
        Assert.Contains(fullFindings, finding => finding.Code == "paging-undeclared");
        Assert.Contains(fullFindings, finding => finding.Code == "record-invalid");

        var scopedModel = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        ModelBuilder.SetChangedFiles(
            scopedModel,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LendingAggregateFile(fixture.Path) });
        var scope = ModelBuilder.ScopedModulesOf(scopedModel);
        Assert.NotNull(scope);
        var (scopedFindings, _) = Checker.Check(scopedModel);

        Assert.Contains(scopedFindings, finding => finding.Code == "paging-undeclared");
        Assert.DoesNotContain(scopedFindings, finding => finding.Code == "record-invalid");

        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LendingAggregateFile(fixture.Path) };
        var expected = ExpectedScopedKeys(fullModel, fullFindings, scope!, changedFiles);
        Assert.Equal(expected, Keys(scopedFindings));
    }

    /// <summary>
    ///     The first scoped check stores its findings in the cache and a second scoped check
    ///     over unchanged inputs loads them without re-running the checks, with identical
    ///     standing and covered findings.
    /// </summary>
    [Fact]
    public void ScopedCheckLoadsFindingsFromCacheWhenInputsUnchanged()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");

        var firstModel = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        ModelBuilder.SetChangedFiles(
            firstModel,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LendingAggregateFile(fixture.Path) });
        var first = Checker.Check(firstModel);

        Assert.Equal(0, ModelBuilder.CacheStatsOf(firstModel).FindingsCacheHits);
        Assert.True(ModelBuilder.CacheStatsOf(firstModel).FindingsCacheWrites > 0);

        var secondModel = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        ModelBuilder.SetChangedFiles(
            secondModel,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LendingAggregateFile(fixture.Path) });
        var second = Checker.Check(secondModel);

        Assert.True(ModelBuilder.CacheStatsOf(secondModel).FindingsCacheHits > 0);
        Assert.Equal(Keys(first.Findings), Keys(second.Findings));
        Assert.Equal(Keys(first.Covered), Keys(second.Covered));
    }

    /// <summary>
    ///     A build stores the combined parsed records, the one stat-and-hash manifest and the
    ///     one screens file under <c>.litespec/.cache/</c> (never per-file record or syntax
    ///     copies), the next build loads every unchanged record, syntax tree and screen read
    ///     without parsing any record file or spawning the frontend reader again, and a
    ///     changed record file no longer matches its cached summary.
    /// </summary>
    [Fact]
    public void RecordAndSyntaxSummariesLoadFromCacheByContentHash()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var recordFile = LendingAggregateFile(root);
        var sourceFile = LendingJobSource(root);

        var cacheDirectory = Path.Join(root, ".litespec", ".cache");
        var seededRecords = CountCacheFiles(Path.Join(cacheDirectory, "records"));
        var seededSyntax = CountCacheFiles(Path.Join(cacheDirectory, "syntax"));

        static int CountCacheFiles(string directory) =>
            Directory.Exists(directory) ? Directory.EnumerateFiles(directory).Count() : 0;

        var first = ModelBuilder.Build(ConsumerConfig.Load(root), collectTimings: true);
        var firstRecords = first.Records
            .Select(record => $"{record.Id}|{record.Type}|{record.Line}|{record.Raw.GetRawText()}")
            .ToList();
        Assert.True(ModelBuilder.CacheStatsOf(first).RecordsParsedFiles > 0);

        Assert.True(ModelBuilder.TryGetCachedRecordSummary(root, recordFile, out var recordIds));
        Assert.Contains("aggregate/lending.loan", recordIds);
        Assert.True(ModelBuilder.TryGetCachedSyntaxSummary(root, sourceFile, out var typeNames));
        Assert.Contains("NightlyDueScanJob", typeNames);
        Assert.True(ModelBuilder.TryGetCachedSyntaxTree(root, sourceFile, out var cachedTree));
        IReadOnlyList<string> cachedTypeNames = cachedTree!.GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<TypeDeclarationSyntax>().Select(type => type.Identifier.Text).ToList();
        Assert.Contains("NightlyDueScanJob", cachedTypeNames);

        Assert.Equal(1, ModelBuilder.CacheStatsOf(first).ScreenCacheWrites);
        Assert.True(File.Exists(Path.Join(cacheDirectory, "file-index.json")));
        Assert.True(File.Exists(Path.Join(cacheDirectory, "screens.json")));

        // The fixture ships seeded per-file cache copies; a build must not add
        // any new ones now that only the combined caches and the manifest write.
        Assert.Equal(seededRecords, CountCacheFiles(Path.Join(cacheDirectory, "records")));
        Assert.Equal(seededSyntax, CountCacheFiles(Path.Join(cacheDirectory, "syntax")));

        var second = ModelBuilder.Build(ConsumerConfig.Load(root), collectTimings: true);
        var stats = ModelBuilder.CacheStatsOf(second);
        Assert.Equal(0, stats.RecordsParsedFiles);
        Assert.True(stats.RecordCacheHits > 0);
        Assert.True(stats.SyntaxCacheHits > 0);
        Assert.True(stats.ScreenCacheHits > 0);
        Assert.Equal(
            firstRecords,
            second.Records.Select(record => $"{record.Id}|{record.Type}|{record.Line}|{record.Raw.GetRawText()}").ToList());

        var coldMs = ModelBuilder.TimingsOf(first).RecordsMs;
        var warmMs = ModelBuilder.TimingsOf(second).RecordsMs;
        Assert.True(
            warmMs <= coldMs + 500,
            $"Warm records phase took {warmMs}ms against {coldMs}ms cold; the warm build must load from the cache instead of parsing.");

        File.AppendAllText(recordFile, "\n# changed after the summary was stored\n");
        Assert.False(ModelBuilder.TryGetCachedRecordSummary(root, recordFile, out _));
    }

    /// <summary>A changed lending record scopes the check to catalog through writes and to archive through governs, not only through runs.</summary>
    [Fact]
    public void ChangedFileScopesToDependentsThroughWritesAndGoverns()
    {
        using var fixture = ModelFixture.Prepare("large");
        WriteCatalogCitingByWrites(fixture.Path);
        WriteArchiveGoverningLending(fixture.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        ModelBuilder.SetChangedFiles(
            model,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LendingAggregateFile(fixture.Path) });

        var scope = ModelBuilder.ScopedModulesOf(model);

        Assert.NotNull(scope);
        Assert.True(HasModule(scope!, "lending"));
        Assert.True(HasModule(scope!, "catalog"));
        Assert.True(HasModule(scope!, "archive"));
    }

    /// <summary>A finding on the project file or the manifest belongs to every scope, while a finding on another module's record file does not.</summary>
    [Fact]
    public void GlobalFindingsBelongToEveryScope()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var model = ModelBuilder.Build(ConsumerConfig.Load(root));
        var scope = new HashSet<string>(StringComparer.Ordinal) { "lending" };

        var projectFinding = new Finding(
            "reader-missing",
            "The project file could not be read.",
            Path.Join(root, ".litespec", "project.yaml"),
            1,
            null);
        var manifestFinding = new Finding(
            "reader-missing",
            "The LiteSpec manifest could not be read.",
            Path.Join(root, "litespec.manifest.yaml"),
            1,
            null);
        var catalogFinding = new Finding(
            "record-invalid",
            "The catalog record could not be read.",
            Path.Join(root, ".litespec", "behavior", "modules", "catalog", "module.yaml"),
            1,
            null);
        var lendingFinding = new Finding(
            "record-invalid",
            "The lending record could not be read.",
            LendingAggregateFile(root),
            1,
            null);

        Assert.True(ModelBuilder.InScope(model, projectFinding, scope));
        Assert.True(ModelBuilder.InScope(model, manifestFinding, scope));
        Assert.True(ModelBuilder.InScope(model, lendingFinding, scope));
        Assert.False(ModelBuilder.InScope(model, catalogFinding, scope));
    }

    /// <summary>Editing the proof ledger or a screen file misses the findings cache, so a scoped run never returns findings stored before those inputs changed.</summary>
    [Fact]
    public void ScopedFindingsCacheMissesWhenLedgerOrScreenInputChanges()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");
        var root = fixture.Path;
        var changed = LendingAggregateFile(root);

        var first = RunScopedCheck(root, changed);
        Assert.Equal(0, ModelBuilder.CacheStatsOf(first.Model).FindingsCacheHits);

        var second = RunScopedCheck(root, changed);
        Assert.True(ModelBuilder.CacheStatsOf(second.Model).FindingsCacheHits > 0);

        var ledger = Path.Join(root, ".litespec", "proof", "proofs.json");
        Directory.CreateDirectory(Path.GetDirectoryName(ledger)!);
        File.WriteAllText(ledger, "{\"scenario/example.paid\":{\"commit\":\"abc123\",\"outcome\":\"Passed\",\"run\":\"run-1\",\"treeHash\":\"tree-1\"}}\n");

        var third = RunScopedCheck(root, changed);
        Assert.Equal(0, ModelBuilder.CacheStatsOf(third.Model).FindingsCacheHits);

        Assert.NotEmpty(third.Model.Screens);
        File.AppendAllText(RootedPath(root, third.Model.Screens[0].File), "\n");

        var fourth = RunScopedCheck(root, changed);
        Assert.Equal(0, ModelBuilder.CacheStatsOf(fourth.Model).FindingsCacheHits);
    }

    /// <summary>Editing a changed file that is no record or backend file misses the findings cache by content hash, not by changed-file name alone.</summary>
    [Fact]
    public void ScopedFindingsCacheMissesWhenChangedFileContentChanges()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");
        var root = fixture.Path;

        var probe = ModelBuilder.Build(ConsumerConfig.Load(root));
        Assert.NotEmpty(probe.Screens);
        var screenFile = RootedPath(root, probe.Screens[0].File);
        var changed = new[] { LendingAggregateFile(root), screenFile };

        var first = RunScopedCheck(root, changed);
        Assert.Equal(0, ModelBuilder.CacheStatsOf(first.Model).FindingsCacheHits);

        var second = RunScopedCheck(root, changed);
        Assert.True(ModelBuilder.CacheStatsOf(second.Model).FindingsCacheHits > 0);

        File.AppendAllText(screenFile, "\n");

        var third = RunScopedCheck(root, changed);
        Assert.Equal(0, ModelBuilder.CacheStatsOf(third.Model).FindingsCacheHits);
    }

    /// <summary>A full check stores its findings under the full-run key, so a second full check over unchanged inputs loads them and never reuses a scoped entry.</summary>
    [Fact]
    public void FullCheckLoadsFindingsFromCacheWhenInputsUnchanged()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");
        var root = fixture.Path;

        var scoped = RunScopedCheck(root, LendingAggregateFile(root));
        Assert.Equal(0, ModelBuilder.CacheStatsOf(scoped.Model).FindingsCacheHits);
        Assert.True(ModelBuilder.CacheStatsOf(scoped.Model).FindingsCacheWrites > 0);

        var firstModel = ModelBuilder.Build(ConsumerConfig.Load(root));
        var first = Checker.Check(firstModel);

        Assert.Equal(0, ModelBuilder.CacheStatsOf(firstModel).FindingsCacheHits);
        Assert.Equal(1, ModelBuilder.CacheStatsOf(firstModel).FindingsCacheWrites);

        var secondModel = ModelBuilder.Build(ConsumerConfig.Load(root));
        var second = Checker.Check(secondModel);

        Assert.Equal(1, ModelBuilder.CacheStatsOf(secondModel).FindingsCacheHits);
        Assert.Equal(Keys(first.Findings), Keys(second.Findings));
        Assert.Equal(Keys(first.Covered), Keys(second.Covered));
    }
}
