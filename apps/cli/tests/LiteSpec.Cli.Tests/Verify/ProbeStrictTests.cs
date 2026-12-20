using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Proof;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Verify.Full;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Verify.Probes;

/// <summary>Proves strict probe parsing, probe contract checks, executed withheld proofs, and factory verify mode.</summary>
/// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
public sealed class ProbeStrictTests
{
    /// <summary>The use case every hand-built probe scenario sits under.</summary>
    private const string UseCaseId = "use-case/lending.borrow-copy";

    /// <summary>The scenario file every hand-built probe record names.</summary>
    private const string ScenarioFile = "borrow-copy.yaml";

    /// <summary>A probe step without a method stays empty and names the missing method as its invalid reason, never as GET.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void MissingMethodStaysEmptyAndIsNamedInvalid()
    {
        var probe = SingleProbe("""{"probe": {"request": {"path": "/api/loans"}, "expect": {"status": 200}}}""");

        Assert.Equal("", probe.Method);
        Assert.Equal("", probe.Steps[0].Method);
        Assert.Contains("missing request.method", ProbeCollector.InvalidReasonOf(probe), StringComparison.Ordinal);
    }

    /// <summary>A probe step without a path stays empty and names the missing path as its invalid reason.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void MissingPathStaysEmptyAndIsNamedInvalid()
    {
        var probe = SingleProbe("""{"probe": {"request": {"method": "POST"}, "expect": {"status": 201}}}""");

        Assert.Equal("", probe.Path);
        Assert.Contains("missing request.path", ProbeCollector.InvalidReasonOf(probe), StringComparison.Ordinal);
    }

    /// <summary>A probe step without an expected status stays at zero and names the missing status, never as 200.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void MissingExpectStatusStaysZeroAndIsNamedInvalid()
    {
        var probe = SingleProbe("""{"probe": {"request": {"method": "POST", "path": "/api/loans"}, "expect": {"fields": []}}}""");

        Assert.Equal(0, probe.Status);
        Assert.Contains("missing expect.status", ProbeCollector.InvalidReasonOf(probe), StringComparison.Ordinal);
    }

    /// <summary>A probe object with neither request nor expect names every missing member.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeWithoutRequestOrExpectNamesEveryGap()
    {
        var probe = SingleProbe("""{"probe": {}}""");
        var reason = ProbeCollector.InvalidReasonOf(probe);

        Assert.NotNull(reason);
        Assert.Contains("missing request.method", reason, StringComparison.Ordinal);
        Assert.Contains("missing request.path", reason, StringComparison.Ordinal);
        Assert.Contains("missing expect.status", reason, StringComparison.Ordinal);
    }

    /// <summary>A complete single-step probe carries its method, path, and status as written and is not invalid.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void CompleteProbeIsNotInvalid()
    {
        var probe = SingleProbe("""{"probe": {"request": {"method": "POST", "path": "/api/loans"}, "expect": {"status": 201}}}""");

        Assert.Equal("POST", probe.Method);
        Assert.Equal("/api/loans", probe.Path);
        Assert.Equal(201, probe.Status);
        Assert.Null(ProbeCollector.InvalidReasonOf(probe));
    }

    /// <summary>A multi-step probe names the step that carries the gap, and a complete multi-step probe is not invalid.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void MultiStepProbeNamesTheStepWithTheGap()
    {
        var incomplete = SingleProbe(
            """
            {"probe": {"steps": [
              {"request": {"method": "POST", "path": "/api/loans"}, "expect": {"status": 201}},
              {"request": {"path": "/api/loans/l42/extend"}, "expect": {"status": 200}}
            ]}}
            """);

        Assert.Equal(2, incomplete.Steps.Count);
        Assert.Contains("step 2: missing request.method", ProbeCollector.InvalidReasonOf(incomplete), StringComparison.Ordinal);

        var complete = SingleProbe(
            """
            {"probe": {"steps": [
              {"request": {"method": "POST", "path": "/api/loans"}, "expect": {"status": 201}},
              {"request": {"method": "POST", "path": "/api/loans/l42/extend"}, "expect": {"status": 200}}
            ]}}
            """);

        Assert.Null(ProbeCollector.InvalidReasonOf(complete));
    }

