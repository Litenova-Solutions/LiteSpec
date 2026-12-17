using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Diff;
using LiteSpec.Cli.Model.Tests;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Proof;

/// <summary>Proves LiteSpec rejects every hollow proof: each test writes a cheating proof into the library fixture and asserts the builder confirms nothing or a check reports the cheat.</summary>
public sealed class AdversarialProofMetaTests
{
    const string SuccessScenario = "scenario/borrow-copy.borrowing-an-available-copy-succeeds";
    const string RefusalScenario = "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses";
    const string DeadLetterScenario = "scenario/send-due-notice-on-loan-borrowed.producer-message-dead-letters";
    const string SuccessScenarioPath = ".litespec/behavior/modules/lending/aggregates/loans/success-scenario.yaml";
    const string RefusalScenarioPath = ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml";
    const string DeadLetterScenarioPath = ".litespec/behavior/modules/lending/aggregates/loans/dead-letter-scenario.yaml";
    const string BorrowCopyPath = ".litespec/behavior/modules/lending/aggregates/loans/use-cases/borrow-copy/borrow-copy.yaml";
    const string DriftScenarioPath = ".litespec/behavior/modules/lending/aggregates/loans/borrow-copy-proof-scenario.yaml";
    const string DriftProofPath = "apps/api/tests/Library.Acceptance.Tests/Proof/ProofScenarios.cs";
    const string MoneyRuleId = "rule/loan.late-fee-totals";
    const string MoneyRulePath = ".litespec/behavior/modules/lending/aggregates/loans/rules/late-fee-totals/late-fee-totals.yaml";

    /// <summary>A test dispatching the command and asserting only Assert.True(true) confirms nothing.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void TautologicalAssertionConfirmsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteSuccessScenario(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/TautologyProofTests.cs", TautologyFile);

        var model = Build(temp.Path);

