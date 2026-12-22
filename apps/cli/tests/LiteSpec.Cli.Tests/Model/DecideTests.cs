using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves the check qualifies S findings by reader, that reader-missing blocks under CI, and that an unverified use case blocks.</summary>
public sealed class DecideTests
{
    /// <summary>Reader-unavailable blocks when CI is set, even though its reader is unqualified.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void ReaderUnavailableBlocksWhenCIIsSet()
    {
        using var fixture = ModelFixture.Prepare("small");
        AddWebFrontend(fixture.Path);

        string[] args = ["check", "--root", fixture.Path, "--format", "json"];
        var json = TestCli.Run(args, environment: new Dictionary<string, string>
        {
            ["CI"] = "true",
            ["PATH"] = PathWithoutNode(),
        });
        var (outcome, _) = OutcomeOf(json.Stdout, "reader-missing");

        Assert.Equal(1, json.Status);
        Assert.Equal("blocking", outcome);
    }

    /// <summary>Reader-unavailable reports without blocking when CI is unset.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void ReaderUnavailableReportsWhenCIIsUnset()
    {
        // The large fixture carries a controlled svelte frontend, whose screens the Node reader reads.
        using var fixture = ModelFixture.Prepare("large");

        string[] args = ["check", "--root", fixture.Path, "--format", "json"];
        var json = TestCli.Run(args, environment: new Dictionary<string, string>
        {
            ["CI"] = "",
            ["PATH"] = PathWithoutNode(),
        });
        var (outcome, _) = OutcomeOf(json.Stdout, "reader-missing");

        Assert.True(json.Status == 3, json.Output);
        Assert.Equal("reported", outcome);
    }

    /// <summary>An unverified use case blocks in a plain check and at release.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void UnverifiedUseCaseBlocks()
    {
        using var fixture = ModelFixture.Prepare("small");
        WriteScenario(fixture.Path);
        WriteEmptyTestResults(fixture.Path);

        var plain = TestCli.Run("check", "--root", fixture.Path, "--format", "json");
        var (plainOutcome, _) = OutcomeOf(plain.Stdout, "use-case-unverified");

        Assert.Equal(1, plain.Status);
        Assert.Equal("blocking", plainOutcome);

        var strict = TestCli.Run("check", "--root", fixture.Path, "--format", "json", "--release");
        var (strictOutcome, _) = OutcomeOf(strict.Stdout, "use-case-unverified");

        Assert.Equal(1, strict.Status);
        Assert.Equal("blocking", strictOutcome);
    }

    /// <summary>Missing test results block when no test run was read at all.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void MissingTestResultsBlocks()
    {
        using var fixture = ModelFixture.Prepare("small");
        WriteScenario(fixture.Path);

        var plain = TestCli.Run("check", "--root", fixture.Path, "--format", "json");
        var (plainOutcome, _) = OutcomeOf(plain.Stdout, "test-results-missing");

        Assert.Equal(1, plain.Status);
        Assert.Equal("blocking", plainOutcome);
    }

    /// <summary>Each JSON finding carries its level and its decided outcome.</summary>
    /// <proves>litespec/core/model#mark-every-check-with-its-level</proves>
    [Fact]
    public void JsonFindingsCarryLevelAndOutcome()
    {
        using var fixture = ModelFixture.Prepare("large", "paging-undeclared");
        var result = TestCli.Run("check", "--root", fixture.Path, "--format", "json");

        Assert.Equal("blocking", OutcomeOf(result.Stdout, "paging-undeclared").Outcome);
        Assert.Equal("G", LevelOf(result.Stdout, "paging-undeclared"));

        using var proofFixture = ModelFixture.Prepare("small");
        WriteScenario(proofFixture.Path);
        WriteEmptyTestResults(proofFixture.Path);
        var proof = TestCli.Run("check", "--root", proofFixture.Path, "--format", "json");

        Assert.Equal("blocking", OutcomeOf(proof.Stdout, "use-case-unverified").Outcome);
        Assert.Equal("S", LevelOf(proof.Stdout, "use-case-unverified"));

        using var readerFixture = ModelFixture.Prepare("small", "use-case-unimplemented");
        RemoveListLoansEndpoint(readerFixture.Path);
        var reader = TestCli.Run("check", "--root", readerFixture.Path, "--format", "json");

        Assert.Equal("blocking", OutcomeOf(reader.Stdout, "use-case-unimplemented").Outcome);
        Assert.Equal("S", LevelOf(reader.Stdout, "use-case-unimplemented"));
    }

