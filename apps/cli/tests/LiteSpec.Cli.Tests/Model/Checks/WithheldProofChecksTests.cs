using LiteSpec.Cli.Model.Checks.Proof;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the withheld-proof-missing check against hand-built models.</summary>
public sealed class WithheldProofChecksTests
{
    /// <summary>Money Calculation Rule Without A Held-Back Proof Reports.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void MoneyCalculationRuleWithoutHeldBackProofReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWith(temp.Path, Rule(temp.Path, "calculation"));

        var findings = Run(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>Money Refusal Rule Without A Held-Back Proof Reports.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void MoneyRefusalRuleWithoutHeldBackProofReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWith(temp.Path, Rule(temp.Path, "refusal"));

        var findings = Run(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>Money Calculation Rule Cited Under The Withheld Folder Passes.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void MoneyCalculationRuleCitedUnderWithheldFolderPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWith(temp.Path, Rule(temp.Path, "calculation"));
        WriteWithheldCase(model, "rule/loan.late-fee-totals");

        var findings = Run(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-proof-missing");
    }

    /// <summary>Non-Money Calculation Rule Without A Held-Back Proof Passes.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void NonMoneyCalculationRuleWithoutHeldBackProofPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Permission(temp.Path, ["access"]),
            MoneyUseCase(temp.Path),
            Rule(temp.Path, "calculation"));

        var findings = Run(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-proof-missing");
    }

    /// <summary>Invariant Rule On A Money Use Case Passes.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void InvariantRuleOnMoneyUseCasePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Permission(temp.Path, ["money"]),
            MoneyUseCase(temp.Path),
            TestModel.Record(
                "rule",
                "rule/loan.has-one-borrower",
                Path.Combine(temp.Path, "loan.md"),
                """{"kind": "invariant", "statement": "A loan has one borrower.", "governs": ["use-case/loan.pay-invoice"]}"""));