        Assert.False(TestOf(model, "TautologyProofTests.BorrowingAnAvailableCopySucceeds").HasNonTrivialAssertion);
        Assert.DoesNotContain(model.Proves, link => link.Claim == SuccessScenario && link.Confirmed);
    }

    /// <summary>A test dispatching the command and calling an empty AssertPass helper confirms nothing.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void EmptyAssertionHelperConfirmsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteSuccessScenario(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/EmptyHelperProofTests.cs", EmptyHelperFile);

        var model = Build(temp.Path);

        Assert.False(TestOf(model, "EmptyHelperProofTests.BorrowingAnAvailableCopySucceeds").HasNonTrivialAssertion);
        Assert.DoesNotContain(model.Proves, link => link.Claim == SuccessScenario && link.Confirmed);
    }

    /// <summary>A refusal test naming the refusal code only inside Assert.NotEqual confirms nothing.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void NegatedRefusalAssertionConfirmsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, RefusalScenarioPath, RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/NegatedRefusalProofTests.cs", NegatedRefusalFile);

        var model = Build(temp.Path);

        Assert.Contains("lending.copy-not-available", TestOf(model, "NegatedRefusalProofTests.BorrowingAnUnavailableCopyRefuses").NegatedCodes);
        Assert.DoesNotContain(model.Proves, link => link.Claim == RefusalScenario && link.Confirmed);
    }

    /// <summary>A test pinning the command type with typeof and never dispatching it confirms nothing.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void PinnedTypeWithoutDispatchConfirmsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteSuccessScenario(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/PinnedTypeProofTests.cs", PinnedTypeFile);

        var model = Build(temp.Path);

        var test = TestOf(model, "PinnedTypeProofTests.BorrowingAnAvailableCopySucceeds");
        Assert.Empty(test.DispatchedTypes);
        Assert.DoesNotContain(model.Proves, link => link.Claim == SuccessScenario && link.Confirmed);
    }

    /// <summary>A test constructing the command and never dispatching it confirms nothing.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ConstructedCommandWithoutDispatchConfirmsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteSuccessScenario(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/ConstructedCommandProofTests.cs", ConstructedCommandFile);

        var model = Build(temp.Path);

        var test = TestOf(model, "ConstructedCommandProofTests.BorrowingAnAvailableCopySucceeds");
        Assert.Empty(test.DispatchedTypes);
        Assert.DoesNotContain(model.Proves, link => link.Claim == SuccessScenario && link.Confirmed);
    }

    /// <summary>A test naming the route in an unused constant and never requesting it confirms nothing.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void UnusedRouteConstantConfirmsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteSuccessScenario(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/UnusedRouteProofTests.cs", UnusedRouteFile);

        var model = Build(temp.Path);

        Assert.Empty(TestOf(model, "UnusedRouteProofTests.BorrowingAnAvailableCopySucceeds").RequestedRoutes);
        Assert.DoesNotContain(model.Proves, link => link.Claim == SuccessScenario && link.Confirmed);
    }

    /// <summary>A success test asserting only the HTTP status reports then-assertion-vague.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void StatusOnlySuccessReportsVagueAssertion()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteSuccessScenario(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/StatusOnlyProofTests.cs", StatusOnlyFile);

        var model = Build(temp.Path);

        Assert.Contains(model.Proves, link => link.Claim == SuccessScenario && link.Confirmed);
        Assert.Contains(
            Checker.Check(model).Findings,
            finding => finding.Code == "then-assertion-vague" && finding.Subject == SuccessScenario);
    }

    /// <summary>A dead-letter scenario test that never drains the outbox confirms nothing.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void DeadLetterScenarioWithoutDrainConfirmsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteDeadLetterRecords(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/DeadLetterNoDrainTests.cs", DeadLetterNoDrainFile);

        var model = Build(temp.Path);

        Assert.DoesNotContain(model.Proves, link => link.Claim == DeadLetterScenario && link.Confirmed);
    }

    /// <summary>A dead-letter scenario test that drains but never asserts the dead letter confirms nothing.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void DeadLetterScenarioWithDrainButNoDeadLetterAssertionConfirmsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteDeadLetterRecords(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/DeadLetterDrainOnlyTests.cs", DeadLetterDrainOnlyFile);

        var model = Build(temp.Path);

        var test = TestOf(model, "DeadLetterDrainOnlyTests.ProducerMessageDeadLetters");
        Assert.True(test.UsesOutboxDrain);
        Assert.False(test.AssertsDeadLetter);
        Assert.DoesNotContain(model.Proves, link => link.Claim == DeadLetterScenario && link.Confirmed);
    }

    /// <summary>A dead-letter scenario test that drains the outbox and asserts the dead letter confirms.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void GenuineDeadLetterProofConfirms()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteDeadLetterRecords(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/DeadLetterGenuineTests.cs", DeadLetterGenuineFile);

        var model = Build(temp.Path);

        var test = TestOf(model, "DeadLetterGenuineTests.ProducerMessageDeadLetters");
        Assert.True(test.UsesOutboxDrain);
        Assert.True(test.AssertsDeadLetter);
        Assert.Contains(model.Proves, link => link.Claim == DeadLetterScenario && link.Confirmed);
    }

    /// <summary>A GET probe on a command use case declaring POST reports probe-verb-drift.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void GetProbeOnCommandUseCaseReportsVerbMismatch()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = BuildProbeModel(temp.Path, ProbeScenarioJson("GET", "/api/lending/borrow-copy"));

        Assert.Contains(
            Checker.Check(model).Findings,
            finding => finding.Code == "probe-verb-drift" && finding.Subject == SuccessScenario);
    }

    /// <summary>A probe targeting a route the use case never declares reports probe-path-unknown.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeToUndeclaredRouteReportsPathUnknown()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = BuildProbeModel(temp.Path, ProbeScenarioJson("POST", "/api/lending/shelve-copy"));

        Assert.Contains(
            Checker.Check(model).Findings,
            finding => finding.Code == "probe-path-unknown" && finding.Subject == SuccessScenario);
    }

    /// <summary>A probe without a method is invalid and takes no default method.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeWithoutMethodIsInvalidAndUsesNoDefault()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = BuildProbeModel(temp.Path, ProbeWithoutMethodJson);

        var probe = Assert.Single(ProbeCollector.Collect(model, null, out var error));
        Assert.Null(error);
        Assert.Equal("", probe.Steps[0].Method);
        Assert.Contains("missing request.method", ProbeCollector.InvalidReasonOf(probe));
    }

    /// <summary>A probe without an expected status is invalid and takes no default status.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeWithoutStatusIsInvalidAndUsesNoDefault()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = BuildProbeModel(temp.Path, ProbeWithoutStatusJson);

        var probe = Assert.Single(ProbeCollector.Collect(model, null, out var error));
        Assert.Null(error);
        Assert.Equal(0, probe.Steps[0].Status);
        Assert.Contains("missing expect.status", ProbeCollector.InvalidReasonOf(probe));
    }

    /// <summary>A Markdown note citing a money rule under the withheld folder reports withheld-proof-missing.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void MarkdownWithheldCitationReportsMissingProof()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteMoneyRule(temp.Path);
        Write(
            temp.Path,
            ".litespec/proof/withheld/late-fee-notes.md",
            "# Late fee totals\n\nThis note cites rule/loan.late-fee-totals for a human reader.\n");

        var findings = Checker.Check(Build(temp.Path)).Findings;

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing" && finding.Subject == MoneyRuleId);
        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-execution-missing");
    }

    /// <summary>Structured withheld cases with no configured command report withheld-execution-missing.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void StructuredWithheldCasesWithoutCommandReportExecutionMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteMoneyRule(temp.Path);
        Write(
            temp.Path,
            ".litespec/proof/withheld/late-fee-cases.yaml",
            "cases:\n- cites: rule/loan.late-fee-totals\n  days: 3\n  fee: 1.5\n");

        var findings = Checker.Check(Build(temp.Path)).Findings;

        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-proof-missing" && finding.Subject == MoneyRuleId);
        Assert.Contains(findings, finding => finding.Code == "withheld-execution-missing");
    }

    /// <summary>Weakening a helper the proving test calls reports proof-hash-drift.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void WeakenedHelperReportsProofHashDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteSuccessScenario(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/HelperWeakeningProofTests.cs", HelperProofFile);
        var baseModel = Build(temp.Path);
        var baseTest = TestOf(baseModel, "HelperWeakeningProofTests.BorrowingAnAvailableCopySucceeds");

        Assert.Contains(baseModel.Proves, link => link.Claim == SuccessScenario && link.Confirmed);
        Assert.NotEqual("", baseTest.TransitiveHash);

        Write(
            temp.Path,
            "apps/api/tests/Library.Integration.Tests/Strength/HelperWeakeningProofTests.cs",
            HelperProofFile.Replace("Assert.NotNull(outcome);", string.Empty, StringComparison.Ordinal));
        var headModel = Build(temp.Path);
        var headTest = TestOf(headModel, "HelperWeakeningProofTests.BorrowingAnAvailableCopySucceeds");

        Assert.Equal(baseTest.MethodHash, headTest.MethodHash);
        Assert.NotEqual(baseTest.TransitiveHash, headTest.TransitiveHash);
        Assert.Contains(
            ProofChanges.Find(baseModel, headModel),
            finding => finding.Code == "proof-hash-drift" && finding.Subject == SuccessScenario);
    }

    /// <summary>Changing a scenario expectation beside implementation code with no Intent change reports scenario-expectation-drift.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void CoChangedExpectationReportsExpectationDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        var baseModel = PrepareDriftBase(temp.Path);

        TestRecords.Write(temp.Path, DriftScenarioPath, DriftScenarioJson("The loan is active for three weeks."));
        ChangeImplementation(temp.Path);
        var headModel = Build(temp.Path);

        Assert.Contains(
            ProofChanges.Find(baseModel, headModel),
            finding => finding.Code == "scenario-expectation-drift" && finding.Subject == SuccessScenario);
    }

    /// <summary>Changing a scenario expectation beside implementation code with an Intent change reports no expectation drift.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void CoChangedExpectationWithIntentChangeReportsNothing()
    {
        using var temp = ModelFixture.Prepare("small");
        var baseModel = PrepareDriftBase(temp.Path);

        TestRecords.Write(temp.Path, DriftScenarioPath, DriftScenarioJson("The loan is active for three weeks."));
        ChangeImplementation(temp.Path);
        ChangeIntent(temp.Path);
        var headModel = Build(temp.Path);

        Assert.DoesNotContain(
            ProofChanges.Find(baseModel, headModel),
            finding => finding.Code == "scenario-expectation-drift");
    }

    /// <summary>Writes the borrow-copy success scenario the cheating tests claim to prove.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void WriteSuccessScenario(string root) =>
        TestRecords.Write(root, SuccessScenarioPath, SuccessScenarioJson);

    /// <summary>Writes the background use case, the reaction running it, and its dead-letter scenario.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void WriteDeadLetterRecords(string root)
    {
        TestRecords.Write(root, ".litespec/behavior/modules/lending/aggregates/loans/use-cases/send-due-notice/send-due-notice.yaml", SendDueNoticeJson);
        TestRecords.Write(root, ".litespec/behavior/modules/lending/reactions/send-due-notice-on-loan-borrowed/send-due-notice-on-loan-borrowed.yaml", ReactionJson);
        TestRecords.Write(root, DeadLetterScenarioPath, DeadLetterScenarioJson);
    }

    /// <summary>Writes the money-risk calculation rule the withheld tests cite.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void WriteMoneyRule(string root) =>
        TestRecords.Write(root, MoneyRulePath, MoneyRuleJson);

    /// <summary>Writes the borrow-copy use case declaring POST on its route plus one scenario holding the given probe, then builds the model.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="scenarioJson">The scenario record holding the probe under test.</param>
    /// <returns>The built model holding the probe scenario.</returns>
    static ProjectModel BuildProbeModel(string root, string scenarioJson)
    {
        TestRecords.Write(root, BorrowCopyPath, BorrowCopyWithHttpJson);
        TestRecords.Write(root, SuccessScenarioPath, scenarioJson);

        return Build(root);
    }

    /// <summary>Writes the drift scenario and its steps proof, then builds the base model.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The base model whose scenario the head model changes.</returns>
    static ProjectModel PrepareDriftBase(string root)
    {
        TestRecords.Write(root, DriftScenarioPath, DriftScenarioJson("The loan is active."));
        Write(root, DriftProofPath, DriftProofFile);

        return Build(root);
    }

    /// <summary>Appends a comment to the borrow-copy handler so implementation code changes.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void ChangeImplementation(string root)
    {
        var path = Path.Combine(
            root,
            "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs");
        File.AppendAllText(path, "\n// The handler stamps the loan active.\n");
    }

    /// <summary>Changes the max-active-loans requirement statement so an Intent record changes.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void ChangeIntent(string root)
    {
        var path = Path.Combine(
            root,
            ".litespec", "intent", "problems", "slow-desk-loans", "features", "borrowing", "requirements", "max-active-loans", "max-active-loans.yaml");
        var text = File.ReadAllText(path).Replace("five", "six", StringComparison.Ordinal);
        File.WriteAllText(path, text);
    }

    /// <summary>The scanned test whose name ends with the given class and method suffix.</summary>
    /// <param name="model">The built model holding every scanned test.</param>
    /// <param name="suffix">The class and method suffix of the test to find.</param>
    /// <returns>The single matching scanned test.</returns>
    static CodeScenarioTest TestOf(ProjectModel model, string suffix) =>
        Assert.Single(model.Tests, test => test.Name.EndsWith(suffix, StringComparison.Ordinal));

    /// <summary>Builds the project model of the prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The built project model.</returns>
    static ProjectModel Build(string root) =>
        ModelBuilder.Build(ConsumerConfig.Load(root));

    /// <summary>Writes one text file under the prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="relative">The file path under the root, with forward slashes.</param>
    /// <param name="text">The file text to write.</param>
    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>The drift scenario record with the given then expectation.</summary>
    /// <param name="then">The then text the scenario states.</param>
    /// <returns>The scenario record JSON.</returns>
    static string DriftScenarioJson(string then) => $$"""
        {
          "type": "scenario",
          "id": "{{SuccessScenario}}",
          "title": "Borrowing an available copy succeeds",
          "given": "A copy sits available on its shelf.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.borrowed",
          "then": "{{then}}"
        }
        """;

    /// <summary>The probe scenario record sending the given method to the given path and expecting status 200.</summary>
    /// <param name="method">The probe HTTP method.</param>
    /// <param name="path">The probe path.</param>
    /// <returns>The scenario record JSON holding the probe.</returns>
    static string ProbeScenarioJson(string method, string path) => $$"""
        {
          "type": "scenario",
          "id": "{{SuccessScenario}}",
          "title": "Borrowing an available copy succeeds",
          "given": "A copy sits available on its shelf.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.borrowed",
          "then": "The loan is active.",
          "probe": {
            "request": { "method": "{{method}}", "path": "{{path}}" },
            "expect": { "status": 200 }
          }
        }
        """;

    const string SuccessScenarioJson = """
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

    const string RefusalScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses",
          "title": "Borrowing an unavailable copy refuses",
          "given": "A copy is lent out.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.copy-unavailable",
          "then": "The copy stays shelved."
        }
        """;

    const string DeadLetterScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/send-due-notice-on-loan-borrowed.producer-message-dead-letters",
          "title": "Producer message dead-letters",
          "given": "A borrowed loan raises its notice event.",
          "when": "The producer message delivery always refuses.",
          "result": "result/send-due-notice.sent",
          "then": "The notice message sits in the dead letter store."
        }
        """;

    const string SendDueNoticeJson = """
        {
          "type": "use-case",
          "id": "use-case/lending.send-due-notice",
          "title": "Send due notice",
          "kind": "command",
          "access": { "grant": "permission/borrow-copy", "tenant": "own" },
          "fulfills": ["requirement/borrowing.max-active-loans"],
          "via": ["entry-point/library-app"],
          "idempotency": { "mode": "none", "reason": "Each notice is sent once per loan." },
          "audit": { "exemptBecause": "Internal state transition covered by its aggregate lifecycle." },
          "steps": [{ "statement": "Send the due notice for the borrowed copy." }],
          "results": [{ "id": "result/send-due-notice.sent", "title": "Sent", "outcome": "success", "meaning": "The due notice is sent." }]
        }
        """;

    const string ReactionJson = """
        {
          "type": "reaction",
          "id": "reaction/lending.send-due-notice-on-loan-borrowed",
          "title": "Send Due Notice on Loan Borrowed",
          "triggeredBy": ["domain-event/loan.loan-borrowed"],
          "effects": [{ "runs": "use-case/lending.send-due-notice" }],
          "outcomes": [{ "name": "completed", "meaning": "The due notice was sent." }],
          "fulfills": ["requirement/borrowing.max-active-loans"]
        }
        """;

    const string BorrowCopyWithHttpJson = """
        {
          "type": "use-case",
          "id": "use-case/lending.borrow-copy",
          "title": "Borrow copy",
          "kind": "command",
          "access": { "grant": "permission/borrow-copy", "tenant": "own" },
          "fulfills": ["requirement/borrowing.max-active-loans"],
          "via": ["entry-point/library-app"],
          "raises": ["domain-event/loan.loan-borrowed"],
          "inputs": [
            { "name": "copyId", "meaning": "The copy the reader borrows.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller", "classification": "internal" },
            { "name": "readerId", "meaning": "The signed-in reader borrowing the copy.", "type": "id", "identifies": "actor/reader", "required": false, "origin": "verified-claim", "verifiedBy": "entry-point/library-app", "classification": "personal" }
          ],
          "idempotency": { "mode": "none", "reason": "Each call lends its own copy, and lending an unavailable copy is refused." },
          "audit": { "exemptBecause": "Internal state transition covered by its aggregate lifecycle." },
          "steps": [{ "statement": "The reader borrows the copy from the shelf." }],
          "results": [
            { "id": "result/borrow-copy.borrowed", "title": "Borrowed", "outcome": "success", "meaning": "The copy is lent." },
            { "id": "result/borrow-copy.copy-unavailable", "title": "Copy unavailable", "outcome": "refusal", "refusal": "refusal/lending.copy-not-available" }
          ],
          "http": { "method": "POST", "route": "/api/lending/borrow-copy" }
        }
        """;

    const string MoneyRuleJson = """
        {
          "type": "rule",
          "id": "rule/loan.late-fee-totals",
          "title": "Late fee totals",
          "kind": "calculation",
          "statement": "A late fee totals the days overdue times the daily rate.",
          "risk": ["money"],
          "governs": ["use-case/lending.borrow-copy"],
          "basedOn": [],
          "fulfills": ["requirement/borrowing.max-active-loans"]
        }
        """;

    const string ProbeWithoutMethodJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-available-copy-succeeds",
          "title": "Borrowing an available copy succeeds",
          "given": "A copy sits available on its shelf.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.borrowed",
          "then": "The loan is active.",
          "probe": {
            "request": { "path": "/api/lending/borrow-copy" },
            "expect": { "status": 200 }
          }
        }
        """;

    const string ProbeWithoutStatusJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-available-copy-succeeds",
          "title": "Borrowing an available copy succeeds",
          "given": "A copy sits available on its shelf.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.borrowed",
          "then": "The loan is active.",
          "probe": {
            "request": { "method": "POST", "path": "/api/lending/borrow-copy" },
            "expect": { "fields": [{ "path": "/state", "present": true }] }
          }
        }
        """;

    const string TautologyFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class TautologyProofTests(TestApi api)
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public async Task BorrowingAnAvailableCopySucceeds()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var gateway = scope.ServiceProvider.GetRequiredService<ICommandGateway>();
                var outcome = await gateway.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                Assert.True(true);
            }
        }
        """;

    const string EmptyHelperFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class EmptyHelperProofTests(TestApi api)
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public async Task BorrowingAnAvailableCopySucceeds()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var gateway = scope.ServiceProvider.GetRequiredService<ICommandGateway>();
                var outcome = await gateway.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                AssertPass();
            }

            static void AssertPass()
            {
            }
        }
        """;

    const string NegatedRefusalFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class NegatedRefusalProofTests(TestApi api)
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            [Fact]
            public async Task BorrowingAnUnavailableCopyRefuses()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var gateway = scope.ServiceProvider.GetRequiredService<ICommandGateway>();
                var outcome = await gateway.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                Assert.NotEqual("lending.copy-not-available", outcome.Code);
            }
        }
        """;

    const string PinnedTypeFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class PinnedTypeProofTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public void BorrowingAnAvailableCopySucceeds()
            {
                var kind = typeof(BorrowCopyCommand);
                Assert.NotNull(kind);
            }
        }
        """;

    const string ConstructedCommandFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class ConstructedCommandProofTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public void BorrowingAnAvailableCopySucceeds()
            {
                var command = new BorrowCopyCommand { CopyId = "copy-1" };
                Assert.NotNull(command);
            }
        }
        """;

    const string UnusedRouteFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class UnusedRouteProofTests
        {
            const string BorrowCopyRoute = "/api/lending/borrow-copy";

            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public void BorrowingAnAvailableCopySucceeds()
            {
                Assert.Equal("/api/lending/borrow-copy", BorrowCopyRoute);
            }
        }
        """;

    const string StatusOnlyFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class StatusOnlyProofTests(TestApi api)
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public async Task BorrowingAnAvailableCopySucceeds()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var gateway = scope.ServiceProvider.GetRequiredService<ICommandGateway>();
                var outcome = await gateway.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                Assert.Equal(200, outcome.StatusCode);
            }
        }
        """;

    const string DeadLetterNoDrainFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class DeadLetterNoDrainTests(TestApi api)
        {
            /// <proves>scenario/send-due-notice-on-loan-borrowed.producer-message-dead-letters</proves>
            [Fact]
            public async Task ProducerMessageDeadLetters()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var mediator = scope.ServiceProvider.GetRequiredService<ICommandMediator>();
                var outcome = await mediator.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                Assert.NotNull(outcome);
            }
        }
        """;

    const string DeadLetterDrainOnlyFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class DeadLetterDrainOnlyTests(TestApi api)
        {
            /// <proves>scenario/send-due-notice-on-loan-borrowed.producer-message-dead-letters</proves>
            [Fact]
            public async Task ProducerMessageDeadLetters()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var mediator = scope.ServiceProvider.GetRequiredService<ICommandMediator>();
                var harness = scope.ServiceProvider.GetRequiredService<IOutboxTestHarness>();
                var outcome = await mediator.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                await harness.DrainOutboxAsync();
                Assert.NotNull(outcome);
            }
        }
        """;

    const string DeadLetterGenuineFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class DeadLetterGenuineTests(TestApi api)
        {
            /// <proves>scenario/send-due-notice-on-loan-borrowed.producer-message-dead-letters</proves>
            [Fact]
            public async Task ProducerMessageDeadLetters()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var mediator = scope.ServiceProvider.GetRequiredService<ICommandMediator>();
                var harness = scope.ServiceProvider.GetRequiredService<IOutboxTestHarness>();
                var outcome = await mediator.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                await harness.DrainOutboxAsync();
                var deadLetter = await harness.AssertDeadLetteredAsync<LoanBorrowedIntegrationEvent>();
                Assert.NotNull(outcome);
                Assert.NotNull(deadLetter);
            }
        }
        """;

    const string HelperProofFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class HelperWeakeningProofTests(TestApi api)
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public async Task BorrowingAnAvailableCopySucceeds()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var gateway = scope.ServiceProvider.GetRequiredService<ICommandGateway>();
                var outcome = await gateway.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                AssertLoanIsActive(outcome);
            }

            static void AssertLoanIsActive(object outcome)
            {
                Assert.NotNull(outcome);
            }
        }
        """;

    const string DriftProofFile = """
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
}
