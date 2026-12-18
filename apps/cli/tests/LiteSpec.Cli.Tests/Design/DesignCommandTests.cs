using System.Text.Json.Nodes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Design;

/// <summary>
///     Proves the <c>litespec design check</c> command and the <c>litespec_design_review</c> serve tool
///     against the library fixture: help and usage exits, blocking text and JSON reports, strict
///     promotion, records-only running with no application code, and the structured review payload.
/// </summary>
public sealed class DesignCommandTests
{
    /// <summary>Design help prints the check usage and exits zero, with and without the subcommand.</summary>
    [Fact(DisplayName = "Design help prints usage")]
    public void DesignHelp()
    {
        var bare = TestCli.Run("design", "--help");
        Assert.Equal(0, bare.Status);
        Assert.Contains("litespec design check", bare.Stdout, StringComparison.Ordinal);

        var check = TestCli.Run("design", "check", "--help");
        Assert.Equal(0, check.Status);
        Assert.Contains("--strict", check.Stdout, StringComparison.Ordinal);
    }

    /// <summary>An unknown design subcommand is a usage error.</summary>
    [Fact(DisplayName = "Unknown design subcommand fails")]
    public void UnknownSubcommand()
    {
        var result = TestCli.Run("design", "bogus");
        Assert.Equal(2, result.Status);
    }

