using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.PlanWaves;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.PlanWaves;

/// <summary>
///     Proves the <c>litespec plan</c> ledger generator: disjoint owned globs per wave,
///     topological wave order behind the foundation rows, findings repair slices, and
///     ledger text round-trip.
/// </summary>
public sealed class PlanLedgerGeneratorTests
{
    /// <summary>The model ledger of the small fixture holds disjoint owned globs per wave in topological wave order behind its foundation rows.</summary>
    [Fact]
    public void ModelLedgerIsDisjointAndTopological()
    {
        using var fixture = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        var plan = PlanWavesPlan.Build(model);

        Assert.NotEmpty(plan.Slices);

        var rows = PlanWavesPlan.BuildLedgerRows(model, plan, ".litespec/project.yaml");

        Assert.Null(PlanWavesPlan.ValidateLedgerRows(rows));
        AssertDisjointAndTopological(rows);
        Assert.Equal(plan.Slices.Count + plan.Frozen.Count, rows.Count);

        var foundationRows = rows.Where(row => row.Tier == "judge").ToList();
        Assert.Equal(plan.Frozen.Count, foundationRows.Count);
        Assert.All(foundationRows, row => Assert.Equal(1, row.Wave));
        Assert.All(
            rows.Where(row => row.Tier == "muse"),
            row => Assert.True(row.Wave >= 1 + (foundationRows.Count > 0 ? 1 : 0), $"Slice row '{row.Id}' in wave {row.Wave} does not sit behind the foundation rows."));
    }

    /// <summary>The rendered model ledger parses back to the same rows and renders to the same text.</summary>
    [Fact]
    public void LedgerTextRoundTrips()
    {
        using var fixture = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        var rows = PlanWavesPlan.BuildLedgerRows(model, PlanWavesPlan.Build(model), ".litespec/project.yaml");

        var text = PlanWavesPlan.RenderLedger(rows);
        var (parsed, error) = PlanWavesPlan.ParseLedger(text);

        Assert.Null(error);
        AssertRowsEqual(rows, parsed);
        Assert.Equal(text, PlanWavesPlan.RenderLedger(parsed));
    }

    /// <summary>Ledger parsing refuses a bad header, a short row, and owned globs that clash within one wave, and skips comments and blank lines.</summary>
    [Fact]
    public void ParseLedgerRefusesBadText()
    {
        var badHeader = PlanWavesPlan.ParseLedger("id\twave\nrow\t1\n");
        Assert.Contains("not the ledger header", badHeader.Error!, StringComparison.Ordinal);

        var fewColumns = PlanWavesPlan.ParseLedger(PlanWavesPlan.LedgerHeader + "\nrow\t1\tmuse\n");
        Assert.Contains("columns", fewColumns.Error!, StringComparison.Ordinal);

        var overlapping = PlanWavesPlan.ParseLedger(
            PlanWavesPlan.LedgerHeader
            + "\nfirst\t1\tjudge\ttodo\t-\tsource\tapps/**\tapps/**\tFirst row."
            + "\nsecond\t1\tmuse\ttodo\t-\tsource\tapps/shared/**\tapps/shared/**\tSecond row.\n");
        Assert.Contains("both own", overlapping.Error!, StringComparison.Ordinal);

        var commented = PlanWavesPlan.ParseLedger(
            PlanWavesPlan.LedgerHeader
            + "\n# Wave 1: foundation\n\nfirst\t1\tjudge\ttodo\t-\tsource\tapps/**\tapps/**\tFirst row.\n");
        Assert.Null(commented.Error);
        Assert.Single(commented.Rows);
    }

