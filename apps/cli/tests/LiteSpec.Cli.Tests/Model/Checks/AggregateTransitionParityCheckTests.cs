using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the aggregate transition parity check against hand-built models and Domain source files.</summary>
/// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
public sealed class AggregateTransitionParityCheckTests
{
    /// <summary>Matching Transitions Pass.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void MatchingTransitionsPass()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteRoot(temp.Path, BorrowMethod + ReturnMethod);
        var model = ModelWithRoot(temp.Path, Loan(temp.Path));

        Assert.Empty(Run(model));
    }

    /// <summary>Declared Transition Without A Root Method Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void DeclaredTransitionWithoutARootMethodReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteRoot(temp.Path, BorrowMethod);
        var model = ModelWithRoot(temp.Path, Loan(temp.Path));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-transition-drift", finding.Code);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
        Assert.Contains("Returned", finding.Message, StringComparison.Ordinal);
        Assert.Contains("LoanReturnedState", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("LoanActiveState", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Root Method Assigning The State Without Raising Its Event Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void RootMethodAssigningStateWithoutRaisingItsEventReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteRoot(temp.Path, BorrowMethod + SilentReturnMethod);
        var model = ModelWithRoot(temp.Path, Loan(temp.Path));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-transition-drift", finding.Code);
        Assert.Contains("LoanReturnedState", finding.Message, StringComparison.Ordinal);
        Assert.Contains("LoanLoanReturnedDomainEvent", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Root Method Raising Another Event Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void RootMethodRaisingAnotherEventReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteRoot(temp.Path, BorrowMethod + WrongEventReturnMethod);
        var model = ModelWithRoot(temp.Path, Loan(temp.Path));

        var finding = Assert.Single(Run(model));

        Assert.Equal("aggregate-transition-drift", finding.Code);
        Assert.Contains("LoanLoanReturnedDomainEvent", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Aggregate With No Root Declaration Passes.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void AggregateWithNoRootDeclarationPasses()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        var model = ModelWithRoot(temp.Path, Loan(temp.Path));

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the aggregate transition parity check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The aggregate-transition-drift findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        AggregateTransitionParityCheck.Run(model, findings);

        return findings.Where(finding => finding.Code == "aggregate-transition-drift").ToList();
    }

    /// <summary>A model holding the aggregate record, the use cases its transitions name and the marked root element.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="aggregate">The aggregate record under test.</param>
    /// <returns>The project model holding the records and the root element.</returns>
    static ProjectModel ModelWithRoot(string root, Record aggregate)
    {
        var model = TestModel.Model(
            TestModel.Config(root),
            aggregate,
            UseCase(root, "borrow-copy", "loan-borrowed"),
            UseCase(root, "return-copy", "loan-returned"));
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

    /// <summary>The loan aggregate record declaring its transitions.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The aggregate record at line 1 of its file.</returns>
    static Record Loan(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, "loan.yaml"),
            """
            {"transitions": [
              {"from": "-", "to": "Active", "movedBy": "use-case/lending.borrow-copy"},
              {"from": "Active", "to": "Returned", "movedBy": "use-case/lending.return-copy"}]}
            """);

    /// <summary>One use case record raising one domain event.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="name">The use case name in kebab-case.</param>
    /// <param name="eventName">The raised domain event name in kebab-case.</param>
    /// <returns>The use-case record at line 1 of its file.</returns>
    static Record UseCase(string root, string name, string eventName) =>
        TestModel.Record(
            "use-case",
            "use-case/lending." + name,
            Path.Combine(root, name + ".yaml"),
            $$"""{"raises": ["domain-event/loan.{{eventName}}"]}""");

    /// <summary>Writes the loan aggregate root holding the given methods.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="methods">The root method declarations text.</param>
    static void WriteRoot(string root, string methods)
    {
        var absolute = Path.Combine(root, "src", "Library.Lending", "Domain", "Loans");
        Directory.CreateDirectory(absolute);
        File.WriteAllText(
            Path.Combine(absolute, "Loan.cs"),
            "namespace Library.Lending.Domain.Loans;\n\npublic sealed class Loan\n{\n    public LoanState State { get; private set; } = new LoanActiveState();\n\n" + methods + "}\n");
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

    /// <summary>The borrow method assigning the active state and raising the borrowed event.</summary>
    const string BorrowMethod = """
        public void Borrow()
        {
            State = new LoanActiveState();
            RaiseDomainEvent(new LoanLoanBorrowedDomainEvent());
        }

        """;

    /// <summary>The return method assigning the returned state and raising the returned event.</summary>
    const string ReturnMethod = """
        public void Return()
        {
            State = new LoanReturnedState();
            RaiseDomainEvent(new LoanLoanReturnedDomainEvent());
        }

        """;

    /// <summary>The return method assigning the returned state and raising nothing.</summary>
    const string SilentReturnMethod = """
        public void Return()
        {
            State = new LoanReturnedState();
        }

        """;

    /// <summary>The return method assigning the returned state and raising the borrowed event.</summary>
    const string WrongEventReturnMethod = """
        public void Return()
        {
            State = new LoanReturnedState();
            RaiseDomainEvent(new LoanLoanBorrowedDomainEvent());
        }

        """;
}
