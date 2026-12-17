using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Marks;

/// <summary>Proves a test proves the lowest record it verifies, from each of the seven proof kinds.</summary>
public sealed class ProofTargetTests
{
    public static TheoryData<string> PassingFiles
    {
        get
        {
            TheoryData<string> data = new();

            foreach (var file in new[]
            {
                "ScenarioProofTests.cs",
                "RuleProofTests.cs",
                "QualityProofTests.cs",
                "DecisionProofTests.cs",
                "ExternalSystemProofTests.cs",
                "IntegrationEventProofTests.cs",
                "ProvisionProofTests.cs",
                "MultiProofTests.cs",
            })
            {
                data.Add(file);
            }

            return data;
        }
    }

    public static TheoryData<string> StandingProofFiles
    {
        get
        {
            TheoryData<string> data = new();

            foreach (var file in new[]
            {
                "QualityProofTests.cs",
                "DecisionProofTests.cs",
                "ExternalSystemProofTests.cs",
                "IntegrationEventProofTests.cs",
                "ProvisionProofTests.cs",
                "MultiProofTests.cs",
            })
            {
                data.Add(file);
            }

            return data;
        }
    }

    /// <summary>A test proving each of the seven kinds reports no mark finding.</summary>
    /// <param name="file">The passing test file name the case checks for mark findings.</param>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Theory(DisplayName = "A test proving each of the seven kinds reports no mark finding")]
    [MemberData(nameof(PassingFiles))]
    // The MemberData values name each passing proof-target file case.
    public void ProofOfEachKindPasses(string file)
    {
        using var temp = MarksFixture.Prepare("proof-targets");

        var findings = MarksFixture.Check(temp.Path);

        foreach (var code in new[] { "mark-missing", "mark-unknown" })
        {
            Assert.DoesNotContain(
                MarksFixture.WithCode(findings, code),
                finding => FileName(finding) == file);
        }
    }

    /// <summary>A proof beyond scenario and rule never reports proves-unreached.</summary>
    /// <param name="file">The standing-proof test file name the case checks for proves-unreached.</param>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Theory(DisplayName = "A proof beyond scenario and rule never reports proves-unreached")]
    [MemberData(nameof(StandingProofFiles))]
    // The MemberData values name each standing-proof file case.
    public void StandingProofNeverReportsProvesUnconfirmed(string file)
    {
        using var temp = MarksFixture.Prepare("proof-targets");

        var unconfirmed = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "proves-unreached");