    /// <summary>The library fixture blocks in text form, naming its incomplete transitions and readiness.</summary>
    [Fact(DisplayName = "Library fixture blocks in text form")]
    public void LibraryFixtureText()
    {
        using var temp = ModelFixture.Prepare("small");

        var result = TestCli.Run("design", "check", "--root", temp.Path);

        Assert.Equal(1, result.Status);
        Assert.Contains("aggregate-transition-incomplete", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("Projected sync readiness:", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("blocking", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>The library fixture JSON carries findings, split candidates and projected readiness at their effective levels.</summary>
    [Fact(DisplayName = "Library fixture JSON reports effective levels")]
    public void LibraryFixtureJson()
    {
        using var temp = ModelFixture.Prepare("small");

        var result = TestCli.Run("design", "check", "--root", temp.Path, "--format", "json");

        Assert.Equal(1, result.Status);
        var report = Assert.IsType<JsonObject>(JsonNode.Parse(result.Stdout));
        Assert.NotNull(report["findings"]);
        Assert.NotNull(report["splitCandidates"]);
        var readiness = Assert.IsType<JsonObject>(report["projectedSyncReadiness"]);
        Assert.Equal(100, readiness["overallPercent"]!.GetValue<int>());
        var findings = Assert.IsType<JsonArray>(report["findings"]).OfType<JsonObject>().ToList();
        Assert.Contains(findings, finding => finding["code"]!.GetValue<string>() == "aggregate-transition-incomplete");
        Assert.All(
            findings.Where(finding => finding["code"]!.GetValue<string>() == "aggregate-transition-incomplete"),
            finding =>
            {
                Assert.Equal("G", finding["level"]!.GetValue<string>());
                Assert.Equal("blocking", finding["outcome"]!.GetValue<string>());
            });
        Assert.Contains(findings, finding => finding["code"]!.GetValue<string>() == "transition-guard-missing");
        Assert.All(
            findings.Where(finding => finding["code"]!.GetValue<string>() == "transition-guard-missing"),
            finding =>
            {
                Assert.Equal("R", finding["level"]!.GetValue<string>());
                Assert.Equal("reported", finding["outcome"]!.GetValue<string>());
            });
    }

    /// <summary>Under strict the library fixture guard smell blocks.</summary>
    [Fact(DisplayName = "Strict promotes review smells to blocking")]
    public void LibraryFixtureStrict()
    {
        var prepared = ModelFixture.Prepare("small");
        try
        {
            var result = TestCli.Run("design", "check", "--root", prepared.Path, "--format", "json", "--strict");

            Assert.Equal(1, result.Status);
            var report = Assert.IsType<JsonObject>(JsonNode.Parse(result.Stdout));
            Assert.True(report["strict"]!.GetValue<bool>());
            var findings = Assert.IsType<JsonArray>(report["findings"]).OfType<JsonObject>().ToList();
            Assert.Contains(findings, finding => finding["code"]!.GetValue<string>() == "transition-guard-missing");
            Assert.All(
                findings.Where(finding => finding["code"]!.GetValue<string>() == "transition-guard-missing"),
                finding =>
                {
                    Assert.Equal("G", finding["level"]!.GetValue<string>());
                    Assert.Equal("blocking", finding["outcome"]!.GetValue<string>());
                });
        }
        finally
        {
            prepared.Dispose();
        }
    }

    /// <summary>The gate runs on records alone: deleting the application code changes no verdict.</summary>
    [Fact(DisplayName = "Design check runs before any code exists")]
    public void RecordsOnlyWithoutCode()
    {
        using var temp = ModelFixture.Prepare("small");
        Directory.Delete(Path.Combine(temp.Path, "apps"), recursive: true);

        var result = TestCli.Run("design", "check", "--root", temp.Path, "--format", "json");

        Assert.Equal(1, result.Status);
        var report = Assert.IsType<JsonObject>(JsonNode.Parse(result.Stdout));
        var findings = Assert.IsType<JsonArray>(report["findings"]).OfType<JsonObject>().ToList();
        Assert.Contains(findings, finding => finding["code"]!.GetValue<string>() == "aggregate-transition-incomplete");
    }

    /// <summary>A minimal clean consumer written from records alone passes the gate.</summary>
    [Fact(DisplayName = "A clean records-only consumer passes")]
    public void CleanConsumerPasses()
    {
        using var temp = TestCli.Temp("design-clean");
        var project = File.ReadAllText(TestCli.Fixture("Model/small/.litespec/project.yaml"));
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(Path.Combine(temp.Path, ".litespec", "project.yaml"), project);
        File.Copy(TestCli.Fixture("Model/small/.litespec/glossary.yaml"), Path.Combine(temp.Path, ".litespec", "glossary.yaml"));
        TestRecords.Write(temp.Path, ".litespec/behavior/loan.yaml",
            "{\"type\":\"aggregate\",\"id\":\"aggregate/lending.loan\",\"title\":\"Loan\","
            + "\"states\":[{\"name\":\"Active\",\"meaning\":\"The loan is open.\"},{\"name\":\"Returned\",\"meaning\":\"The copy came back.\"}],"
            + "\"data\":[{\"name\":\"borrower\",\"meaning\":\"The borrower.\",\"classification\":\"personal\",\"type\":\"text\"}],"
            + "\"transitions\":[{\"from\":\"-\",\"to\":\"Active\",\"movedBy\":\"use-case/lending.borrow-copy\"},{\"from\":\"Active\",\"to\":\"Returned\",\"movedBy\":\"use-case/lending.return-copy\",\"guardedBy\":[\"rule/loan.is-active\"]}]}");
        TestRecords.Write(temp.Path, ".litespec/behavior/borrow-copy.yaml",
            "{\"type\":\"use-case\",\"id\":\"use-case/lending.borrow-copy\",\"title\":\"Borrow copy\",\"kind\":\"command\","
            + "\"writes\":[\"aggregate/lending.loan\"],\"outputs\":\"none\","
            + "\"inputs\":[{\"name\":\"copyId\",\"meaning\":\"The copy.\",\"type\":\"id\",\"identifies\":\"aggregate/lending.copy\",\"origin\":\"caller\",\"classification\":\"internal\"}]}");
        TestRecords.Write(temp.Path, ".litespec/behavior/return-copy.yaml",
            "{\"type\":\"use-case\",\"id\":\"use-case/lending.return-copy\",\"title\":\"Return copy\",\"kind\":\"command\","
            + "\"writes\":[\"aggregate/lending.loan\"],\"outputs\":\"none\","
            + "\"inputs\":[{\"name\":\"loanId\",\"meaning\":\"The loan.\",\"type\":\"id\",\"identifies\":\"aggregate/lending.loan\",\"origin\":\"caller\",\"classification\":\"internal\"}]}");

        var result = TestCli.Run("design", "check", "--root", temp.Path, "--format", "json");

        Assert.Equal(0, result.Status);
        var report = Assert.IsType<JsonObject>(JsonNode.Parse(result.Stdout));
        Assert.Empty(Assert.IsType<JsonArray>(report["findings"]));
    }

    /// <summary>The serve tools list names the design review tool.</summary>
    [Fact(DisplayName = "Serve tools list the design review")]
    public void ServeToolsListDesignReview()
    {
        var names = ServeTools.Descriptors().OfType<JsonObject>()
            .Select(descriptor => descriptor["name"]!.GetValue<string>())
            .ToList();

        Assert.Contains("litespec_design_review", names);
    }

    /// <summary>The design review tool answers structured JSON from the library fixture, strict on request.</summary>
    [Fact(DisplayName = "Design review tool returns structured JSON")]
    public void DesignReviewTool()
    {
        using var temp = ModelFixture.Prepare("small");
        using var state = new ServeModel(ConsumerConfig.Load(temp.Path));

        var relaxed = ServeTools.Call(state, ServeTools.DesignReviewName, new JsonObject());
        Assert.NotNull(relaxed);
        var relaxedText = Assert.IsType<JsonArray>(relaxed!["content"])[0]!["text"]!.GetValue<string>();
        var relaxedReport = Assert.IsType<JsonObject>(JsonNode.Parse(relaxedText));
        Assert.NotNull(relaxedReport["findings"]);
        Assert.NotNull(relaxedReport["splitCandidates"]);
        Assert.NotNull(relaxedReport["projectedSyncReadiness"]);
        Assert.False(relaxedReport["strict"]!.GetValue<bool>());

        var strict = ServeTools.Call(state, ServeTools.DesignReviewName, new JsonObject { ["strict"] = true });
        Assert.NotNull(strict);
        var strictText = Assert.IsType<JsonArray>(strict!["content"])[0]!["text"]!.GetValue<string>();
        var strictReport = Assert.IsType<JsonObject>(JsonNode.Parse(strictText));
        Assert.True(strictReport["strict"]!.GetValue<bool>());
        var findings = Assert.IsType<JsonArray>(strictReport["findings"]).OfType<JsonObject>().ToList();
        Assert.Contains(findings, finding => finding["code"]!.GetValue<string>() == "transition-guard-missing"
            && finding["level"]!.GetValue<string>() == "G");
    }
}
