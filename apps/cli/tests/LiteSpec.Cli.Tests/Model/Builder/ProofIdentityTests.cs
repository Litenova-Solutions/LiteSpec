using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Proof;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Builder;

/// <summary>Proves tests match runs by fully qualified name, never by bare method name.</summary>
public sealed class ProofIdentityTests
{
    const string ScenarioId = "scenario/borrow-copy.borrowing-an-available-copy-succeeds";
    /// <summary>A passing run for another class's same-named method leaves the scenario awaiting its run.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void SameMethodNameInAnotherClassDoesNotVerify()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteScenario(temp.Path);
        WriteProof(temp.Path);
        WriteTrx(temp.Path, "Library.Acceptance.Tests.Shadow.ShadowScenarios.Borrowing_an_available_copy_succeeds");

        using var document = Build(temp.Path);
        var root = document.RootElement;

        Assert.Equal("coded", CompletionOf(root, "use-case/lending.borrow-copy").GetProperty("stage").GetString());

        var link = ProvesLink(root, "scenario/borrow-copy.borrowing-an-available-copy-succeeds");

        Assert.True(link.GetProperty("confirmed").GetBoolean());
        Assert.Equal(JsonValueKind.Null, link.GetProperty("passing").ValueKind);
    }

    /// <summary>A data-row suffix on the run's test name still matches the scenario's test.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void DataRowArgumentsAreIgnoredInProofIdentity()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteScenario(temp.Path);
        WriteProof(temp.Path);
        WriteTrx(temp.Path, "Library.Acceptance.Tests.Proof.ProofScenarios.Borrowing_an_available_copy_succeeds (Data Row 0)");

        using var document = Build(temp.Path);
        var root = document.RootElement;

        Assert.Equal("verified", CompletionOf(root, "use-case/lending.borrow-copy").GetProperty("stage").GetString());

        var link = ProvesLink(root, "scenario/borrow-copy.borrowing-an-available-copy-succeeds");

        Assert.True(link.GetProperty("confirmed").GetBoolean());
        Assert.True(link.GetProperty("passing").GetBoolean());
    }

    /// <summary>A proves mark carrying a proof plane still claims the bare scenario and verifies it.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void PlaneMarkStillVerifiesScenario()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteScenario(temp.Path);
        Write(root: temp.Path, "apps/api/tests/Library.Acceptance.Tests/Proof/ProofScenarios.cs", PlaneProofFile);
        WriteTrx(temp.Path, "Library.Acceptance.Tests.Proof.ProofScenarios.Borrowing_an_available_copy_succeeds");

        using var document = Build(temp.Path);
        var root = document.RootElement;

        Assert.Equal("verified", CompletionOf(root, "use-case/lending.borrow-copy").GetProperty("stage").GetString());

        var link = ProvesLink(root, "scenario/borrow-copy.borrowing-an-available-copy-succeeds");

        Assert.True(link.GetProperty("confirmed").GetBoolean());
        Assert.True(link.GetProperty("passing").GetBoolean());
    }

    /// <summary>TrySplitFacet splits a proves plane on scenario and rule claims and keeps every other number sign whole.</summary>
    /// <param name="raw">The identifier as written.</param>
    /// <param name="verb">The mark verb.</param>
    /// <param name="expectedValid">The expected result for the case.</param>
    /// <param name="expectedBase">The expected bare identifier.</param>
    /// <param name="expectedFacet">The expected facet, or null.</param>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Theory]
    [InlineData("scenario/borrow-copy.borrowing-an-available-copy-succeeds#domain", MarkVerb.Proves, true, "scenario/borrow-copy.borrowing-an-available-copy-succeeds", "domain")]
    [InlineData("scenario/borrow-copy.borrowing-an-available-copy-succeeds#live", MarkVerb.Proves, true, "scenario/borrow-copy.borrowing-an-available-copy-succeeds", "live")]
    [InlineData("rule/lending.loan-period#http", MarkVerb.Proves, true, "rule/lending.loan-period", "http")]
    [InlineData("scenario/borrow-copy.borrowing-an-available-copy-succeeds", MarkVerb.Proves, true, "scenario/borrow-copy.borrowing-an-available-copy-succeeds", null)]
    [InlineData("scenario/borrow-copy.borrowing-an-available-copy-succeeds#bogus", MarkVerb.Proves, true, "scenario/borrow-copy.borrowing-an-available-copy-succeeds", "bogus")]
    [InlineData("scenario/borrow-copy.borrowing-an-available-copy-succeeds#Domain", MarkVerb.Proves, false, "scenario/borrow-copy.borrowing-an-available-copy-succeeds#Domain", null)]
    [InlineData("scenario/borrow-copy.borrowing-an-available-copy-succeeds#", MarkVerb.Proves, false, "scenario/borrow-copy.borrowing-an-available-copy-succeeds#", null)]
    [InlineData("scenario/borrow-copy.borrowing-an-available-copy-succeeds#http#live", MarkVerb.Proves, false, "scenario/borrow-copy.borrowing-an-available-copy-succeeds#http#live", null)]
    [InlineData("litespec/core/model#compute-proof-statuses-in-the-builder", MarkVerb.Proves, true, "litespec/core/model#compute-proof-statuses-in-the-builder", null)]
    [InlineData("lending/conventions#some-convention", MarkVerb.Proves, true, "lending/conventions#some-convention", null)]
    [InlineData("requirement/borrowing.borrow-latency#state", MarkVerb.Proves, true, "requirement/borrowing.borrow-latency#state", null)]
    [InlineData("use-case/lending.borrow-copy#inputs", MarkVerb.Proves, true, "use-case/lending.borrow-copy#inputs", null)]
    public void TrySplitFacetSplitsProvesPlanes(string raw, MarkVerb verb, bool expectedValid, string expectedBase, string? expectedFacet)
    {
        var valid = Identifiers.TrySplitFacet(raw, verb, out var baseId, out var facet);

        Assert.Equal(expectedValid, valid);
        Assert.Equal(expectedBase, baseId);
        Assert.Equal(expectedFacet, facet);
    }

    /// <summary>A parsed proves mark reads its plane apart from the bare scenario it claims.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ParsedProvesMarkReadsItsPlane()
    {
        var planned = new ParsedMark(MarkVerb.Proves, "scenario/borrow-copy.borrowing-an-available-copy-succeeds#integration", 0, false);
        var bare = new ParsedMark(MarkVerb.Proves, "scenario/borrow-copy.borrowing-an-available-copy-succeeds", 0, false);
        var implemented = new ParsedMark(MarkVerb.Implements, "use-case/lending.borrow-copy#inputs", 0, false);

        Assert.Equal("scenario/borrow-copy.borrowing-an-available-copy-succeeds", planned.RecordId);
        Assert.Equal("integration", planned.Plane);
        Assert.Null(bare.Plane);
        Assert.Null(implemented.Plane);
        Assert.False(Identifiers.IsProofPlane("bogus"));
        Assert.True(Identifiers.IsProofPlane("live"));
    }

    /// <summary>A proof plane meets a declared minimum only at that plane or a wider one.</summary>
    /// <param name="plane">The proof plane of the confirming proof, or null for a bare mark.</param>
    /// <param name="minPlane">The lowest plane the scenario declares, or null.</param>
    /// <param name="expected">The expected verdict for the case.</param>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Theory]
    [InlineData(null, null, true)]
    [InlineData("domain", null, true)]
    [InlineData(null, "domain", false)]
    [InlineData("domain", "domain", true)]
    [InlineData("domain", "http", false)]
    [InlineData("http", "http", true)]
    [InlineData("live", "http", true)]
    [InlineData("bogus", "http", false)]
    [InlineData("http", "bogus", false)]
    [InlineData("", "http", false)]
    public void MeetsMinimumPlaneReadsPlaneOrder(string? plane, string? minPlane, bool expected) =>
        Assert.Equal(expected, Identifiers.MeetsMinimumPlane(plane, minPlane));

    /// <summary>A first passing proof below the scenario's declared minimum plane reads stale and records its plane.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void PassingProofBelowMinimumPlaneReadsStale()
    {
        using var temp = TestCli.Temp("proof");
        var config = ConsumerConfig.Load(temp.Path);
        var ledger = ProofLedger.Empty();

        Assert.True(ledger.Stale(ScenarioId, "run-1", "commit-1", new ProofFreshness(config), "domain", "http"));
        Assert.Equal("domain", ledger.Entries[ScenarioId].Plane);
    }

    /// <summary>A bare proves mark meets no declared minimum plane.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void BareProofBelowDeclaredMinimumReadsStale()
    {
        using var temp = TestCli.Temp("proof");
        var config = ConsumerConfig.Load(temp.Path);
        var ledger = ProofLedger.Empty();

        Assert.True(ledger.Stale(ScenarioId, "run-1", "commit-1", new ProofFreshness(config), null, "domain"));
    }

    /// <summary>A passing proof at or above the declared minimum plane reads fresh and the ledger saves and reads back its plane.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void PassingProofAtMinimumPlaneRecordsItsPlane()
    {
        using var temp = TestCli.Temp("proof");
        var config = ConsumerConfig.Load(temp.Path);
        var ledger = ProofLedger.Empty();

        Assert.False(ledger.Stale(ScenarioId, "run-1", "commit-1", new ProofFreshness(config), "live", "http"));
        ledger.Save(config);

        using var saved = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(temp.Path, ".litespec", "proof", "proofs.json")));

        Assert.Equal("live", saved.RootElement.GetProperty(ScenarioId).GetProperty("plane").GetString());

        var loaded = ProofLedger.Load(config);

        Assert.Equal("live", loaded.Entries[ScenarioId].Plane);
    }

    /// <summary>A ledger entry written before proof planes reads with no plane.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void LedgerEntryWithoutPlaneReadsNull()
    {
        using var temp = TestCli.Temp("proof");
        var folder = Path.Combine(temp.Path, ".litespec", "proof");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "proofs.json"),
            $$"""{ "{{ScenarioId}}": { "commit": "commit-1", "outcome": "Passed", "run": "run-1", "treeHash": "" } }""");

        var ledger = ProofLedger.Load(ConsumerConfig.Load(temp.Path));

        Assert.Empty(ledger.Problems);
        Assert.Null(ledger.Entries[ScenarioId].Plane);
    }

    /// <summary>A passing proof below the scenario's declared minimum plane leaves the scenario unverified in the built model.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void PlaneBelowScenarioMinimumDoesNotVerifyInBuiltModel()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteMinPlaneScenario(temp.Path);
        Write(root: temp.Path, "apps/api/tests/Library.Acceptance.Tests/Proof/ProofScenarios.cs", DomainPlaneProofFile);
        WriteTrx(temp.Path, "Library.Acceptance.Tests.Proof.ProofScenarios.Borrowing_an_available_copy_succeeds");

        using var document = Build(temp.Path);
        var root = document.RootElement;

        Assert.Equal("coded", CompletionOf(root, "use-case/lending.borrow-copy").GetProperty("stage").GetString());

        var link = ProvesLink(root, "scenario/borrow-copy.borrowing-an-available-copy-succeeds");

        Assert.True(link.GetProperty("confirmed").GetBoolean());
        Assert.True(link.GetProperty("passing").GetBoolean());
    }

    /// <summary>A passing proof at the scenario's declared minimum plane verifies the scenario in the built model.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void PlaneAtScenarioMinimumVerifiesInBuiltModel()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteMinPlaneScenario(temp.Path);
        Write(root: temp.Path, "apps/api/tests/Library.Acceptance.Tests/Proof/ProofScenarios.cs", HttpPlaneProofFile);
        WriteTrx(temp.Path, "Library.Acceptance.Tests.Proof.ProofScenarios.Borrowing_an_available_copy_succeeds");

        using var document = Build(temp.Path);
        var root = document.RootElement;

        Assert.Equal("verified", CompletionOf(root, "use-case/lending.borrow-copy").GetProperty("stage").GetString());

        var link = ProvesLink(root, "scenario/borrow-copy.borrowing-an-available-copy-succeeds");

        Assert.True(link.GetProperty("confirmed").GetBoolean());
        Assert.True(link.GetProperty("passing").GetBoolean());
    }

    /// <summary>A proof plane outside the closed vocabulary is not recorded in the ledger.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void InvalidPlaneIsNotRecorded()
    {
        using var temp = TestCli.Temp("proof");
        var config = ConsumerConfig.Load(temp.Path);
        var ledger = ProofLedger.Empty();

        Assert.False(ledger.Stale(ScenarioId, "run-1", "commit-1", new ProofFreshness(config), "bogus"));
        Assert.Null(ledger.Entries[ScenarioId].Plane);
        ledger.Save(config);

        using var saved = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(temp.Path, ".litespec", "proof", "proofs.json")));

        Assert.False(saved.RootElement.GetProperty(ScenarioId).TryGetProperty("plane", out _));
    }

    static void WriteScenario(string root) =>
        TestRecords.Write(root, ".litespec/behavior/modules/lending/aggregates/loans/borrow-copy-proof-scenario.yaml", ScenarioJson);

    static void WriteMinPlaneScenario(string root) =>
        TestRecords.Write(root, ".litespec/behavior/modules/lending/aggregates/loans/borrow-copy-proof-scenario.yaml", ScenarioMinPlaneJson);

    static void WriteProof(string root) =>
        Write(root, "apps/api/tests/Library.Acceptance.Tests/Proof/ProofScenarios.cs", ProofFile);

    static void WriteTrx(string root, string testName)
    {
        var folder = Path.Combine(root, "TestResults");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "results.trx"), TrxFile(testName));
    }

    static JsonElement ProvesLink(JsonElement root, string claim)
    {
        foreach (var link in root.GetProperty("links").GetProperty("proves").EnumerateArray())
        {
            if (link.GetProperty("claim").GetString() == claim)
            {
                return link;
            }
        }

        throw new InvalidOperationException($"No proves link claims '{claim}'.");
    }

    static JsonElement CompletionOf(JsonElement root, string id) =>
        root.GetProperty("records").EnumerateArray()
            .Single(record => record.GetProperty("id").GetString() == id)
            .GetProperty("completion");

    static JsonDocument Build(string root)
    {
        var config = ConsumerConfig.Load(root);
        var model = ModelBuilder.Build(config);

        return JsonDocument.Parse(model.ToJson());
    }

    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    static string TrxFile(string testName) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n"
        + "<TestRun name=\"Fixture TRX run\" xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\">\n"
        + "  <Results>\n"
        + $"    <UnitTestResult testName=\"{testName}\" outcome=\"Passed\" />\n"
        + "  </Results>\n"
        + "</TestRun>\n";

    const string ScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-available-copy-succeeds",
          "title": "Borrowing an available copy succeeds",
          "given": "A copy sits available on its shelf.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.borrowed",
          "then": "The loan is active."
        }
        """;

    const string ProofFile = """
        namespace Library.Acceptance.Tests.Proof;

        public sealed class ProofScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            public Task Borrowing_an_available_copy_succeeds() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new BorrowCopySteps().TheLoanIsActive());
        }
        """;

    const string PlaneProofFile = """
        namespace Library.Acceptance.Tests.Proof;

        public sealed class ProofScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds#integration</proves>
            public Task Borrowing_an_available_copy_succeeds() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new BorrowCopySteps().TheLoanIsActive());
        }
        """;

    const string ScenarioMinPlaneJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-available-copy-succeeds",
          "title": "Borrowing an available copy succeeds",
          "given": "A copy sits available on its shelf.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.borrowed",
          "then": "The loan is active.",
          "minPlane": "http"
        }
        """;

    const string DomainPlaneProofFile = """
        namespace Library.Acceptance.Tests.Proof;

        public sealed class ProofScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds#domain</proves>
            public Task Borrowing_an_available_copy_succeeds() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new BorrowCopySteps().TheLoanIsActive());
        }
        """;

    const string HttpPlaneProofFile = """
        namespace Library.Acceptance.Tests.Proof;

        public sealed class ProofScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds#http</proves>
            public Task Borrowing_an_available_copy_succeeds() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new BorrowCopySteps().TheLoanIsActive());
        }
        """;
}