        var findings = Run(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "withheld-proof-missing");
    }

    /// <summary>Money Calculation Rule Governing An Aggregate Reports.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void MoneyCalculationRuleGoverningAnAggregateReports()
    {
        using var temp = TestCli.Temp("checks");
        var folder = Path.Combine(temp.Path, "loan");
        var useCaseFolder = Path.Combine(folder, "use-cases", "pay-invoice");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Permission(temp.Path, ["money"]),
            TestModel.Record(
                "use-case",
                "use-case/loan.pay-invoice",
                Path.Combine(useCaseFolder, "pay-invoice.yaml"),
                """{"kind": "command", "access": {"grant": "permission/pay-invoice", "tenant": "own"}}"""),
            TestModel.Record(
                "aggregate",
                "aggregate/loan.loan",
                Path.Combine(folder, "loan.yaml"),
                """{"states": [{"name": "Open", "meaning": "The loan is open."}]}"""),
            TestModel.Record(
                "rule",
                "rule/loan.late-fee-totals",
                Path.Combine(folder, "late-fee.md"),
                """{"kind": "calculation", "statement": "A late fee totals the days overdue times the daily rate.", "governs": ["aggregate/loan.loan"]}"""));

        var findings = Run(model);

        Assert.Contains(findings, finding => finding.Code == "withheld-proof-missing"
            && finding.Subject == "rule/loan.late-fee-totals");
    }

    /// <summary>Record Reader Skips Held-Back Proof Files Under Proof Withheld.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void RecordReaderSkipsHeldBackProofFilesUnderProofWithheld()
    {
        using var temp = TestCli.Temp("checks");
        var config = TestModel.Config(temp.Path);
        var model = TestModel.Model(config);
        WriteWithheldCase(model, "rule/loan.late-fee-totals");

        var read = LiteSpec.Cli.Model.Records.RecordReader.Read(config);

        Assert.DoesNotContain(read.Problems, finding => finding.Code == "record-invalid");
        var docsRoot = config.RecordRoots[0];
        var walked = LiteSpec.Cli.Model.Consumer.GlobWalker.PageFiles(docsRoot, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        Assert.DoesNotContain(walked, path => path.Contains("withheld", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A withheld case citing an unknown rule reports reference-unknown.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void UnknownCitedRuleReportsReferenceUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWith(temp.Path, Rule(temp.Path, "calculation"));
        WriteWithheldCase(model, "rule/loan.bogus-rule");

        var findings = Run(model);

        Assert.Contains(findings, finding => finding.Code == "reference-unknown"
            && finding.Subject == "rule/loan.bogus-rule");
    }

    /// <summary>A withheld case citing a record that is not a rule reports reference-unknown.</summary>
    /// <proves>litespec/core/agent#protect-proofs-from-implementation-edits</proves>
    [Fact]
    public void NonRuleCitedRecordReportsReferenceUnknown()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Permission(temp.Path, ["money"]),
            MoneyUseCase(temp.Path),
            Rule(temp.Path, "calculation"),
            TestModel.Record(
                "use-case",
                "rule/loan.pay-invoice",
                Path.Combine(temp.Path, "pay-invoice.yaml"),
                """{"kind": "command"}"""));
        WriteWithheldCase(model, "rule/loan.pay-invoice");

        var findings = Run(model);

        Assert.Contains(findings, finding => finding.Code == "reference-unknown"
            && finding.Subject == "rule/loan.pay-invoice");
    }

    /// <summary>Runs the withheld-proof check alone and returns its findings.</summary>
    /// <param name="model">The hand-built model under test.</param>
    /// <returns>The findings the check raises.</returns>
    private static List<Finding> Run(LiteSpec.Cli.Model.ProjectModel model)
    {
        var findings = new List<Finding>();
        WithheldProofChecks.Run(model, findings);
        return findings;
    }

    /// <summary>A model holding one money permission, its use case, and the given rule.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="rule">The rule record of the model.</param>
    /// <returns>The project model holding the records.</returns>
    private static LiteSpec.Cli.Model.ProjectModel ModelWith(string root, LiteSpec.Cli.Model.Records.Record rule) =>
        TestModel.Model(
            TestModel.Config(root),
            Permission(root, ["money"]),
            MoneyUseCase(root),
            rule);

    /// <summary>The permission record of the model, carrying the given risk values.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="risk">The risk values the permission declares.</param>
    /// <returns>The permission record.</returns>
    private static LiteSpec.Cli.Model.Records.Record Permission(string root, string[] risk) =>
        TestModel.Record(
            "permission",
            "permission/pay-invoice",
            Path.Combine(root, "permission.yaml"),
            $$"""{"risk": [{{string.Join(", ", risk.Select(value => $"\"{value}\""))}}], "grantedTo": ["role/librarian"]}""");

    /// <summary>The use case granted through the money permission.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The use-case record.</returns>
    private static LiteSpec.Cli.Model.Records.Record MoneyUseCase(string root) =>
        TestModel.Record(
            "use-case",
            "use-case/loan.pay-invoice",
            Path.Combine(root, "pay-invoice.yaml"),
            """{"kind": "command", "access": {"grant": "permission/pay-invoice", "tenant": "own"}}""");

    /// <summary>A rule of the given shape governing the money use case.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="shape">calculation for a calculation rule, refusal for a rule naming a refusal.</param>
    /// <returns>The rule record.</returns>
    private static LiteSpec.Cli.Model.Records.Record Rule(string root, string shape) =>
        TestModel.Record(
            "rule",
            "rule/loan.late-fee-totals",
            Path.Combine(root, "loan.md"),
            shape == "calculation"
                ? """{"kind": "calculation", "statement": "A late fee totals the days overdue times the daily rate.", "governs": ["use-case/loan.pay-invoice"]}"""
                : """{"kind": "precondition", "statement": "A loan refuses payment past its amount.", "refusal": "refusal/loan.insufficient-payment", "governs": ["use-case/loan.pay-invoice"]}""");

    /// <summary>Writes one held-back proof case citing the rule under the model's withheld folder.</summary>
    /// <param name="model">The model whose configuration names the withheld folder.</param>
    /// <param name="ruleId">The rule identifier the case cites.</param>
    private static void WriteWithheldCase(LiteSpec.Cli.Model.ProjectModel model, string ruleId)
    {
        var docsRoot = model.Config.RecordRoots.Count > 0
            ? model.Config.RecordRoots[0]
            : Path.Combine(model.Config.Root, ".litespec");
        var folder = Path.Combine(docsRoot, "proof", "withheld");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "late-fee-cases.yaml"),
            $"cases:\n- cites: {ruleId}\n  days: 3\n  fee: 1.5\n");
    }
}