    /// <summary>An expected status outside the HTTP range is invalid, at both ends of the range.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void StatusOutsideHttpRangeIsInvalid()
    {
        var below = SingleProbe("""{"probe": {"request": {"method": "GET", "path": "/api/loans"}, "expect": {"status": 99}}}""");
        var above = SingleProbe("""{"probe": {"request": {"method": "GET", "path": "/api/loans"}, "expect": {"status": 600}}}""");

        Assert.Contains("expect.status 99 is outside 100 to 599", ProbeCollector.InvalidReasonOf(below), StringComparison.Ordinal);
        Assert.Contains("expect.status 600 is outside 100 to 599", ProbeCollector.InvalidReasonOf(above), StringComparison.Ordinal);
    }

    /// <summary>Collection skips a derived scenario holding a probe and a scenario holding no probe, and keeps the written one.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void CollectSkipsDerivedAndProbelessScenarios()
    {
        using var temp = TestCli.Temp("probe-strict");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ScenarioRecord(
                "scenario/borrow-copy.borrowing-succeeds",
                UseCaseId,
                """{"probe": {"request": {"method": "POST", "path": "/api/loans"}, "expect": {"status": 201}}}"""),
            ScenarioRecord(
                "scenario/borrow-copy.derived-probe",
                UseCaseId,
                """{"probe": {"request": {"method": "POST", "path": "/api/loans"}, "expect": {"status": 201}}}""",
                derived: true),
            ScenarioRecord("scenario/borrow-copy.no-probe", UseCaseId, """{"given": "A reader holds a copy."}"""));

        var probes = ProbeCollector.Collect(model, null, out var error);

