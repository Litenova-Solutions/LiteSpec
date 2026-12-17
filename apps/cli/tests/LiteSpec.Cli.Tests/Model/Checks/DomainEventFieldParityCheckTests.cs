using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the domain event field parity check against hand-built models and Domain source files.</summary>
/// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
public sealed class DomainEventFieldParityCheckTests
{
    /// <summary>Matching Declared And Implemented Fields Pass.</summary>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact]
    public void MatchingDeclaredAndImplementedFieldsPass()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteEvent(temp.Path, "public sealed record LoanBorrowedDomainEvent(Guid LoanId, Guid CopyId) : IDomainEvent;\n");
        var model = ModelWithEvent(temp.Path, LoanBorrowed(temp.Path, "loanId", "copyId"));

        Assert.Empty(Run(model));
    }

    /// <summary>Declared Field Without A Property Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact]
    public void DeclaredFieldWithoutAPropertyReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteEvent(temp.Path, "public sealed record LoanBorrowedDomainEvent(Guid LoanId, Guid CopyId) : IDomainEvent;\n");
        var model = ModelWithEvent(temp.Path, LoanBorrowed(temp.Path, "loanId", "copyId", "dueDate"));

        var finding = Assert.Single(Run(model));

        Assert.Equal("domain-event-field-drift", finding.Code);
        Assert.Equal("domain-event/loan.loan-borrowed", finding.Subject);
        Assert.Contains("dueDate", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("CopyId", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Property The Record Does Not Declare Reports Drift.</summary>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact]
    public void PropertyTheRecordDoesNotDeclareReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteEvent(temp.Path, "public sealed record LoanBorrowedDomainEvent(Guid LoanId, Guid CopyId) : IDomainEvent;\n");
        var model = ModelWithEvent(temp.Path, LoanBorrowed(temp.Path, "loanId"));

        var finding = Assert.Single(Run(model));

        Assert.Equal("domain-event-field-drift", finding.Code);
        Assert.Contains("CopyId", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("dueDate", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Declared Property Instead Of A Positional Parameter Matches Its Field.</summary>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact]
    public void DeclaredPropertyMatchesItsField()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        WriteEvent(
            temp.Path,
            "public sealed record LoanBorrowedDomainEvent(Guid CopyId) : IDomainEvent\n{\n    public Guid LoanId { get; init; }\n}\n");
        var model = ModelWithEvent(temp.Path, LoanBorrowed(temp.Path, "loanId", "copyId"));

        Assert.Empty(Run(model));
    }

    /// <summary>Domain Event With No Marked Element Passes.</summary>
    /// <proves>litespec/packs/dotnet/domain#raise-immutable-domain-facts</proves>
    [Fact]
    public void DomainEventWithNoMarkedElementPasses()
    {
        using var temp = TestCli.Temp("checks");
        WriteProject(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanBorrowed(temp.Path, "loanId", "copyId"));

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the domain event field parity check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The domain-event-field-drift findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        DomainEventFieldParityCheck.Run(model, findings);

        return findings.Where(finding => finding.Code == "domain-event-field-drift").ToList();
    }

    /// <summary>A model holding the domain-event record and its marked event element.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="domainEvent">The domain-event record under test.</param>
    /// <returns>The project model holding the record and the event element.</returns>
    static ProjectModel ModelWithEvent(string root, Record domainEvent)
    {
        var model = TestModel.Model(TestModel.Config(root), domainEvent);
        var file = Path.Combine(root, "src", "Library.Lending", "Domain", "Loans", "Events", "LoanBorrowedDomainEvent.cs");

        model.Code.Elements.Add(new MarkedElement(
            CodeKind.DomainEvent,
            "LoanBorrowedDomainEvent",
            null,
            file,
            1,
            [new CodeMark("domain-event/loan.loan-borrowed", MarkStyle.Xml, MarkVerb.Implements, file, 1)], false));

        return model;
    }

    /// <summary>The loan borrowed domain-event record declaring its fields.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="fields">The declared field names.</param>
    /// <returns>The domain-event record at line 1 of its file.</returns>
    static Record LoanBorrowed(string root, params string[] fields)
    {
        var entries = string.Join(", ", fields.Select(field => $$"""{"name": "{{field}}"}"""));

        return TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, "loan-borrowed.yaml"),
            $$"""{"fields": [{{entries}}]}""");
    }

    /// <summary>Writes the loan borrowed domain event record in its Events folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="declaration">The event record declaration text.</param>
    static void WriteEvent(string root, string declaration)
    {
        var absolute = Path.Combine(root, "src", "Library.Lending", "Domain", "Loans", "Events");
        Directory.CreateDirectory(absolute);
        File.WriteAllText(
            Path.Combine(absolute, "LoanBorrowedDomainEvent.cs"),
            "namespace Library.Lending.Domain.Loans.Events;\n\n" + declaration);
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
