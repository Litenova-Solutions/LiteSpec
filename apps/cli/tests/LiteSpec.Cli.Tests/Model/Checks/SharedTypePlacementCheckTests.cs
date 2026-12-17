using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the shared-type check: a type in a module Domain Services folder with no consumer, or consumed by only one use case, reports shared-type-unused or shared-type-placement-wide, while a type consumed by two use cases reports nothing.</summary>
public sealed class SharedTypePlacementCheckTests
{
    /// <summary>A service consumed by two use cases reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceConsumedByTwoUseCasesReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs"), "Library.Lending.Domain.Services", "LoanFees");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy", "Loan.BorrowCopy.cs"), "Library.Lending.Domain.Loans.UseCases.BorrowCopy");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "ReturnCopy", "Loan.ReturnCopy.cs"), "Library.Lending.Domain.Loans.UseCases.ReturnCopy");

        Assert.Empty(Run(model));
    }

    /// <summary>A service with no consumer reports that it is unused.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceWithNoConsumerReportsUnused()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs");
        WriteCode(file, "Library.Lending.Domain.Services", "LoanFees");

        var finding = Assert.Single(Run(model));
        Assert.Equal("shared-type-unused", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A service consumed by only one use case reports that it sits wider than its consumer.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceConsumedByOneUseCaseReportsPlacementWide()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs");
        WriteCode(file, "Library.Lending.Domain.Services", "LoanFees");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy", "Loan.BorrowCopy.cs"), "Library.Lending.Domain.Loans.UseCases.BorrowCopy");

        var finding = Assert.Single(Run(model));
        Assert.Equal("shared-type-placement-wide", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A service consumed by two Application use cases grouped under one aggregate folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceConsumedByTwoApplicationUseCasesOfOneAggregateReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs"), "Library.Lending.Domain.Services", "LoanFees");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs"), "Library.Lending.Application.UseCases.Loans.BorrowCopy");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "ListLoans", "ListLoansQueryHandler.cs"), "Library.Lending.Application.UseCases.Loans.ListLoans");

        Assert.Empty(Run(model));
    }

    /// <summary>A service consumed by one Application use case under an aggregate folder reports that it sits wider than its consumer, naming that use case.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceConsumedByOneApplicationUseCaseReportsPlacementWide()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs");
        WriteCode(file, "Library.Lending.Domain.Services", "LoanFees");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs"), "Library.Lending.Application.UseCases.Loans.BorrowCopy");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommandFee.cs"), "Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("shared-type-placement-wide", finding.Code);
        Assert.Contains("Loans/BorrowCopy", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A service consumed by a module use case and an aggregate use case reports nothing: the module use case folder holds its own message.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceConsumedByAModuleUseCaseAndAnAggregateUseCaseReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs"), "Library.Lending.Domain.Services", "LoanFees");
        WriteCode(ProductFile(temp.Path, "Lending", "Application", "UseCases", "ListOverdueLoans", "ListOverdueLoansQuery.cs"), "Library.Lending.Application.UseCases.ListOverdueLoans", "ListOverdueLoansQuery");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "ListOverdueLoans", "Outputs", "ListOverdueLoansQueryResultLoan.cs"), "Library.Lending.Application.UseCases.ListOverdueLoans.Outputs");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs"), "Library.Lending.Application.UseCases.Loans.BorrowCopy");

        Assert.Empty(Run(model));
    }

    /// <summary>A service consumed by one use case that names the types of two aggregates reports nothing: its rule spans aggregates, which only Domain/Services/ holds.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceSpanningTwoAggregatesConsumedByOneUseCaseReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Holds", "Values", "HoldQueue.cs"), "Library.Lending.Domain.Holds.Values", "HoldQueue");
        WriteService(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs"), "LoanFees", "Loan", "HoldQueue");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs"), "Library.Lending.Application.UseCases.Loans.BorrowCopy");

        Assert.Empty(Run(model));
    }

    /// <summary>A service consumed by one use case that names the types of one aggregate still reports that it sits wider than its consumer.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceNamingOneAggregateConsumedByOneUseCaseReportsPlacementWide()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "LoanPeriod.cs"), "Library.Lending.Domain.Loans.Values", "LoanPeriod");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs");
        WriteService(file, "LoanFees", "Loan", "LoanPeriod");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs"), "Library.Lending.Application.UseCases.Loans.BorrowCopy");

        var finding = Assert.Single(Run(model));
        Assert.Equal("shared-type-placement-wide", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A service named only by a second service takes that service's use cases: two use cases through the second service report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceConsumedThroughASharedServiceReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanCalendar.cs"), "Library.Lending.Domain.Services", "LoanCalendar");
        WriteService(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs"), "LoanFees", "LoanCalendar");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy", "Loan.BorrowCopy.cs"), "Library.Lending.Domain.Loans.UseCases.BorrowCopy");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "ReturnCopy", "Loan.ReturnCopy.cs"), "Library.Lending.Domain.Loans.UseCases.ReturnCopy");

        Assert.Empty(Run(model));
    }

    /// <summary>A service named only by a second service that one use case consumes reports, like the second service, that it sits wider than its consumer.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceConsumedThroughAServiceOfOneUseCaseReportsPlacementWide()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanCalendar.cs"), "Library.Lending.Domain.Services", "LoanCalendar");
        WriteService(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs"), "LoanFees", "LoanCalendar");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy", "Loan.BorrowCopy.cs"), "Library.Lending.Domain.Loans.UseCases.BorrowCopy");

        var findings = Run(model);
        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal("shared-type-placement-wide", finding.Code));
        Assert.All(findings, finding => Assert.Contains("Loans/UseCases/BorrowCopy", finding.Message, StringComparison.Ordinal));
    }

    /// <summary>A service in a Services concept folder with no consumer reports that it is unused: the check reads concept folders too.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceInConceptFolderWithNoConsumerReportsUnused()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "LoanFees.cs");
        WriteCode(file, "Library.Lending.Domain.Services", "LoanFees");

        var finding = Assert.Single(Run(model));
        Assert.Equal("shared-type-unused", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A service in a Services concept folder consumed by two use cases reports nothing, and the concept folder never counts as a consumer.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServiceInConceptFolderConsumedByTwoUseCasesReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "LoanFees.cs"), "Library.Lending.Domain.Services", "LoanFees");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy", "Loan.BorrowCopy.cs"), "Library.Lending.Domain.Loans.UseCases.BorrowCopy");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "ReturnCopy", "Loan.ReturnCopy.cs"), "Library.Lending.Domain.Loans.UseCases.ReturnCopy");

        Assert.Empty(Run(model));
    }

    /// <summary>A private nested helper inside a consumed service reports nothing: private nested types are implementation details of their enclosing service.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void PrivateNestedTypeInServiceReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var inner = ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "LoanRateCalculation.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(inner)!);
        File.WriteAllText(inner, "namespace Library.Lending.Domain.Services.Fees;\n\npublic sealed class LoanRateCalculation\n{\n    private sealed record RateStep(decimal Amount);\n}\n");
        WriteService(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "LoanFees.cs"), "LoanFees", "LoanRateCalculation");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy", "Loan.BorrowCopy.cs"), "Library.Lending.Domain.Loans.UseCases.BorrowCopy");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Domain", "Loans", "UseCases", "ReturnCopy", "Loan.ReturnCopy.cs"), "Library.Lending.Domain.Loans.UseCases.ReturnCopy");

        Assert.Empty(Run(model));
    }

    /// <summary>A model in Domain Services consumed by a cross-aggregate service reports nothing: it forms part of that service's domain contract.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ModelConsumedByCrossAggregateServiceReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Holds", "Values", "HoldQueue.cs"), "Library.Lending.Domain.Holds.Values", "HoldQueue");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "Models", "FeeBreakdown.cs"), "Library.Lending.Domain.Services.Fees.Models", "FeeBreakdown");
        WriteService(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "LoanFees.cs"), "LoanFees", "Loan", "HoldQueue", "FeeBreakdown");
        WriteConsumer(ProductFile(temp.Path, "Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs"), "Library.Lending.Application.UseCases.Loans.BorrowCopy");

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the closed-folder check and keeps the shared-type findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The shared-type findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code is "shared-type-unused" or "shared-type-placement-wide").ToList();
    }

    /// <summary>A model with the modules root and the lending loan aggregate holding the borrow-copy and return-copy use cases.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel DomainModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"lending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec(RecordTypes.Module, "module/lending", "lending", root));
        model.Records.Add(Rec(RecordTypes.Aggregate, "aggregate/lending.loan", "lending/loans", root));
        model.Records.Add(Rec(RecordTypes.UseCase, "use-case/lending.borrow-copy", "lending/loans/use-case/borrow-copy", root));
        model.Records.Add(Rec(RecordTypes.UseCase, "use-case/lending.return-copy", "lending/loans/use-case/return-copy", root));

        return model;
    }

    /// <summary>One file under the modules root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the modules root.</param>
    /// <returns>The full path to the file.</returns>
    static string ProductFile(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>Writes one C# file declaring the namespace and the class.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <param name="namespace">The declared namespace.</param>
    /// <param name="class">The declared class name.</param>
    static void WriteCode(string file, string @namespace, string @class)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "namespace " + @namespace + ";\n\npublic sealed class " + @class + "\n{\n}\n");
    }

    /// <summary>Writes one C# file in a use case folder that names the shared service type.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <param name="namespace">The declared namespace.</param>
    static void WriteConsumer(string file, string @namespace)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "namespace " + @namespace + ";\n\npublic sealed partial class Loan\n{\n    private LoanFees? _fees;\n}\n");
    }

    /// <summary>Writes one Domain service file that names each of the given types in a field.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <param name="class">The declared service class name.</param>
    /// <param name="named">The type names the service names.</param>
    static void WriteService(string file, string @class, params string[] named)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var fields = string.Concat(named.Select(type => "    private " + type + "? _" + type.ToLowerInvariant() + ";\n"));
        File.WriteAllText(file, "namespace Library.Lending.Domain.Services;\n\npublic sealed class " + @class + "\n{\n" + fields + "}\n");
    }

    /// <summary>One record with its placement path.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="qualified">The placement path: module, aggregate and name joined by dots.</param>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <param name="raw">The raw record JSON.</param>
    /// <returns>The record.</returns>
    static LiteSpec.Cli.Model.Records.Record Rec(string type, string id, string qualified, string root, string raw = """{"status": "reviewed"}""")
    {
        using var document = JsonDocument.Parse(raw);

        return new LiteSpec.Cli.Model.Records.Record
        {
            Type = type,
            Id = id,
            Folder = FolderOf(type, qualified),
            Module = ModuleOf(type, qualified),
            Title = id,
            File = Path.Combine(root, ".litespec", "record.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }

    /// <summary>The module a record with the placement path sits under: its first segment, when the path names one.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="qualified">The placement path: module, aggregate and name joined by dots.</param>
    /// <returns>The module name, or null when the identifier names no module.</returns>
    static string? ModuleOf(string type, string qualified)
    {
        var segments = qualified.Split('/');

        return segments.Length >= 2 && segments[0] != type ? segments[0] : null;
    }

    /// <summary>The folder a record with the placement path sits in, under the behavior modules folder.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="qualified">The placement path: module, aggregate and name joined by dots.</param>
    /// <returns>The folder path, or empty when the identifier names no module.</returns>
    static string FolderOf(string type, string qualified)
    {
        var module = ModuleOf(type, qualified);

        if (module is null)
        {
            return "";
        }

        var segments = qualified.Split('/');

        return segments.Length >= 2 && segments[1] != type && segments[1] != RecordTypes.UseCase
            ? $".litespec/behavior/modules/{module}/{segments[1]}"
            : $".litespec/behavior/modules/{module}";
    }
}