        Assert.Null(error);
        Assert.Single(probes);
        Assert.Equal("scenario/borrow-copy.borrowing-succeeds", probes[0].ScenarioId);
    }

    /// <summary>Collection narrowed to an unknown use case reports the usage error, and narrowed to a known one keeps only its probes.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void CollectNarrowsByUseCaseAndRejectsUnknownUseCase()
    {
        using var temp = TestCli.Temp("probe-strict");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCaseRecord("""{"kind": "command", "http": {"method": "POST", "route": "/api/loans"}}"""),
            ScenarioRecord(
                "scenario/borrow-copy.borrowing-succeeds",
                UseCaseId,
                """{"probe": {"request": {"method": "POST", "path": "/api/loans"}, "expect": {"status": 201}}}"""),
            ScenarioRecord(
                "scenario/return-copy.returning-succeeds",
                "use-case/lending.return-copy",
                """{"probe": {"request": {"method": "POST", "path": "/api/returns"}, "expect": {"status": 200}}}"""));

        var unknown = ProbeCollector.Collect(model, "use-case/lending.mystery", out var error);
        var narrowed = ProbeCollector.Collect(model, UseCaseId, out var knownError);

        Assert.Empty(unknown);
        Assert.Contains("Unknown use case 'use-case/lending.mystery'", error, StringComparison.Ordinal);
        Assert.Null(knownError);
        Assert.Single(narrowed);
        Assert.Equal(UseCaseId, narrowed[0].OwnerId);
    }

    /// <summary>A GET probe on a use case that declares POST reports probe-verb-drift under the scenario.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void GetProbeOnCommandUseCaseReportsVerbMismatch()
    {
        var findings = ContractFindings(
            """{"kind": "command", "http": {"method": "POST", "route": "/api/loans"}}""",
            """{"probe": {"request": {"method": "GET", "path": "/api/loans"}, "expect": {"status": 200}}}""");

        Assert.Contains(findings, finding => finding.Code == "probe-verb-drift"
            && finding.Subject == "scenario/borrow-copy.borrowing-succeeds");
        Assert.DoesNotContain(findings, finding => finding.Code == "probe-path-unknown");
    }

    /// <summary>A probe naming the declared method and route reports no contract finding.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeNamingDeclaredMethodAndRoutePasses()
    {
        var findings = ContractFindings(
            """{"kind": "command", "http": {"method": "POST", "route": "/api/loans"}}""",
            """{"probe": {"request": {"method": "POST", "path": "/api/loans"}, "expect": {"status": 201}}}""");

        Assert.Empty(findings);
    }

    /// <summary>A probe path matching no declared route reports probe-path-unknown, with a literal segment count mismatch included.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbePathOutsideDeclaredRoutesReportsPathUnknown()
    {
        var findings = ContractFindings(
            """{"kind": "command", "http": {"method": "POST", "route": "/api/loans/{loanId}"}}""",
            """{"probe": {"request": {"method": "POST", "path": "/api/copies"}, "expect": {"status": 201}}}""");

        Assert.Contains(findings, finding => finding.Code == "probe-path-unknown"
            && finding.Subject == "scenario/borrow-copy.borrowing-succeeds");
        Assert.DoesNotContain(findings, finding => finding.Code == "probe-verb-drift");
    }

    /// <summary>A probe path matches a declared parameter segment, a query string aside, and literal segments apart from case.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbePathMatchesParameterSegmentQueryAndCase()
    {
        var useCase = """{"kind": "command", "http": {"method": "POST", "route": "/api/loans/{loanId}"}}""";

        Assert.Empty(ContractFindings(
            useCase,
            """{"probe": {"request": {"method": "POST", "path": "/api/loans/l42"}, "expect": {"status": 201}}}"""));
        Assert.Empty(ContractFindings(
            useCase,
            """{"probe": {"request": {"method": "POST", "path": "/api/loans/l42?expand=true"}, "expect": {"status": 201}}}"""));
        Assert.Empty(ContractFindings(
            useCase,
            """{"probe": {"request": {"method": "POST", "path": "/API/Loans/L42"}, "expect": {"status": 201}}}"""));
    }

    /// <summary>A multi-step probe that never uses the declared method reports probe-verb-drift, and one step using it passes.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void MultiStepProbeMustUseDeclaredMethodSomewhere()
    {
        var useCase = """{"kind": "command", "http": {"method": "POST", "route": "/api/loans/{loanId}"}}""";
        var readOnly = ContractFindings(
            useCase,
            """
            {"probe": {"steps": [
              {"request": {"method": "GET", "path": "/api/loans/l42"}, "expect": {"status": 200}},
              {"request": {"method": "GET", "path": "/api/loans/l42"}, "expect": {"status": 200}}
            ]}}
            """);
        var withPost = ContractFindings(
            useCase,
            """
            {"probe": {"steps": [
              {"request": {"method": "POST", "path": "/api/loans/l42"}, "expect": {"status": 200}},
              {"request": {"method": "GET", "path": "/api/loans/l42"}, "expect": {"status": 200}}
            ]}}
            """);

        Assert.Contains(readOnly, finding => finding.Code == "probe-verb-drift");
        Assert.DoesNotContain(readOnly, finding => finding.Code == "probe-path-unknown");
        Assert.Empty(withPost);
    }

    /// <summary>A multi-step probe whose steps never target a declared route reports probe-path-unknown.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void MultiStepProbeMustTargetDeclaredRouteSomewhere()
    {
        var findings = ContractFindings(
            """{"kind": "command", "http": {"method": "POST", "route": "/api/loans/{loanId}"}}""",
            """
            {"probe": {"steps": [
              {"request": {"method": "POST", "path": "/api/copies"}, "expect": {"status": 201}},
              {"request": {"method": "GET", "path": "/api/copies/c9"}, "expect": {"status": 200}}
            ]}}
            """);

        Assert.Contains(findings, finding => finding.Code == "probe-path-unknown");
        Assert.DoesNotContain(findings, finding => finding.Code == "probe-verb-drift");
    }

    /// <summary>An incomplete probe reports no contract finding, because no method or path stands to judge.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void IncompleteProbeReportsNoContractFinding()
    {
        var findings = ContractFindings(
            """{"kind": "command", "http": {"method": "POST", "route": "/api/loans"}}""",
            """{"probe": {"request": {"path": "/api/copies"}, "expect": {"status": 200}}}""");

        Assert.Empty(findings);
    }

    /// <summary>A probe under a use case declaring no HTTP method or route reports no contract finding.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeUnderUseCaseWithoutHttpDeclarationPasses()
    {
        var findings = ContractFindings(
            """{"kind": "command"}""",
            """{"probe": {"request": {"method": "GET", "path": "/anywhere"}, "expect": {"status": 200}}}""");

        Assert.Empty(findings);
    }

    /// <summary>A Markdown withheld file citing a money rule does not count, so the rule still reports withheld-proof-missing.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void MarkdownWithheldCitationDoesNotCountAsProof()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = MoneyModel(temp.Path);
        WriteWithheld(model, "late-fee.md", "# Late fee\n\nCovers rule/loan.late-fee-totals with days 3 and fee 1.5.\n");

        var findings = RunWithheld(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>A YAML withheld file citing a money rule without a cases block does not count as structured proof.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void BareYamlCitationWithoutCasesDoesNotCountAsProof()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = MoneyModel(temp.Path);
        WriteWithheld(model, "late-fee.yaml", "note: see rule/loan.late-fee-totals for the fee table\n");

        var findings = RunWithheld(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>A code withheld file citing a money rule without any test call does not count as structured proof.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void CodeWithheldFileWithoutTestCallDoesNotCountAsProof()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = MoneyModel(temp.Path);
        WriteWithheld(
            model,
            "LateFeeCases.cs",
            "// Covers rule/loan.late-fee-totals.\npublic static class LateFeeCases\n{\n    public static decimal Fee(int days) => days * 0.5m;\n}\n");

        var findings = RunWithheld(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>A code withheld file with a Fact test citing a money rule counts, so no withheld-proof-missing reports.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void CodeWithheldFileWithFactCountsAsProof()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = MoneyModel(temp.Path);
        WriteWithheld(
            model,
            "LateFeeCases.cs",
            "// Covers rule/loan.late-fee-totals.\npublic sealed class LateFeeCases\n{\n    [Fact]\n    public void FeeTotals() {}\n}\n");

        var findings = RunWithheld(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-proof-missing");
    }

    /// <summary>A calculation rule governing a use case with a money-typed input reports withheld-proof-missing, with no money risk declared anywhere.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void MoneyTypedInputMakesGovernedCalculationRuleMoneyRisk()
    {
        using var temp = TestCli.Temp("probe-strict");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record(
                "use-case",
                "use-case/loan.pay-invoice",
                Path.Combine(temp.Path, "pay-invoice.yaml"),
                """{"kind": "command", "inputs": [{"name": "amount", "meaning": "The amount paid.", "type": "money", "origin": "caller", "classification": "internal"}]}"""),
            CalculationRule(temp.Path));

        var findings = RunWithheld(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>A money type nested under a list input still makes the governed calculation rule money-risk.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void NestedMoneyTypedFieldMakesGovernedRuleMoneyRisk()
    {
        using var temp = TestCli.Temp("probe-strict");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record(
                "use-case",
                "use-case/loan.pay-invoice",
                Path.Combine(temp.Path, "pay-invoice.yaml"),
                """{"kind": "command", "inputs": [{"name": "lines", "meaning": "The payment lines.", "type": "list", "origin": "caller", "classification": "internal", "fields": [{"name": "amount", "meaning": "The line amount.", "type": "money", "origin": "caller", "classification": "internal"}]}]}"""),
            CalculationRule(temp.Path));

        var findings = RunWithheld(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>A calculation rule carrying the money risk itself reports withheld-proof-missing with no governed use case.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void RuleCarryingMoneyRiskReportsWithheldProofMissing()
    {
        using var temp = TestCli.Temp("probe-strict");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record(
                "rule",
                "rule/loan.late-fee-totals",
                Path.Combine(temp.Path, "late-fee.yaml"),
                """{"kind": "calculation", "statement": "A late fee totals the days overdue times the daily rate.", "risk": ["money"]}"""));

        var findings = RunWithheld(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>Covered withheld cases with no verify.withheld command report withheld-execution-missing under the LiteSpec proof layer.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void CoveredWithheldProofsWithoutExecutionReportExecutionMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = MoneyModel(temp.Path);
        WriteWithheld(model, "late-fee-cases.yaml", "cases:\n- cites: rule/loan.late-fee-totals\n  days: 3\n  fee: 1.5\n");

        var findings = RunWithheld(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-proof-missing");
        Assert.Contains(findings, finding => finding.Code == "withheld-execution-missing");
    }

    /// <summary>Covered withheld cases with a configured verify.withheld command report no withheld-execution-missing.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void CoveredWithheldProofsWithExecutionConfiguredPass()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddVerifyBlock(
            temp.Path,
            $"  withheld: {FullVerifyCommandTests.YamlSingleQuote(FullVerifyCommandTests.NodeCommand("process.exit(0)"))}");
        var model = MoneyModel(temp.Path);
        WriteWithheld(model, "late-fee-cases.yaml", "cases:\n- cites: rule/loan.late-fee-totals\n  days: 3\n  fee: 1.5\n");

        var findings = RunWithheld(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-proof-missing");
        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-execution-missing");
    }

    /// <summary>Every skip flag is refused as an unknown option, with or without --factory, under both spellings of the full command.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact]
    public void FactoryRejectsEverySkipFlag()
    {
        foreach (var skip in new[] { "--skip-ui", "--skip-filmstrip", "--skip-tests", "--skip-persistence", "--skip-withheld" })
        {
            var result = TestCli.Run(["verify", "--full", "--factory", skip]);

            Assert.Equal(2, result.Status);
            Assert.Contains($"Unknown option '{skip}'.", result.Stdout + result.Stderr, StringComparison.Ordinal);

            var plain = TestCli.Run(["verify", "--full", skip]);

            Assert.Equal(2, plain.Status);
            Assert.Contains($"Unknown option '{skip}'.", plain.Stdout + plain.Stderr, StringComparison.Ordinal);
        }

        var named = TestCli.Run(["verify", "full", "--factory", "--skip-ui"]);

        Assert.Equal(2, named.Status);
        Assert.Contains("Unknown option '--skip-ui'.", named.Stdout + named.Stderr, StringComparison.Ordinal);
    }

    /// <summary>The full command help names the factory flag and its non-skippable stages.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact]
    public void FactoryHelpNamesTheFlag()
    {
        var result = TestCli.Run(["verify", "--full", "--factory", "--help"]);

        Assert.Equal(0, result.Status);
        Assert.Contains("[--factory]", result.Stdout, StringComparison.Ordinal);
        Assert.Contains("verify.tests must be configured", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>A factory run without a verify.tests command fails the backend-tests stage.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact]
    public void FactoryFailsWhenVerifyTestsIsNotConfigured()
    {
        using var temp = ModelFixture.Prepare("small");

        var result = FullVerifyCommandTests.RunFull(temp.Path, "--factory");

        Assert.Equal(1, result.Status);
        var backendTests = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "backend-tests");
        Assert.Equal("fail", backendTests["status"]!.GetValue<string>());
        Assert.Contains("verify.tests", backendTests["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>A factory run with a passing verify.tests command passes the backend-tests stage.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact]
    public void FactoryPassesBackendTestsWhenVerifyTestsIsConfigured()
    {
        using var temp = ModelFixture.Prepare("small");
        FullVerifyCommandTests.AddStrictVerifyBlock(temp.Path);
        FullVerifyCommandTests.AddAnonymousProbe(temp.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent","loanId":"l1"}"""));

        FullVerifyCommandTests.RunSync(temp.Path);

        // A primer probe run records the passing proof the model check reads, so the
        // full run below starts from a verified use case.
        Assert.Equal(0, TestCli.Run(["verify", "--probes", "--root", temp.Path, "--base-url", server.BaseUrl]).Status);

        var result = FullVerifyCommandTests.RunFull(temp.Path, "--factory");

        Assert.Equal(1, result.Status);
        var backendTests = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "backend-tests");
        Assert.Equal("pass", backendTests["status"]!.GetValue<string>());
    }

    /// <summary>A factory run beside a money-typed input and no verify.withheld command fails the withheld-proofs stage.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact]
    public void FactoryRequiresWithheldCommandWhenMoneyRiskExists()
    {
        using var temp = ModelFixture.Prepare("small");
        var page = Path.Combine(
            temp.Path,
            ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var text = File.ReadAllText(page);
        Assert.Contains("type: id", text, StringComparison.Ordinal);
        File.WriteAllText(
            page,
            text.Replace("  type: id\n  identifies: aggregate/lending.copy", "  type: money\n  identifies: aggregate/lending.copy", StringComparison.Ordinal));

        var result = FullVerifyCommandTests.RunFull(temp.Path, "--factory");

        Assert.Equal(1, result.Status);
        var withheld = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "withheld-proofs");
        Assert.Equal("fail", withheld["status"]!.GetValue<string>());
        Assert.Contains("verify.withheld", withheld["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>A factory run that collects zero probes beside a declared HTTP endpoint fails the scenario-probes stage, and a plain strict run fails it the same way.</summary>
    /// <proves>litespec/core/release#report-verification-exactly</proves>
    [Fact]
    public void FactoryRequiresProbesWhenHttpEndpointsExist()
    {
        using var temp = ModelFixture.Prepare("small");
        var page = Path.Combine(
            temp.Path,
            ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        File.AppendAllText(page, "http:\n  method: POST\n  route: /api/loans\n");

        var factory = FullVerifyCommandTests.RunFull(temp.Path, "--factory");

        Assert.Equal(1, factory.Status);
        var factoryProbes = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "scenario-probes");
        Assert.Equal("fail", factoryProbes["status"]!.GetValue<string>());
        Assert.Contains("Factory mode requires scenario probes", factoryProbes["detail"]!.GetValue<string>(), StringComparison.Ordinal);

        FullVerifyCommandTests.RunFull(temp.Path);
        var plainProbes = FullVerifyCommandTests.StageOf(FullVerifyCommandTests.ReportOf(temp.Path), "scenario-probes");
        Assert.Equal("fail", plainProbes["status"]!.GetValue<string>());
        Assert.Contains("Factory mode requires scenario probes", plainProbes["detail"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Covered withheld cases under an own proof layer report no withheld-execution-missing, because the execution demand binds the LiteSpec proof layer.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void CoveredWithheldProofsUnderOwnProofLayerPass()
    {
        using var temp = ModelFixture.Prepare("small");
        var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
        var text = File.ReadAllText(project).Replace("proof: litespec", "proof: own", StringComparison.Ordinal);
        File.WriteAllText(project, text);
        var model = MoneyModel(temp.Path);
        WriteWithheld(model, "late-fee-cases.yaml", "cases:\n- cites: rule/loan.late-fee-totals\n  days: 3\n  fee: 1.5\n");

        var findings = RunWithheld(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-proof-missing");
        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-execution-missing");
    }

    /// <summary>The one probe of a hand-built model holding one use case and one scenario with the given fields.</summary>
    /// <param name="json">The scenario record fields as a JSON object.</param>
    /// <returns>The collected probe case.</returns>
    static ProbeCase SingleProbe(string json)
    {
        using var temp = TestCli.Temp("probe-strict");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ScenarioRecord("scenario/borrow-copy.borrowing-succeeds", UseCaseId, json));
        var probes = ProbeCollector.Collect(model, null, out var error);

        Assert.Null(error);
        Assert.Single(probes);
        return probes[0];
    }

    /// <summary>The probe contract findings of a hand-built model holding one use case and one probe scenario.</summary>
    /// <param name="useCaseJson">The use-case record fields as a JSON object.</param>
    /// <param name="scenarioJson">The scenario record fields as a JSON object.</param>
    /// <returns>The findings the probe contract check raises.</returns>
    static List<Finding> ContractFindings(string useCaseJson, string scenarioJson)
    {
        using var temp = TestCli.Temp("probe-strict");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCaseRecord(useCaseJson),
            ScenarioRecord("scenario/borrow-copy.borrowing-succeeds", UseCaseId, scenarioJson));
        var findings = new List<Finding>();
        ProbeContractChecks.Run(model, findings);
        return findings;
    }

    /// <summary>One scenario record with the given identifier, carrying use case, JSON fields, and derived mark.</summary>
    /// <param name="id">The scenario record identifier.</param>
    /// <param name="pageId">The carrying use-case identifier.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <param name="derived">Whether the builder derived the record rather than reading it.</param>
    /// <returns>The scenario record.</returns>
    static Record ScenarioRecord(string id, string pageId, string json, bool derived = false) => new()
    {
        Type = RecordTypes.Scenario,
        Id = id,
        Title = id,
        File = ScenarioFile,
        Line = 3,
        Derived = derived,
        PageId = pageId,
        Raw = JsonElement.Parse(json),
    };

    /// <summary>The borrow-copy use case with the given JSON fields.</summary>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The use-case record.</returns>
    static Record UseCaseRecord(string json) => new()
    {
        Type = RecordTypes.UseCase,
        Id = UseCaseId,
        Title = UseCaseId,
        File = ScenarioFile,
        Line = 1,
        Raw = JsonElement.Parse(json),
    };

    /// <summary>Runs the withheld-proof check alone and returns its findings.</summary>
    /// <param name="model">The hand-built model under test.</param>
    /// <returns>The findings the check raises.</returns>
    static List<Finding> RunWithheld(ProjectModel model)
    {
        var findings = new List<Finding>();
        WithheldProofChecks.Run(model, findings);
        return findings;
    }

    /// <summary>A model holding one money permission, its granted use case, and one governed calculation rule.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel MoneyModel(string root) =>
        TestModel.Model(
            TestModel.Config(root),
            TestModel.Record(
                "permission",
                "permission/pay-invoice",
                Path.Combine(root, "permission.yaml"),
                """{"risk": ["money"], "grantedTo": ["role/librarian"]}"""),
            TestModel.Record(
                "use-case",
                "use-case/loan.pay-invoice",
                Path.Combine(root, "pay-invoice.yaml"),
                """{"kind": "command", "access": {"grant": "permission/pay-invoice", "tenant": "own"}}"""),
            CalculationRule(root));

    /// <summary>A calculation rule governing the pay-invoice use case.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The rule record.</returns>
    static Record CalculationRule(string root) =>
        TestModel.Record(
            "rule",
            "rule/loan.late-fee-totals",
            Path.Combine(root, "late-fee.yaml"),
            """{"kind": "calculation", "statement": "A late fee totals the days overdue times the daily rate.", "governs": ["use-case/loan.pay-invoice"]}""");

    /// <summary>Writes one held-back proof file under the model withheld folder.</summary>
    /// <param name="model">The model whose configuration names the withheld folder.</param>
    /// <param name="fileName">The withheld file name.</param>
    /// <param name="text">The withheld file text.</param>
    static void WriteWithheld(ProjectModel model, string fileName, string text)
    {
        var docsRoot = model.Config.RecordRoots.Count > 0
            ? model.Config.RecordRoots[0]
            : Path.Combine(model.Config.Root, ".litespec");
        var folder = Path.Combine(docsRoot, "proof", "withheld");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, fileName), text);
    }
}