    /// <summary>Asserts owned globs are disjoint within every wave and every dependency sits in a strictly earlier wave.</summary>
    /// <param name="rows">The ledger rows to check.</param>
    static void AssertDisjointAndTopological(IReadOnlyList<PlanWavesPlan.LedgerRow> rows)
    {
        var byId = rows.ToDictionary(row => row.Id, StringComparer.Ordinal);
        Assert.Equal(rows.Count, byId.Count);

        foreach (var row in rows)
        {
            Assert.True(row.Wave >= 1, $"Row '{row.Id}' sits in wave {row.Wave}.");
            Assert.NotEmpty(row.Owns);
            Assert.Equal(row.Owns[0], row.Example);

            foreach (var dependency in row.Depends)
            {
                Assert.True(byId.TryGetValue(dependency, out var target), $"Row '{row.Id}' depends on missing '{dependency}'.");
                Assert.True(
                    target!.Wave < row.Wave,
                    $"Row '{row.Id}' in wave {row.Wave} depends on '{dependency}' in wave {target.Wave}.");
            }
        }

        foreach (var wave in rows.GroupBy(row => row.Wave))
        {
            var members = wave.ToList();

            for (var left = 0; left < members.Count; left++)
            {
                for (var right = left + 1; right < members.Count; right++)
                {
                    foreach (var first in members[left].Owns)
                    {
                        foreach (var second in members[right].Owns)
                        {
                            Assert.False(
                                TestOverlaps(first, second),
                                $"Wave {wave.Key} rows '{members[left].Id}' and '{members[right].Id}' both own overlapping '{first}' and '{second}'.");
                        }
                    }
                }
            }
        }
    }

    /// <summary>Asserts two ledger rows are field-for-field equal.</summary>
    /// <param name="expected">The expected rows.</param>
    /// <param name="actual">The actual rows.</param>
    static void AssertRowsEqual(
        IReadOnlyList<PlanWavesPlan.LedgerRow> expected,
        IReadOnlyList<PlanWavesPlan.LedgerRow> actual)
    {
        Assert.Equal(expected.Count, actual.Count);

        for (var index = 0; index < expected.Count; index++)
        {
            Assert.Equal(expected[index].Id, actual[index].Id);
            Assert.Equal(expected[index].Wave, actual[index].Wave);
            Assert.Equal(expected[index].Tier, actual[index].Tier);
            Assert.Equal(expected[index].Status, actual[index].Status);
            Assert.Equal(expected[index].Depends, actual[index].Depends);
            Assert.Equal(expected[index].Source, actual[index].Source);
            Assert.Equal(expected[index].Owns, actual[index].Owns);
            Assert.Equal(expected[index].Example, actual[index].Example);
            Assert.Equal(expected[index].Note, actual[index].Note);
        }
    }

    /// <summary>Whether two ledger globs claim a common path, by the <c>/**</c> prefix rule read independently of the generator.</summary>
    /// <param name="first">The first glob or exact path.</param>
    /// <param name="second">The second glob or exact path.</param>
    /// <returns>True when the two claim a common path.</returns>
    static bool TestOverlaps(string first, string second)
    {
        var firstPrefix = first.EndsWith("/**", StringComparison.Ordinal) ? first[..^3] : first;
        var secondPrefix = second.EndsWith("/**", StringComparison.Ordinal) ? second[..^3] : second;
        return firstPrefix == secondPrefix
            || firstPrefix.StartsWith(secondPrefix + "/", StringComparison.Ordinal)
            || secondPrefix.StartsWith(firstPrefix + "/", StringComparison.Ordinal);
    }

    /// <summary>The foundation rows of a synthetic plan sit in wave 1, and the first slice wave waits for every foundation row.</summary>
    [Fact]
    public void FoundationRowsPrecedeSlices()
    {
        using var fixture = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        var first = new PlanWavesPlan.Slice(
            "aggregate/tasks.todo-list",
            "module/tasks",
            ["use-case/tasks.create-todo-list"],
            ["apps/api/src/Tasks/**"]);
        var second = new PlanWavesPlan.Slice(
            "aggregate/tasks.todo-item",
            "module/tasks",
            ["use-case/tasks.add-todo-item"],
            ["apps/api/src/Items/**"]);
        var plan = new PlanWavesPlan.Plan(
            [first, second],
            [["aggregate/tasks.todo-list"], ["aggregate/tasks.todo-item"]],
            [
                "apps/api/src/Library.Kernel/**",
                "apps/api/src/Library.Platform/**",
                "apps/api/src/Modules/Library.Tasks.Contracts/**",
            ],
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["aggregate/tasks.todo-list"] = [],
                ["aggregate/tasks.todo-item"] = ["aggregate/tasks.todo-list"],
            });

