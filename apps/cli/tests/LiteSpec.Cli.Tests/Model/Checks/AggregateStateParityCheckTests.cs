using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the aggregate state parity check against hand-built models and Domain source files.</summary>
/// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
public sealed class AggregateStateParityCheckTests
{
    /// <summary>Matching Declared And Sealed States Pass.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void MatchingDeclaredAndSealedStatesPass()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteStates(temp.Path, null, "LoanActiveState", "LoanReturnedState");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active", "Returned"));

        Assert.Empty(Run(model));
    }

    /// <summary>Declared State Without A Sealed Record Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void DeclaredStateWithoutASealedRecordReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteStates(temp.Path, null, "LoanActiveState");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active", "Returned", "Overdue"));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-state-drift", finding.Code);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
        Assert.Contains("Overdue", finding.Message, StringComparison.Ordinal);
        Assert.Contains("LoanOverdueState", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Returned", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("LoanActiveState' implements", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Sealed State Record The Aggregate Does Not Declare Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void SealedStateRecordTheAggregateDoesNotDeclareReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteStates(temp.Path, null, "LoanActiveState", "LoanCancelledState");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active"));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-state-drift", finding.Code);
        Assert.Contains("LoanCancelledState", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("declares state 'Active'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Abstract Base Without Sealed Cases Reports Every Declared State.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void AbstractBaseWithoutSealedCasesReportsEveryDeclaredState()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteStates(temp.Path, null);
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active", "Returned"));

        var finding = Assert.Single(Run(model));

        Assert.Contains("Active", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Returned", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Unsealed State Record Does Not Count As Implemented.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void UnsealedStateRecordDoesNotCountAsImplemented()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteStates(temp.Path, "public record LoanActiveState : LoanState;\n");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active"));

        var finding = Assert.Single(Run(model));

        Assert.Contains("LoanActiveState", finding.Message, StringComparison.Ordinal);
        Assert.Contains("no sealed", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Aggregate With No State Code Passes.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void AggregateWithNoStateCodePasses()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), Loan(temp.Path, "Active"));

        Assert.Empty(Run(model));
    }

    /// <summary>Kebab State Name Matches Its PascalCase Sealed Record.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void KebabStateNameMatchesItsPascalCaseSealedRecord()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteStates(temp.Path, null, "LoanInReviewState");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "in-review"));

        Assert.Empty(Run(model));
    }

    /// <summary>Sealed State Record Outside The Domain Layer Does Not Count.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void SealedStateRecordOutsideTheDomainLayerDoesNotCount()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteStates(temp.Path, null, ["LoanActiveState"], Path.Combine("Application", "Loans"));
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active"));

        var finding = Assert.Single(Run(model));

        Assert.Contains("LoanActiveState", finding.Message, StringComparison.Ordinal);
        Assert.Contains("no sealed", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Nested Sealed State Records Matching All Declared States Pass.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void NestedSealedStateRecordsMatchingDeclaredStatesPass()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteNestedStates(temp.Path, "Active", "Returned");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active", "Returned"));

        Assert.Empty(Run(model));
    }

    /// <summary>Nested State Record With State Suffix Matches Its Declared State.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void NestedStateRecordWithStateSuffixMatchesDeclaredState()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteNestedStates(temp.Path, "ActiveState", "ReturnedState");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active", "Returned"));

        Assert.Empty(Run(model));
    }

    /// <summary>Nested Hierarchy Missing One Declared State Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void NestedHierarchyMissingOneDeclaredStateReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteNestedStates(temp.Path, "Active");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active", "Returned"));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-state-drift", finding.Code);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
        Assert.Contains("Returned", finding.Message, StringComparison.Ordinal);
        Assert.Contains("LoanReturnedState", finding.Message, StringComparison.Ordinal);
        Assert.Contains("LoanState.Returned", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("declares state 'Active'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Nested Hierarchy With An Undocumented Extra Sealed Case Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void NestedHierarchyWithUndocumentedExtraSealedCaseReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteNestedStates(temp.Path, "Active", "Expired");
        var model = ModelWithRoot(temp.Path, Loan(temp.Path, "Active"));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-state-drift", finding.Code);
        Assert.Contains("Expired", finding.Message, StringComparison.Ordinal);
        Assert.Contains("LoanState.Expired", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("declares state 'Active'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A space-separated declared state name matches its PascalCase sealed state record.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void SpaceSeparatedStateNameMatchesPascalNestedRecord()
    {
        using var temp = TestCli.Temp("state-parity-spaced");
        WriteProject(temp.Path);
        WriteNestedStates(temp.Path, "Active", "PendingReview");

        var findings = Run(ModelWithRoot(temp.Path, Loan(temp.Path, "Active", "Pending review")));

        Assert.Empty(findings);
    }

    /// <summary>Runs the aggregate state parity check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The aggregate-state-drift findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        AggregateStateParityCheck.Run(model, findings);

        return findings.Where(finding => finding.Code == "aggregate-state-drift").ToList();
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

    /// <summary>The loan aggregate record declaring the states.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="states">The declared state names.</param>
    /// <returns>The aggregate record at line 1 of its file.</returns>
    static Record Loan(string root, params string[] states)
    {
        var entries = string.Join(", ", states.Select(state => $$"""{"name": "{{state}}", "meaning": "The loan state."}"""));

        return TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, "loan.yaml"),
            $$"""{"states": [{{entries}}]}""");
    }

    /// <summary>Writes the state records of the loan aggregate in its States folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="extra">One extra record declaration written beside the base, or null.</param>
    /// <param name="sealedStates">The sealed per-state record names to write.</param>
    static void WriteStates(string root, string? extra, params string[] sealedStates) =>
        WriteStates(root, extra, sealedStates, folder: Path.Combine("Domain", "Loans", "States"));

    /// <summary>Writes the state records under one module folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="extra">One extra record declaration written beside the base, or null.</param>
    /// <param name="sealedStates">The sealed per-state record names to write.</param>
    /// <param name="folder">The folder under the module project holding the records.</param>
    static void WriteStates(string root, string? extra, string[] sealedStates, string folder)
    {
        var absolute = Path.Combine(root, "src", "Library.Lending", folder);
        Directory.CreateDirectory(absolute);
        File.WriteAllText(
            Path.Combine(absolute, "LoanState.cs"),
            "namespace Library.Lending.Domain.Loans;\n\npublic abstract record LoanState;\n" + (extra ?? string.Empty));

        foreach (var name in sealedStates)
        {
            File.WriteAllText(
                Path.Combine(absolute, name + ".cs"),
                $"namespace Library.Lending.Domain.Loans;\n\npublic sealed record {name} : LoanState;\n");
        }
    }

    /// <summary>Writes the nested sealed state records inside the LoanState record in its States folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="sealedStates">The sealed nested record names to write inside LoanState.</param>
    static void WriteNestedStates(string root, params string[] sealedStates)
    {
        var absolute = Path.Combine(root, "src", "Library.Lending", "Domain", "Loans", "States");
        Directory.CreateDirectory(absolute);
        var nested = string.Concat(sealedStates.Select(name => $"    public sealed record {name} : LoanState;\n"));

        File.WriteAllText(
            Path.Combine(absolute, "LoanState.cs"),
            "namespace Library.Lending.Domain.Loans;\n\npublic abstract record LoanState\n{\n" + nested + "}\n");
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