    /// <summary>Reads one finding's level from the check JSON.</summary>
    /// <param name="stdout">The check command JSON output.</param>
    /// <param name="code">The finding code to read.</param>
    /// <returns>The finding level: G, S or R.</returns>
    static string? LevelOf(string stdout, string code)
    {
        using var document = JsonDocument.Parse(stdout);

        foreach (var finding in document.RootElement.GetProperty("findings").EnumerateArray())
        {
            if (finding.GetProperty("code").GetString() == code)
            {
                return finding.GetProperty("level").GetString();
            }
        }

        throw new InvalidOperationException($"No finding carries '{code}'.");
    }

    /// <summary>Deletes the generated List Loans endpoint, so the overlay's handler deletion leaves the use case with no code behind it: a generated endpoint counts as code on its own.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    static void RemoveListLoansEndpoint(string root)
    {
        File.Delete(Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "ListLoans", "ListLoansEndpoint.generated.cs"));
    }

    /// <summary>Writes a test-results file holding no tests, so a run exists and no use case is verified by it.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    static void WriteEmptyTestResults(string root)
    {
        var folder = Path.Combine(root, "TestResults");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "results.trx"),
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n"
            + "<TestRun name=\"decide-fixture\" xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\">\n"
            + "  <Results>\n"
            + "  </Results>\n"
            + "  <ResultSummary outcome=\"Completed\">\n"
            + "    <Counters total=\"0\" executed=\"0\" passed=\"0\" failed=\"0\" />\n"
            + "  </ResultSummary>\n"
            + "</TestRun>\n");
    }

    /// <summary>Appends a scenario entry to borrow-copy with no proving test.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    static void WriteScenario(string root)
    {
        var page = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var record = JsonNode.Parse(YamlText.Parse(File.ReadAllText(page)).ToJson())!.AsObject();
        var scenarios = record["scenarios"] as JsonArray ?? new JsonArray();
        record["scenarios"] = scenarios;
        scenarios.Add(JsonNode.Parse("""
            {
              "id": "scenario/borrow-copy.borrowing-an-available-copy-succeeds",
              "title": "Borrowing an available copy succeeds",
              "given": "A copy sits available on its shelf.",
              "when": "The reader borrows the copy.",
              "then": "The loan is active.",
              "result": "result/borrow-copy.borrowed"
            }
            """));
        File.WriteAllText(page, RecordFile.Write(record));
    }

    /// <summary>Declares a Svelte frontend the reader cannot reach once Node is hidden from PATH.</summary>
    /// <param name="root">The fixture consumer root folder.</param>
    static void AddWebFrontend(string root)
    {
        var file = Path.Combine(root, ".litespec/project.yaml");
        var project = RecordText.Read(file)!.AsObject();

        project["frontends"] = new JsonArray(
            new JsonObject
            {
                ["name"] = "web",
                ["path"] = "apps/web",
                ["platform"] = "svelte",
            });
        File.WriteAllText(file, project.ToJsonString());
        Directory.CreateDirectory(Path.Combine(root, "apps", "web"));
    }

    /// <summary>The process PATH without the folders holding Node, so the TypeScript reader is unavailable.</summary>
    /// <returns>The PATH value with every Node folder removed.</returns>
    static string PathWithoutNode()
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";

        return string.Join(
            Path.PathSeparator,
            path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Where(folder => !File.Exists(Path.Combine(folder.Trim(), "node.exe"))
                    && !File.Exists(Path.Combine(folder.Trim(), "node"))));
    }

    /// <summary>Reads one finding's outcome and reason from the check JSON.</summary>
    /// <param name="stdout">The check command JSON output.</param>
    /// <param name="code">The finding code to read.</param>
    /// <returns>The finding outcome and reason, each null when absent.</returns>
    static (string? Outcome, string? Reason) OutcomeOf(string stdout, string code)
    {
        using var document = JsonDocument.Parse(stdout);

        foreach (var finding in document.RootElement.GetProperty("findings").EnumerateArray())
        {
            if (finding.GetProperty("code").GetString() == code)
            {
                var reason = finding.GetProperty("reason");

                return (
                    finding.GetProperty("outcome").GetString(),
                    reason.ValueKind == JsonValueKind.Null ? null : reason.GetString());
            }
        }

        throw new InvalidOperationException($"No finding carries '{code}'.");
    }
}
