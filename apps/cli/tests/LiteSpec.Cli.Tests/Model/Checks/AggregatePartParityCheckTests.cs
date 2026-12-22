using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the aggregate part parity check against hand-built models and Domain source files.</summary>
/// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
public sealed class AggregatePartParityCheckTests
{
    /// <summary>Matching Declared And Implemented Parts Pass.</summary>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact]
    public void MatchingDeclaredAndImplementedPartsPass()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WritePart(temp.Path, "Entities", "LoanLedgerEntry.cs", "public sealed class LoanLedgerEntry\n{\n}\n");
        WritePart(temp.Path, "Values", "LoanBorrowerAddress.cs", "public sealed record LoanBorrowerAddress(string Street);\n");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, true));

        Assert.Empty(Run(model));
    }

    /// <summary>Declared Identity Part Without A Class Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact]
    public void DeclaredIdentityPartWithoutAClassReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, true));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-part-drift", finding.Code);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
        Assert.Contains("LoanLedgerEntry", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Entities/", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Declared Value Part Without A Record Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact]
    public void DeclaredValuePartWithoutARecordReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WritePart(temp.Path, "Entities", "LoanLedgerEntry.cs", "public sealed class LoanLedgerEntry\n{\n}\n");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, true));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-part-drift", finding.Code);
        Assert.Contains("LoanBorrowerAddress", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Values/", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Implemented Part The Aggregate Does Not Declare Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact]
    public void ImplementedPartTheAggregateDoesNotDeclareReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WritePart(temp.Path, "Values", "LoanBorrowerAddress.cs", "public sealed record LoanBorrowerAddress(string Street);\n");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, false));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-part-drift", finding.Code);
        Assert.Contains("LoanBorrowerAddress", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Identity Part Implemented As A Value Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact]
    public void IdentityPartImplementedAsAValueReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WritePart(temp.Path, "Values", "LoanLedgerEntry.cs", "public sealed record LoanLedgerEntry(string Reference);\n");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, false, true));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-part-drift", finding.Code);
        Assert.Contains("LoanLedgerEntry", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Entities/", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Values/", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Aggregate With No Root Element Passes.</summary>
    /// <proves>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</proves>
    [Fact]
    public void AggregateWithNoRootElementPasses()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), Loan(temp.Path, true));

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the aggregate part parity check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The aggregate-part-drift findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        AggregatePartParityCheck.Run(model, findings);

        return findings.Where(finding => finding.Code == "aggregate-part-drift").ToList();
    }

    /// <summary>A model holding the aggregate record and its marked root element.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="aggregate">The aggregate record under test.</param>
    /// <returns>The project model holding the record and the root element.</returns>
    static ProjectModel ModelWithRoot(string root, Record aggregate)
    {
        var model = TestModel.Model(TestModel.Config(root), aggregate);
        var file = Path.Combine(root, "src", "Library.Lending", "Domain", "Loans", "Loan.cs");

        model.Code.Elements.Add(new MarkedElement(
            CodeKind.AggregateRoot,
            "Loan",
            null,
            file,
            1,
            [new CodeMark("aggregate/lending.loan", MarkStyle.Xml, MarkVerb.Implements, file, 1)], false));

        return model;
    }

    /// <summary>The loan aggregate record declaring its parts.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="borrowerAddress">Whether the aggregate declares the borrower address value part.</param>
    /// <param name="ledgerEntry">Whether the aggregate declares the ledger entry identity part.</param>
    /// <returns>The aggregate record at line 1 of its file.</returns>
    static Record Loan(string root, bool borrowerAddress, bool ledgerEntry = true)
    {
        var parts = new List<string>();

        if (ledgerEntry)
        {
            parts.Add("""{"name": "ledger-entry", "identity": true}""");
        }

        if (borrowerAddress)
        {
            parts.Add("""{"name": "borrower-address"}""");
        }

        var entries = string.Join(", ", parts);

        return TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, "loan.yaml"),
            $$"""{"parts": [{{entries}}]}""");
    }

    /// <summary>Writes one part type of the loan aggregate in its Entities or Values folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="kind">The folder holding the part type: Entities or Values.</param>
    /// <param name="fileName">The part type file name.</param>
    /// <param name="declaration">The part type declaration text.</param>
    static void WritePart(string root, string kind, string fileName, string declaration)
    {
        var absolute = Path.Combine(root, "src", "Library.Lending", "Domain", "Loans", kind);
        Directory.CreateDirectory(absolute);
        File.WriteAllText(
            Path.Combine(absolute, fileName),
            "namespace Library.Lending.Domain.Loans." + kind + ";\n\n" + declaration);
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
}
