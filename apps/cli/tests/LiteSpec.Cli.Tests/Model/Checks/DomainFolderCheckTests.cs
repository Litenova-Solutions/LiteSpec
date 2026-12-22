using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the domain closed-folder check: a module Domain folder holds one plural folder per declared aggregate beside its rulebook tables, and each aggregate holds only its fixed grouping folders with one exact-PascalCase folder per declared use case under UseCases.</summary>
public sealed class DomainFolderCheckTests
{
    /// <summary>An aggregate with the fixed grouping folders and its use case folder under UseCases reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void AggregateWithGroupingFoldersAndUseCaseFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        var loans = ProductFile(temp.Path, "Lending", "Domain", "Loans");
        WriteCode(Path.Combine(loans, "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(Path.Combine(loans, "States", "LoanState.cs"), "Library.Lending.Domain.Loans.States", "LoanState");
        WriteCode(Path.Combine(loans, "Events", "LoanBorrowedDomainEvent.cs"), "Library.Lending.Domain.Loans.Events", "LoanBorrowedDomainEvent");
        WriteCode(Path.Combine(loans, "Exceptions", "LoanNotFoundDomainException.generated.cs"), "Library.Lending.Domain.Loans.Exceptions", "LoanNotFoundDomainException");
        WriteCode(Path.Combine(loans, "Entities", "LoanLine.cs"), "Library.Lending.Domain.Loans.Entities", "LoanLine");
        WriteCode(Path.Combine(loans, "Values", "LoanTerms.cs"), "Library.Lending.Domain.Loans.Values", "LoanTerms");
        var act = Path.Combine(loans, "UseCases", "BorrowCopy", "Loan.BorrowCopy.cs");
        WriteCode(act, "Library.Lending.Domain.Loans.UseCases.BorrowCopy", "Loan");
        model.Code.Elements.Add(Element(CodeKind.AggregateMethod, "Loan", act, "use-case/lending.borrow-copy"));

        Assert.Empty(Run(model));
    }

    /// <summary>A Domain Rulebooks folder beside the aggregate folders reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DomainRulebooksFolderBesideAggregatesReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        Directory.CreateDirectory(ProductFile(temp.Path, "Lending", "Domain", "Rulebooks"));
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");

        Assert.Empty(Run(model));
    }

    /// <summary>A Domain Services folder beside the aggregate folders reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DomainServicesFolderBesideAggregatesReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFeesDomainService.cs"), "Library.Lending.Domain.Services", "LoanFeesDomainService");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");