        Assert.DoesNotContain(unconfirmed, finding => FileName(finding) == file);
    }

    /// <summary>A test proving a functional requirement reports mark-unknown.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "A test proving a functional requirement reports mark-unknown")]
    public void FunctionalRequirementProofReportsMarkUnresolved()
    {
        using var temp = MarksFixture.Prepare("proof-targets");

        var finding = Assert.Single(
            MarksFixture.WithCode(MarksFixture.Check(temp.Path), "mark-unknown"),
            finding => FileName(finding) == "FunctionalProofTests.cs");

        Assert.Contains("which is a functional requirement, not a quality requirement.", finding.Message);
        Assert.Equal("requirement/borrowing.borrow-form", finding.Subject);
    }

    /// <summary>A test proving a product decision reports mark-unknown.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "A test proving a product decision reports mark-unknown")]
    public void ProductDecisionProofReportsMarkUnresolved()
    {
        using var temp = MarksFixture.Prepare("proof-targets");

        var finding = Assert.Single(
            MarksFixture.WithCode(MarksFixture.Check(temp.Path), "mark-unknown"),
            finding => FileName(finding) == "ProductDecisionProofTests.cs");

        Assert.Contains("which is a product decision, not a technical decision.", finding.Message);
        Assert.Equal("decision/0001-loan-threshold", finding.Subject);
    }

    /// <summary>A test proving an aggregate reports mark-unknown.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "A test proving an aggregate reports mark-unknown")]
    public void AggregateProofReportsMarkUnresolved()
    {
        using var temp = MarksFixture.Prepare("proof-targets");

        var finding = Assert.Single(
            MarksFixture.WithCode(MarksFixture.Check(temp.Path), "mark-unknown"),
            finding => FileName(finding) == "AggregateProofTests.cs");

        Assert.Contains("which is a aggregate record", finding.Message);
        Assert.Contains("not a scenario or rule or requirement or decision or external-system or module-event or integration-event or litespec record.", finding.Message);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>A test proving an unknown provision reports mark-unknown.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "A test proving an unknown provision reports mark-unknown")]
    public void UnknownProvisionProofReportsMarkUnresolved()
    {
        using var temp = MarksFixture.Prepare("proof-targets");

        var finding = Assert.Single(
            MarksFixture.WithCode(MarksFixture.Check(temp.Path), "mark-unknown"),
            finding => FileName(finding) == "UnknownProvisionProofTests.cs");

        Assert.Contains("which matches no provision of the carried release.", finding.Message);
        Assert.Equal("litespec/backend/no-such-page#no-such-provision", finding.Subject);
    }

    /// <summary>A test proving a provision on an unapplied page reports mark-unknown.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "A test proving a provision on an unapplied page reports mark-unknown")]
    public void UnappliedProvisionProofReportsMarkUnresolved()
    {
        using var temp = MarksFixture.Prepare("proof-targets");

        var finding = Assert.Single(
            MarksFixture.WithCode(MarksFixture.Check(temp.Path), "mark-unknown"),
            finding => FileName(finding) == "UnappliedProvisionProofTests.cs");

        Assert.Contains("which sits on a page the project's stacks and extensions do not apply.", finding.Message);
        Assert.Equal("litespec/packs/svelte/stack#write-components-in-runes-mode", finding.Subject);
    }

    /// <summary>No other mark-unknown fires in the proof-targets fixture.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "No other mark-unknown fires in the proof-targets fixture")]
    public void NoOtherMarkUnresolvedFires()
    {
        using var temp = MarksFixture.Prepare("proof-targets");

        var unresolved = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "mark-unknown");

        Assert.Equal(5, unresolved.Count);
    }

    /// <summary>A scenario proof still verifies its use case.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "A scenario proof still verifies its use case")]
    public void ScenarioProofStillVerifies()
    {
        using var temp = MarksFixture.Prepare("proof-targets");
        CommitFixture(temp.Path);
        PointLedgerAtHead(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        Assert.Equal("verified", model.Completion["use-case/lending.borrow-copy"].Stage);
    }

    /// <summary>A quality-requirement proof does not verify a use case.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "A quality-requirement proof does not verify a use case")]
    public void QualityProofDoesNotVerify()
    {
        using var temp = MarksFixture.Prepare("proof-targets");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        Assert.NotEqual("verified", model.Completion["use-case/lending.extend-loan"].Stage);
    }

    /// <summary>Passing proving tests confirm the proves links of their proof targets.</summary>
    /// <proves>litespec/core/model#name-the-lowest-record-each-test-proves</proves>
    [Fact(DisplayName = "Passing proving tests confirm the proves links of their proof targets")]
    public void TestedAppearsForProofTargets()
    {
        using var temp = MarksFixture.Prepare("proof-targets");
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        using var document = JsonDocument.Parse(model.ToJson());
        var proves = document.RootElement.GetProperty("links").GetProperty("proves");

        AssertProven(proves, "requirement/borrowing.borrow-latency", passing: true);
        AssertProven(proves, "external-system/text-gateway", passing: true);
        AssertProven(proves, "decision/0002-store-loans-as-documents", passing: true);
        AssertProven(proves, "integration-event/loan-borrowed", passing: false);

        var query = JsonDocument.Parse(RecordQuery.Query(model, "requirement/borrowing.borrow-latency")!);
        var computed = query.RootElement.GetProperty("computed");

        Assert.Equal(2, computed.GetProperty("proves").GetArrayLength());
    }

    static void AssertProven(JsonElement proves, string claim, bool passing)
    {
        var links = proves.EnumerateArray()
            .Where(link => link.GetProperty("claim").GetString() == claim)
            .ToList();

        Assert.Contains(
            links,
            link => link.GetProperty("confirmed").GetBoolean()
                && link.GetProperty("passing").ValueKind == (passing ? JsonValueKind.True : JsonValueKind.False));
    }

    static string FileName(Finding finding) =>
        Path.GetFileName(finding.Path);

    static void CommitFixture(string root)
    {
        Assert.Equal(0, ProcessRunner.Git(root, "init").Status);
        Assert.Equal(0, ProcessRunner.Git(root, "config", "user.email", "litespec@example.com").Status);
        Assert.Equal(0, ProcessRunner.Git(root, "config", "user.name", "LiteSpec").Status);
        Assert.Equal(0, ProcessRunner.Git(root, "add", "-A").Status);
        var commit = ProcessRunner.Git(root, "-c", "commit.gpgsign=false", "commit", "-m", "Record the passing proof.");
        Assert.True(commit.Status == 0, commit.Error);
    }

    static void PointLedgerAtHead(string root)
    {
        var head = ProcessRunner.Git(root, "rev-parse", "HEAD");
        Assert.True(head.Status == 0, head.Error);

        var path = Path.Combine(root, ".litespec", "proof", "proofs.json");
        string? run;

        using (var ledger = JsonDocument.Parse(File.ReadAllText(path)))
        {
            run = ledger.RootElement
                .GetProperty("scenario/borrow-copy.borrowing-an-available-copy-succeeds")
                .GetProperty("run").GetString();
        }

        File.WriteAllText(
            path,
            "{\n"
            + "  \"scenario/borrow-copy.borrowing-an-available-copy-succeeds\": {\n"
            + $"    \"commit\": \"{head.Stdout.Trim()}\",\n"
            + "    \"outcome\": \"Passed\",\n"
            + $"    \"run\": \"{run}\"\n"
            + "  }\n"
            + "}\n");
    }
}
