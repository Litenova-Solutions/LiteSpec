using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the rule table code parity check against hand-built models and variant-set source files.</summary>
/// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
public sealed class RuleTableCodeParityCheckTests
{
    /// <summary>Matching Declared And Coded Rows Pass.</summary>
    /// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
    [Fact]
    public void MatchingDeclaredAndCodedRowsPass()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteVariant(temp.Path, StandardCode);
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanLimits(temp.Path, StandardRow));

        Assert.Empty(Run(model));
    }

    /// <summary>Declared Row Value Without Matching Code Reports Drift.</summary>
    /// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
    [Fact]
    public void DeclaredRowValueWithoutMatchingCodeReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteVariant(temp.Path, StandardCode);
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanLimits(temp.Path, StandardRow.Replace("12.5", "99.5", StringComparison.Ordinal)));

        var finding = Assert.Single(Run(model));

        Assert.Equal("rule-table-code-drift", finding.Code);
        Assert.Equal("rule-table/lending.loan-limits", finding.Subject);
        Assert.Contains("value '99.5' has no matching code", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Declared Row Key Without Matching Code Reports Drift.</summary>
    /// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
    [Fact]
    public void DeclaredRowKeyWithoutMatchingCodeReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteVariant(temp.Path, StandardCode);
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanLimits(temp.Path, StandardRow.Replace("max-loans", "other-key", StringComparison.Ordinal)));

        var finding = Assert.Single(Run(model));

        Assert.Equal("rule-table-code-drift", finding.Code);
        Assert.Contains("key 'other-key' has no matching code", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Rule Table Rows Without A Variant Pass.</summary>
    /// <proves>litespec/core/rulebooks#keep-variant-sets-free-of-logic</proves>
    [Fact]
    public void RuleTableRowsWithoutAVariantPass()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteVariant(temp.Path, StandardCode);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            LoanLimits(temp.Path, """{"key": "max-loans", "value": 99.5}"""));

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the rule table code parity check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The rule-table-code-drift findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        RuleTableCodeParityCheck.Run(model, findings);

        return findings.Where(finding => finding.Code == "rule-table-code-drift").ToList();
    }

    /// <summary>The loan limits rule-table record holding the given rows.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="rows">The row entries as JSON objects, comma-separated.</param>
    /// <returns>The rule-table record at line 1 of its file.</returns>
    static Record LoanLimits(string root, string rows) =>
        TestModel.Record(
            "rule-table",
            "rule-table/lending.loan-limits",
            Path.Combine(root, "loan-limits.yaml"),
            $$"""{"rows": [{{rows}}]}""");

    /// <summary>Writes one standard variant-set source file under the Rulebooks root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="text">The variant-set file text.</param>
    static void WriteVariant(string root, string text)
    {
        var absolute = Path.Combine(root, "src", "Rulebooks", "Library.Lending.Standard");
        Directory.CreateDirectory(absolute);
        File.WriteAllText(Path.Combine(absolute, "StandardLoanLimits.cs"), text);
    }

    /// <summary>Writes the fixture project with one module, the Kernel and the Platform.</summary>
    /// <param name="root">The fixture root folder.</param>
    static void WriteProject(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            {"stacks": ["dotnet"], "stackConfig": {"dotnet": {
              "modules": ["src/Library.Lending"],
              "kernel": "src/Library.Kernel", "platform": "src/Library.Platform"}}}
            """);
    }

    /// <summary>The single standard row the table declares and the code carries.</summary>
    const string StandardRow = """{"variant": "standard", "key": "max-loans", "role": "cap", "effectiveFrom": "2026-01-01", "value": 12.5}""";

    /// <summary>The standard variant-set code carrying the declared row literals.</summary>
    const string StandardCode = """
        namespace Library.Lending.Rulebooks.Standard;

        public static class StandardLoanLimits
        {
            public static readonly string[] Rows =
            [
                "max-loans",
                "cap",
                "2026-01-01",
            ];

            public const decimal Limit = 12.5m;
        }
        """;
}