        Assert.Empty(Run(model));
    }

    /// <summary>A Domain Values folder holding a shared value starting with the module name reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DomainSharedValuesFolderWithModulePrefixReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Values", "LendingReference.cs"), "Library.Lending.Domain.Values", "LendingReference");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");

        Assert.Empty(Run(model));
    }

    /// <summary>A Parts folder under the aggregate reports that it names no grouping folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void PartsFolderUnderAggregateReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var parts = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Parts");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(parts, finding.Path);
    }

    /// <summary>A Facts folder under the aggregate reports that it names no grouping folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void FactsFolderUnderAggregateReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var facts = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Facts");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(facts, finding.Path);
    }

    /// <summary>An exception file beside the aggregate root reports that it belongs in Exceptions.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ExceptionFileBesideRootReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "LoanNotFoundException.cs");
        WriteCode(file, "Library.Lending.Domain.Loans", "LoanNotFoundException");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>An event file beside the aggregate root reports that it belongs in Events.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void EventFileBesideRootReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "LoanBorrowedEvent.cs");
        WriteCode(file, "Library.Lending.Domain.Loans", "LoanBorrowedEvent");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A state file beside the aggregate root reports that it belongs in States.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void StateFileBesideRootReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "LoanState.cs");
        WriteCode(file, "Library.Lending.Domain.Loans", "LoanState");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A concept-grouped folder under UseCases names no declared use case and reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ConceptGroupedFolderUnderUseCasesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var grouped = ProductDir(temp.Path, "Lending", "Domain", "Loans", "UseCases", "Erasure");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(grouped, finding.Path);
    }

    /// <summary>A kebab-case folder under UseCases names no declared use case in exact PascalCase and reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void KebabCaseFolderUnderUseCasesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var kebab = ProductDir(temp.Path, "Lending", "Domain", "Loans", "UseCases", "borrow-copy");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(kebab, finding.Path);
    }

    /// <summary>A shortened folder under UseCases names no declared use case and reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ShortenedFolderUnderUseCasesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var shortened = ProductDir(temp.Path, "Lending", "Domain", "Loans", "UseCases", "Borrow");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(shortened, finding.Path);
    }

    /// <summary>A use case folder carrying implements marks for two use cases reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UseCaseFolderWithTwoMarksReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path, null, ReturnCopy(temp.Path));
        var folder = ProductDir(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy");
        var first = Path.Combine(folder, "Loan.BorrowCopy.cs");
        var second = Path.Combine(folder, "Loan.ReturnCopy.cs");
        WriteCode(first, "Library.Lending.Domain.Loans.UseCases.BorrowCopy", "Loan");
        WriteCode(second, "Library.Lending.Domain.Loans.UseCases.BorrowCopy", "Loan");
        model.Code.Elements.Add(Element(CodeKind.AggregateMethod, "Loan", first, "use-case/lending.borrow-copy"));
        model.Code.Elements.Add(Element(CodeKind.AggregateMethod, "Loan", second, "use-case/lending.return-copy"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A use case folder carrying the implements mark of another use case reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UseCaseFolderWithForeignMarkReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path, null, ReturnCopy(temp.Path));
        var folder = ProductDir(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy");
        var file = Path.Combine(folder, "Loan.ReturnCopy.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.UseCases.BorrowCopy", "Loan");
        model.Code.Elements.Add(Element(CodeKind.AggregateMethod, "Loan", file, "use-case/lending.return-copy"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A loose root partial carrying a use case mark while UseCases exists reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void LoosePartialWithUseCasesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        ProductDir(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.BorrowCopy.cs");
        WriteCode(file, "Library.Lending.Domain.Loans", "Loan");
        model.Code.Elements.Add(Element(CodeKind.AggregateMethod, "Loan", file, "use-case/lending.borrow-copy"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A loose root partial carrying a use case mark with no UseCases folder reports nothing: a small aggregate keeps its methods on the root.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void LoosePartialWithoutUseCasesReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.BorrowCopy.cs");
        WriteCode(file, "Library.Lending.Domain.Loans", "Loan");
        model.Code.Elements.Add(Element(CodeKind.AggregateMethod, "Loan", file, "use-case/lending.borrow-copy"));

        Assert.Empty(Run(model));
    }

    /// <summary>An aggregate with twelve files and no grouping folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void AggregateWithTwelveFilesAndNoGroupingFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        var loans = ProductDir(temp.Path, "Lending", "Domain", "Loans");

        for (var index = 1; index <= 12; index++)
        {
            WriteCode(Path.Combine(loans, $"LoanFile{index:00}.cs"), "Library.Lending.Domain.Loans", $"LoanFile{index:00}");
        }

        Assert.Empty(Run(model));
    }

    /// <summary>An aggregate with thirteen files and no grouping folder reports that it needs grouping.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void AggregateWithThirteenFilesAndNoGroupingFolderReportsUngrouped()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        var loans = ProductDir(temp.Path, "Lending", "Domain", "Loans");

        for (var index = 1; index <= 13; index++)
        {
            WriteCode(Path.Combine(loans, $"LoanFile{index:00}.cs"), "Library.Lending.Domain.Loans", $"LoanFile{index:00}");
        }

        var finding = Assert.Single(Run(model));
        Assert.Equal("folder-ungrouped", finding.Code);
        Assert.Equal(loans, finding.Path);
    }

    /// <summary>An aggregate with thirteen loose files beside a grouping folder still reports that it needs grouping.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void AggregateWithThirteenLooseFilesBesideGroupingFolderReportsUngrouped()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        var loans = ProductDir(temp.Path, "Lending", "Domain", "Loans");
        Directory.CreateDirectory(Path.Combine(loans, "Values"));

        for (var index = 1; index <= 13; index++)
        {
            WriteCode(Path.Combine(loans, $"LoanFile{index:00}.cs"), "Library.Lending.Domain.Loans", $"LoanFile{index:00}");
        }

        var finding = Assert.Single(Run(model));
        Assert.Equal("folder-ungrouped", finding.Code);
        Assert.Equal(loans, finding.Path);
    }

    /// <summary>A snapshots folder under the aggregate reports that it names no grouping folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void SnapshotsFolderUnderAggregateReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var snapshots = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Snapshots");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(snapshots, finding.Path);
    }

    /// <summary>A policy file under the aggregate Policies folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void PoliciesFolderUnderAggregateReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Policies", "LoanBorrowPolicy.cs"), "Library.Lending.Domain.Loans.Policies", "LoanBorrowPolicy");

        Assert.Empty(Run(model));
    }

    /// <summary>A Values concept folder the aggregate declares in conceptGroups, holding only grouped files whose namespaces end with the concept, reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesDeclaredConceptFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path, """{"status": "reviewed", "conceptGroups": ["Schedule"]}""");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "Schedule", "LoanSchedule.cs"), "Library.Lending.Domain.Loans.Values.Schedule", "LoanSchedule");

        Assert.Empty(Run(model));
    }

    /// <summary>A Values concept folder past ten grouped files without a declaration reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesConceptFolderPastThresholdReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");

        for (var index = 1; index <= 11; index++)
        {
            WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "Schedule", $"LoanSchedule{index:00}.cs"), "Library.Lending.Domain.Loans.Values.Schedule", $"LoanSchedule{index:00}");
        }

        Assert.Empty(Run(model));
    }

    /// <summary>A Values concept folder neither declared nor past the threshold reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesUndeclaredConceptFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "Schedule", "LoanSchedule.cs"), "Library.Lending.Domain.Loans.Values.Schedule", "LoanSchedule");
        var concept = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Values", "Schedule");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(concept, finding.Path);
        Assert.Contains("conceptGroups", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A flat value file beside a declared Values concept folder reports the mixed layout on that file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesMixedFlatAndGroupedLayoutReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path, """{"status": "reviewed", "conceptGroups": ["Schedule"]}""");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var flat = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "LoanMoney.cs");
        WriteCode(flat, "Library.Lending.Domain.Loans.Values", "LoanMoney");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "Schedule", "LoanSchedule.cs"), "Library.Lending.Domain.Loans.Values.Schedule", "LoanSchedule");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(flat, finding.Path);
        Assert.Contains("never mixed", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A value file in a Values concept folder that declares the flat Values namespace reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesConceptFileWithFlatNamespaceReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path, """{"status": "reviewed", "conceptGroups": ["Schedule"]}""");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "Schedule", "LoanSchedule.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.Values", "LoanSchedule");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("ending in 'Values.Schedule'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A flat value file that declares a concept namespace reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesFlatFileWithConceptNamespaceReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "LoanMoney.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.Values.Schedule", "LoanMoney");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("ending in 'Values'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A value file that names no aggregate root prefix reports the prefix.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesFileWithoutRootPrefixReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "Money.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.Values", "Money");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("starts with 'Loan'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An event file under Events that names no domain event suffix reports the Events home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void EventsFileWithoutDomainEventSuffixReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Events", "LoanBorrowedEvent.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.Events", "LoanBorrowedEvent");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("DomainEvent.cs", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An event file under Events whose name carries no DomainEvent at all reports the Events home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void EventsFileWithoutDomainEventInNameReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Events", "LoanOpened.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.Events", "LoanOpened");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("DomainEvent.cs", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A stray file under Events that names neither the aggregate root nor DomainEvent reports the Events home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void EventsStrayFileWithoutDomainEventReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Events", "StrayHelper.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.Events", "StrayHelper");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>Standalone payload files beside their event, named for the event type plus a part, report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void EventsPayloadFilesWithDomainEventReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Events", "LoanBorrowedDomainEvent.cs"), "Library.Lending.Domain.Loans.Events", "LoanBorrowedDomainEvent");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Events", "LoanLoanBorrowedDomainEventAddress.generated.cs"), "Library.Lending.Domain.Loans.Events", "LoanLoanBorrowedDomainEventAddress");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Events", "LoanBorrowedDomainEventLineRow.generated.cs"), "Library.Lending.Domain.Loans.Events", "LoanBorrowedDomainEventLineRow");

        Assert.Empty(Run(model));
    }

    /// <summary>A subfolder under Events reports that Events stays flat.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void EventsSubfolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Events", "LoanBorrowedDomainEvent.cs"), "Library.Lending.Domain.Loans.Events", "LoanBorrowedDomainEvent");
        var models = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Events", "Models");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(models, finding.Path);
        Assert.Contains("stays flat", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An exception file under Exceptions that names no domain exception suffix reports the Exceptions home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ExceptionsFileWithoutDomainExceptionSuffixReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Exceptions", "LoanNotFoundException.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.Exceptions", "LoanNotFoundException");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("DomainException.cs", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A service file that names no domain service suffix reports the Services home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServicesFileWithoutDomainServiceSuffixReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Services", "LoanFees.cs");
        WriteCode(file, "Library.Lending.Domain.Services", "LoanFees");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("DomainService.cs", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A lowercase folder under Values reports that it names no concept.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesLowercaseFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var concept = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Values", "schedule");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(concept, finding.Path);
    }

    /// <summary>A nested folder under a Values concept reports that the concept holds files only.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ValuesConceptNestedFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path, """{"status": "reviewed", "conceptGroups": ["Schedule"]}""");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Values", "Schedule", "LoanSchedule.cs"), "Library.Lending.Domain.Loans.Values.Schedule", "LoanSchedule");
        var nested = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Values", "Schedule", "Extra");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(nested, finding.Path);
    }

    /// <summary>A generated exception file directly in Exceptions reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ExceptionsGeneratedFileReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Exceptions", "LoanNotFoundDomainException.generated.cs"), "Library.Lending.Domain.Loans.Exceptions", "LoanNotFoundDomainException");

        Assert.Empty(Run(model));
    }

    /// <summary>A subfolder under Exceptions reports that Exceptions stays flat.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ExceptionsSubfolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Exceptions", "LoanNotFoundDomainException.generated.cs"), "Library.Lending.Domain.Loans.Exceptions", "LoanNotFoundDomainException");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Exceptions", "Limits", "LoanLimitDomainException.generated.cs"), "Library.Lending.Domain.Loans.Exceptions.Limits", "LoanLimitDomainException");
        var limits = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Exceptions", "Limits");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(limits, finding.Path);
        Assert.Contains("stays flat", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A handwritten exception file in Exceptions reports that Exceptions holds generated files only.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ExceptionsHandwrittenFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Exceptions", "LoanNotFoundDomainException.cs");
        WriteCode(file, "Library.Lending.Domain.Loans.Exceptions", "LoanNotFoundDomainException");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("generated", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Thirteen handwritten exception files report thirteen generated-only findings and no ungrouped finding.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ExceptionsManyHandwrittenFilesReportNoUngrouped()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");

        for (var index = 1; index <= 13; index++)
        {
            WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Exceptions", $"LoanRefusal{index:00}DomainException.cs"), "Library.Lending.Domain.Loans.Exceptions", $"LoanRefusal{index:00}DomainException");
        }

        var findings = Run(model);
        Assert.Equal(13, findings.Count);
        Assert.All(findings, finding => Assert.Equal("code-placement-drift", finding.Code));
    }

    /// <summary>A lowercase folder under Exceptions reports that Exceptions stays flat.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ExceptionsLowercaseFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var concept = ProductDir(temp.Path, "Lending", "Domain", "Loans", "Exceptions", "limits");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(concept, finding.Path);
    }

    /// <summary>An unmarked dotted partial beside the root while UseCases exists reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UnmarkedPartialWithUseCasesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        ProductDir(temp.Path, "Lending", "Domain", "Loans", "UseCases", "BorrowCopy");
        var file = ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.Lines.cs");
        WriteCode(file, "Library.Lending.Domain.Loans", "Loan");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A services folder with thirteen files reports that a module holds at most five domain services.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServicesWithThirteenFilesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        var services = ProductDir(temp.Path, "Lending", "Domain", "Services");

        for (var index = 1; index <= 13; index++)
        {
            WriteCode(Path.Combine(services, $"Fee{index:00}DomainService.cs"), "Library.Lending.Domain.Services", $"Fee{index:00}DomainService");
        }

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(services, finding.Path);
        Assert.Contains("at most 5 domain services", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A concept folder under Domain Services reports that Services holds flat service files only.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServicesConceptFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "LoanFeesDomainService.cs"), "Library.Lending.Domain.Services", "LoanFeesDomainService");
        var concept = ProductDir(temp.Path, "Lending", "Domain", "Services", "Fees");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(concept, finding.Path);
        Assert.Contains("no concept subfolder", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A services concept folder not in PascalCase reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServicesConceptFolderInLowercaseReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "fees", "LoanFeesDomainService.cs"), "Library.Lending.Domain.Services", "LoanFeesDomainService");
        var concept = ProductDir(temp.Path, "Lending", "Domain", "Services", "fees");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(concept, finding.Path);
    }

    /// <summary>A folder inside a services concept folder reports drift on the concept folder: Services holds no concept subfolder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void FolderInsideServicesConceptFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "LoanFeesDomainService.cs"), "Library.Lending.Domain.Services", "LoanFeesDomainService");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "Late", "LateFeesDomainService.cs"), "Library.Lending.Domain.Services", "LateFeesDomainService");
        var concept = ProductDir(temp.Path, "Lending", "Domain", "Services", "Fees");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(concept, finding.Path);
    }

    /// <summary>A services concept folder with a Models folder reports drift on the concept folder: Services holds no Models subfolder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ServicesConceptModelsFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = DomainModel(temp.Path);
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Loans", "Loan.cs"), "Library.Lending.Domain.Loans", "Loan");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "LoanFeesDomainService.cs"), "Library.Lending.Domain.Services", "LoanFeesDomainService");
        WriteCode(ProductFile(temp.Path, "Lending", "Domain", "Services", "Fees", "Models", "LoanFeesRates.cs"), "Library.Lending.Domain.Services.Fees.Models", "LoanFeesRates");
        var concept = ProductDir(temp.Path, "Lending", "Domain", "Services", "Fees");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(concept, finding.Path);
        Assert.Contains("no 'Models/' subfolder", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Runs the closed-folder check and keeps the domain drift findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement and ungrouped findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code is "code-placement-drift" or "folder-ungrouped").ToList();
    }

    /// <summary>A model with the modules root and the lending loan aggregate holding the borrow-copy use case.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="aggregateRaw">The raw aggregate record JSON, or null for the default reviewed status.</param>
    /// <param name="extra">The extra records the model holds.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel DomainModel(string root, string? aggregateRaw = null, params LiteSpec.Cli.Model.Records.Record[] extra)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"lending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec(RecordTypes.Module, "module/lending", "lending", root));
        model.Records.Add(Rec(RecordTypes.Aggregate, "aggregate/lending.loan", "lending/loans", root, aggregateRaw ?? """{"status": "reviewed"}"""));
        model.Records.Add(Rec(RecordTypes.UseCase, "use-case/lending.borrow-copy", "lending/loans/use-case/borrow-copy", root));
        model.Records.AddRange(extra);

        return model;
    }

    /// <summary>The return-copy use case record under the lending loans aggregate.</summary>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <returns>The use case record.</returns>
    static LiteSpec.Cli.Model.Records.Record ReturnCopy(string root) =>
        Rec(RecordTypes.UseCase, "use-case/lending.return-copy", "lending/loans/use-case/return-copy", root);

    /// <summary>One backend element carrying one implements mark.</summary>
    /// <param name="kind">The code element kind.</param>
    /// <param name="class">The class name carrying the mark.</param>
    /// <param name="file">The file the element sits in.</param>
    /// <param name="recordId">The record id the mark names.</param>
    /// <returns>The marked code element.</returns>
    static MarkedElement Element(CodeKind kind, string @class, string file, string recordId) =>
        new(kind, @class, null, file, 3, [new CodeMark(recordId, MarkStyle.Xml, MarkVerb.Implements, file, 1)], InTests: false);

    /// <summary>One folder under the modules root, created on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the modules root.</param>
    /// <returns>The full path to the folder.</returns>
    static string ProductDir(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules" };
        parts.AddRange(segments);
        var dir = Path.Combine([.. parts]);
        Directory.CreateDirectory(dir);

        return dir;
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