        var rows = PlanWavesPlan.BuildLedgerRows(model, plan, ".litespec/project.yaml");

        Assert.Null(PlanWavesPlan.ValidateLedgerRows(rows));
        AssertDisjointAndTopological(rows);

        var foundationIds = rows.Where(row => row.Tier == "judge").Select(row => row.Id).ToList();
        Assert.Equal(
            ["foundation.library.kernel", "foundation.library.platform", "foundation.library.tasks.contracts"],
            foundationIds);
        Assert.All(rows.Where(row => row.Tier == "judge"), row => Assert.Equal(1, row.Wave));

        var firstSlice = Assert.Single(rows, row => row.Id == "aggregate.tasks.todo-list");
        Assert.Equal(2, firstSlice.Wave);
        Assert.Equal(foundationIds, firstSlice.Depends);

        var secondSlice = Assert.Single(rows, row => row.Id == "aggregate.tasks.todo-item");
        Assert.Equal(3, secondSlice.Wave);
        Assert.Equal(["aggregate.tasks.todo-list"], secondSlice.Depends);
    }

    /// <summary>An owned glob claimed by an earlier row in the wave drops out of the later row, and a slice with nothing disjoint left fails loudly.</summary>
    [Fact]
    public void OverlappingGlobsBecomeDisjoint()
    {
        using var fixture = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));
        var first = new PlanWavesPlan.Slice(
            "aggregate/shared.first",
            "module/shared",
            ["use-case/shared.one"],
            ["apps/shared/**", "apps/first/**"]);
        var second = new PlanWavesPlan.Slice(
            "aggregate/shared.second",
            "module/shared",
            ["use-case/shared.two"],
            ["apps/shared/**", "apps/second/**"]);
        var plan = new PlanWavesPlan.Plan(
            [first, second],
            [["aggregate/shared.first", "aggregate/shared.second"]],
            [],
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["aggregate/shared.first"] = [],
                ["aggregate/shared.second"] = [],
            });

        var rows = PlanWavesPlan.BuildLedgerRows(model, plan, "source.yaml");

        Assert.Null(PlanWavesPlan.ValidateLedgerRows(rows));
        AssertDisjointAndTopological(rows);
        Assert.Equal(["apps/shared/**", "apps/first/**"], Assert.Single(rows, row => row.Id == "aggregate.shared.first").Owns);
        Assert.Equal(["apps/second/**"], Assert.Single(rows, row => row.Id == "aggregate.shared.second").Owns);

        var third = new PlanWavesPlan.Slice(
            "aggregate/shared.third",
            "module/shared",
            ["use-case/shared.three"],
            ["apps/shared/**"]);
        var blocked = new PlanWavesPlan.Plan(
            [first, third],
            [["aggregate/shared.first", "aggregate/shared.third"]],
            [],
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["aggregate/shared.first"] = [],
                ["aggregate/shared.third"] = [],
            });

        Assert.Throws<InvalidOperationException>(() => PlanWavesPlan.BuildLedgerRows(model, blocked, "source.yaml"));
    }

    /// <summary>The check findings JSON groups into a foundation repair row, one slice repair row holding both loan files, and one per-file repair row, disjoint in every wave.</summary>
    [Fact]
    public void FindingsBuildDisjointRepairSlices()
    {
        using var fixture = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));

        var result = PlanWavesPlan.BuildForFindings(model, SampleFindingsJson, "findings.json");

        Assert.Null(result.Error);
        Assert.Equal(4, result.FindingCount);

        var rows = result.Rows!;
        Assert.Equal(3, rows.Count);
        Assert.Null(PlanWavesPlan.ValidateLedgerRows(rows));
        AssertDisjointAndTopological(rows);
        Assert.All(rows, row => Assert.Equal("findings.json", row.Source));

        var loanRow = Assert.Single(rows, row => row.Id == "aggregate.lending.loan");
        Assert.Equal("muse", loanRow.Tier);
        Assert.Contains(".litespec/behavior/modules/lending/aggregates/loans/aggregate.yaml", loanRow.Owns);
        Assert.Contains(
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs",
            loanRow.Owns);

        var foundationRow = Assert.Single(rows, row => row.Tier == "judge");
        Assert.Equal("foundation.library.kernel", foundationRow.Id);
        Assert.Equal(["apps/api/src/Library.Kernel/Domain/DomainException.cs"], foundationRow.Owns);

        var strayRow = Assert.Single(rows, row => row.Owns.Contains("tools/notes.txt"));
        Assert.StartsWith("repair.", strayRow.Id, StringComparison.Ordinal);
    }

    /// <summary>Malformed findings documents fail loudly, and an empty findings array renders a header-only ledger.</summary>
    [Fact]
    public void FindingsRefuseMalformedDocuments()
    {
        using var fixture = ModelFixture.Prepare("small");
        var model = ModelBuilder.Build(ConsumerConfig.Load(fixture.Path));

        var notJson = PlanWavesPlan.BuildForFindings(model, "not json", "findings.json");
        Assert.Contains("not valid JSON", notJson.Error!, StringComparison.Ordinal);

        var noPath = PlanWavesPlan.BuildForFindings(model, """{"findings":[{"code":"x"}]}""", "findings.json");
        Assert.Contains("names no path", noPath.Error!, StringComparison.Ordinal);

        var outside = PlanWavesPlan.BuildForFindings(
            model,
            """{"findings":[{"code":"x","path":"../escape.txt"}]}""",
            "findings.json");
        Assert.Contains("outside the consumer root", outside.Error!, StringComparison.Ordinal);

        var empty = PlanWavesPlan.BuildForFindings(model, "[]", "findings.json");
        Assert.Null(empty.Error);
        Assert.Equal(0, empty.FindingCount);
        Assert.Empty(empty.Rows!);
        Assert.Equal(PlanWavesPlan.LedgerHeader, PlanWavesPlan.RenderLedger(empty.Rows!));
    }

    /// <summary>The CLI ledger format writes the exact header and a ledger that parses back disjoint and topological.</summary>
    [Fact]
    public void CliLedgerFormatEmitsValidLedger()
    {
        using var fixture = ModelFixture.Prepare("small");

        var result = TestCli.Run("plan", "--root", fixture.Path, "--format", "ledger");

        Assert.Equal(0, result.Status);
        var lines = result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(PlanWavesPlan.LedgerHeader, lines[0]);

        var (rows, error) = PlanWavesPlan.ParseLedger(result.Stdout);
        Assert.Null(error);
        Assert.NotEmpty(rows);
        Assert.Contains(rows, row => row.Tier == "judge");
        Assert.Contains(rows, row => row.Tier == "muse");
        AssertDisjointAndTopological(rows);
    }

    /// <summary>The CLI JSON format carries the slices, the waves, the ledger rows, and the requested worker count.</summary>
    [Fact]
    public void CliJsonFormatCarriesSlicesAndRows()
    {
        using var fixture = ModelFixture.Prepare("small");

        var result = TestCli.Run("plan", "--root", fixture.Path, "--format", "json", "--workers", "4");

        Assert.Equal(0, result.Status);

        using var document = JsonDocument.Parse(result.Stdout);
        var root = document.RootElement;
        Assert.True(
            root.TryGetProperty("slices", out var slices) && slices.GetArrayLength() > 0,
            "The JSON plan holds no slices.");
        Assert.True(
            root.TryGetProperty("rows", out var rowsElement) && rowsElement.GetArrayLength() > 0,
            "The JSON plan holds no ledger rows.");
        Assert.Equal(4, root.GetProperty("workers").GetInt32());
        Assert.True(rowsElement[0].GetProperty("wave").GetInt32() >= 1, "The first ledger row sits in no wave.");
    }

    /// <summary>The CLI findings mode writes a repair ledger whose rows name the findings file as their source.</summary>
    [Fact]
    public void CliFindingsFormatEmitsRepairLedger()
    {
        using var fixture = ModelFixture.Prepare("small");
        var findingsPath = Path.Combine(fixture.Path, "findings.json");
        File.WriteAllText(findingsPath, SampleFindingsJson);

        var result = TestCli.Run(
            "plan",
            "--root", fixture.Path,
            "--format", "ledger",
            "--from-findings", findingsPath);

        Assert.Equal(0, result.Status);

        var (rows, error) = PlanWavesPlan.ParseLedger(result.Stdout);
        Assert.Null(error);
        Assert.All(rows, row => Assert.Equal("findings.json", row.Source));
        Assert.Contains(rows, row => row.Owns.Contains("apps/api/src/Library.Kernel/Domain/DomainException.cs"));
        Assert.Contains(
            rows,
            row => row.Owns.Contains(
                "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs"));
        AssertDisjointAndTopological(rows);
    }

    /// <summary>The CLI output destinations write the folder ledger and the output JSON file and leave stdout empty.</summary>
    [Fact]
    public void CliOutputDestinationsWriteFiles()
    {
        using var fixture = ModelFixture.Prepare("small");
        using var folder = TestCli.Temp("plan-out");

        var ledgerRun = TestCli.Run("plan", "--root", fixture.Path, "--format", "ledger", "--out", folder.Path);

        Assert.Equal(0, ledgerRun.Status);
        Assert.Equal("", ledgerRun.Stdout.Trim());

        var ledgerText = File.ReadAllText(Path.Combine(folder.Path, "ledger.tsv"));
        var (rows, error) = PlanWavesPlan.ParseLedger(ledgerText);
        Assert.Null(error);
        Assert.NotEmpty(rows);

        var jsonPath = Path.Combine(folder.Path, "plan.json");
        var jsonRun = TestCli.Run("plan", "--root", fixture.Path, "--format", "json", "--output", jsonPath);

        Assert.Equal(0, jsonRun.Status);
        Assert.Equal("", jsonRun.Stdout.Trim());

        using var document = JsonDocument.Parse(File.ReadAllText(jsonPath));
        Assert.True(
            document.RootElement.TryGetProperty("slices", out _),
            "The written JSON plan holds no slices.");
    }

    /// <summary>Invalid plan options are usage errors, a missing findings file fails with exit code 1, and help prints the usage.</summary>
    [Fact]
    public void CliUsageErrorsAreRefused()
    {
        using var fixture = ModelFixture.Prepare("small");

        Assert.Equal(2, TestCli.Run("plan", "--bogus").Status);

        var badFormat = TestCli.Run("plan", "--format", "yaml");
        Assert.Equal(2, badFormat.Status);
        Assert.Contains("Unknown format", badFormat.Stderr, StringComparison.Ordinal);

        Assert.Equal(2, TestCli.Run("plan", "--from-findings", "x.json", "--since", "HEAD").Status);
        Assert.Equal(2, TestCli.Run("plan", "--workers", "0").Status);
        Assert.Equal(2, TestCli.Run("plan", "--workers", "abc").Status);
        Assert.Equal(2, TestCli.Run("plan", "--out", "a", "--output", "b").Status);

        var missing = TestCli.Run(
            "plan",
            "--root", fixture.Path,
            "--from-findings", Path.Combine(fixture.Path, "missing.json"));
        Assert.Equal(1, missing.Status);
        Assert.Contains("could not be read", missing.Stderr, StringComparison.Ordinal);

        var help = TestCli.Run("plan", "--help");
        Assert.Equal(0, help.Status);
        Assert.Contains("Usage: litespec plan", help.Stdout, StringComparison.Ordinal);
    }

    /// <summary>The CLI diff scope on a folder that is no git repository fails with exit code 1 and one JSON error object.</summary>
    [Fact]
    public void CliSinceWithoutGitRepositoryFails()
    {
        using var fixture = ModelFixture.Prepare("small");

        var result = TestCli.Run("plan", "--root", fixture.Path, "--format", "json", "--since", "HEAD");

        Assert.Equal(1, result.Status);

        using var document = JsonDocument.Parse(result.Stdout);
        Assert.True(
            document.RootElement.TryGetProperty("error", out var error),
            "The failure holds no error object.");
        Assert.False(string.IsNullOrWhiteSpace(error.GetString()), "The error object names no failure.");
    }

    /// <summary>Editing one lending aggregate record after a baseline commit scopes the ledger since HEAD to the impacted loan slice behind the foundation rows, in wave order.</summary>
    [Fact]
    public void CliSinceLedgerEmitsOnlyImpactedSlicesInWaveOrder()
    {
        using var fixture = ModelFixture.Prepare("small");

        var fullPlan = PlanWavesPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(fixture.Path)));
        Assert.True(
            fullPlan.Slices.Count > 1,
            "The fixture plan holds fewer than two slices, so the diff scope assertion proves nothing.");
        Assert.Contains(fullPlan.Slices, slice => slice.Id == "aggregate/lending.copy");
        Assert.Contains(fullPlan.Slices, slice => slice.Id == "aggregate/lending.hold");
        Assert.Contains(fullPlan.Slices, slice => slice.Id == "aggregate/lending.loan");

        ModelCheckSinceSupport.CommitAll(fixture.Path);

        var aggregatePath = Path.Combine(
            fixture.Path,
            ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "aggregate.yaml");
        var aggregateText = File.ReadAllText(aggregatePath);
        Assert.Contains("title: Hold", aggregateText, StringComparison.Ordinal);
        File.WriteAllText(
            aggregatePath,
            aggregateText.Replace("title: Hold", "title: Holds", StringComparison.Ordinal));

        var result = TestCli.Run("plan", "--root", fixture.Path, "--since", "HEAD", "--format", "ledger");

        Assert.Equal(0, result.Status);

        var (rows, error) = PlanWavesPlan.ParseLedger(result.Stdout);
        Assert.Null(error);
        Assert.Null(PlanWavesPlan.ValidateLedgerRows(rows));
        AssertDisjointAndTopological(rows);

        var holdRow = Assert.Single(rows, row => row.Tier == "muse");
        Assert.Equal("aggregate.lending.hold", holdRow.Id);
        Assert.Contains("Diff-scoped since HEAD", holdRow.Note, StringComparison.Ordinal);
        Assert.DoesNotContain(rows, row => row.Id == "aggregate.lending.copy");
        Assert.DoesNotContain(rows, row => row.Id == "aggregate.lending.loan");

        var foundationRows = rows.Where(row => row.Tier == "judge").ToList();
        Assert.All(foundationRows, row => Assert.Equal(1, row.Wave));

        if (foundationRows.Count > 0)
        {
            Assert.True(
                holdRow.Wave > foundationRows.Max(row => row.Wave),
                $"Hold slice row in wave {holdRow.Wave} does not sit behind the foundation rows.");
            Assert.All(
                foundationRows,
                row => Assert.Contains(row.Id, holdRow.Depends));
        }
    }

    /// <summary>The sample check findings document holding one loan record finding, one loan handler finding, one Kernel finding, and one stray finding.</summary>
    const string SampleFindingsJson = """
        {
          "findings": [
            {"code": "record-invalid", "level": "G", "outcome": "blocking", "message": "The loan aggregate is invalid.", "path": ".litespec/behavior/modules/lending/aggregates/loans/aggregate.yaml", "line": 1, "subject": "aggregate/lending.loan"},
            {"code": "handler-missing", "level": "G", "outcome": "blocking", "message": "The borrow handler is missing.", "path": "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs", "line": 1, "subject": "use-case/lending.borrow-copy"},
            {"code": "kernel-finding", "level": "S", "outcome": "reported", "message": "The kernel type is stale.", "path": "apps/api/src/Library.Kernel/Domain/DomainException.cs", "line": 1, "subject": null},
            {"code": "stray-finding", "level": "G", "outcome": "blocking", "message": "The note is stale.", "path": "tools/notes.txt", "line": 1, "subject": "bogus/record"}
          ]
        }
        """;
}
