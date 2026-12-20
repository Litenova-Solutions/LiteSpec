using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the closed test folder check: each .NET test project kind holds only its listed folders, each module and aggregate folder holds only its listed subfolders, and the withheld proof folder holds only its listed folders and files.</summary>
public sealed class ClosedTestFolderChecksTests
{
    /// <summary>Per-module, Kernel and rulebook UnitTests projects with their listed folders report nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void DomainUnitProjectsValidLayoutPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Library.Kernel.UnitTests.csproj");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Library.Travel.UnitTests.csproj");
        Folder(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Travel");
        Folder(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Travel.Germany");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Library.Lending.UnitTests.csproj");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.Lending.UnitTests", "ReserveCopy", "ReserveCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Rules", "LoanRuleTests.cs");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Support", "Ports", "LoanPortStub.cs");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Domain", "DomainExceptionTests.cs");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Values", "MoneyDomainTests.cs");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Auditing", "AuditEntryDomainTests.cs");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Support", "Outbox", "OutboxDrain.cs");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Travel", "TravelRatesScenarioTests.cs");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Germany", "GermanyRatesScenarioTests.cs");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Generated", "TravelExamples.generated.cs");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Support", "TravelWorld.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>A per-module UnitTests test project with aggregate, module use case, Rules, Generated and Support folders reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PerModuleUnitValidLayoutPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Lending.UnitTests", "Library.Lending.UnitTests.csproj");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.Lending.UnitTests", "ReserveCopy", "ReserveCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Rules", "LoanRuleTests.cs");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Generated", "LendingCalculationExamples.generated.cs");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Support", "World", "LoanWorld.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>A Kernel UnitTests test project with Domain, Values, Auditing and Support folders reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void KernelUnitValidLayoutPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Library.Kernel.UnitTests.csproj");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Domain", "DomainExceptionTests.cs");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Values", "MoneyDomainTests.cs");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Auditing", "AuditEntryDomainTests.cs");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Support", "Outbox", "OutboxDrain.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>A Generated folder at the top of the Kernel UnitTests test project reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void KernelUnitGeneratedFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Library.Kernel.UnitTests.csproj");
        var folder = TestFolder(temp.Path, "Library.Kernel.UnitTests", "Generated");
        TestFile(temp.Path, "Library.Kernel.UnitTests", "Generated", "KernelExamples.generated.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A rulebook UnitTests test project with one folder per jurisdiction folder under Rulebooks reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void RulebookUnitValidLayoutPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Travel.UnitTests", "Library.Travel.UnitTests.csproj");
        Folder(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Travel");
        Folder(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Travel.Germany");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Travel", "TravelRatesScenarioTests.cs");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Germany", "GermanyRatesScenarioTests.cs");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Generated", "TravelExamples.generated.cs");
        TestFile(temp.Path, "Library.Travel.UnitTests", "Support", "TravelWorld.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>An Integration test project with module trigger, process, adapter, seam, plumbing and support folders reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void IntegrationValidLayoutPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "ReserveCopy", "ReserveCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Reactions", "OnLoanApproved", "LoanApprovedReactionTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Jobs", "NightlyFeeRun", "NightlyFeeRunJobTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Processes", "LoanApproval", "LoanApprovalProcessTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Adapters", "MailRelay", "MailRelayAdapterTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Generated", "LendingCalculationExamples.generated.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Support", "LendingWorld.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Catalog", "Books", "BookScenarioTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Seams", "LendingToCatalog", "LoanSeamContractTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Plumbing", "MigrationParityTests.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Support", "Host", "TestHost.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Support", "World", "LoanWorld.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>An Acceptance test project with module, flow, security, surface and support folders reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void AcceptanceValidLayoutPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.AcceptanceTests", "Library.AcceptanceTests.csproj");
        TestFile(temp.Path, "Library.AcceptanceTests", "Lending", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.AcceptanceTests", "Lending", "ReserveCopy", "ReserveCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.AcceptanceTests", "Flows", "BorrowAndReturn", "BorrowAndReturnFlowFeatureTests.cs");
        TestFile(temp.Path, "Library.AcceptanceTests", "Security", "SecurityScenarioTests.cs");
        TestFile(temp.Path, "Library.AcceptanceTests", "Surface", "SurfaceScenarioTests.cs");
        TestFile(temp.Path, "Library.AcceptanceTests", "Support", "Drivers", "LoanDriver.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>A shared test kit project and a cross-module Integration project with their listed folders report nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void TestKitAndCrossModuleValidLayoutsPass()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests.TestKit", "Library.IntegrationTests.TestKit.csproj");
        TestFile(temp.Path, "Library.CrossModule.IntegrationTests", "Library.CrossModule.IntegrationTests.csproj");
        TestFile(temp.Path, "Library.IntegrationTests.TestKit", "Host", "ComposedTestHost.cs");
        TestFile(temp.Path, "Library.IntegrationTests.TestKit", "Outbox", "OutboxDrain.cs");
        TestFile(temp.Path, "Library.IntegrationTests.TestKit", "Ports", "MailRelayPortStub.cs");
        TestFile(temp.Path, "Library.IntegrationTests.TestKit", "World", "LoanWorld.cs");
        TestFile(temp.Path, "Library.IntegrationTests.TestKit", "Support", "Host", "TestHostBuilder.cs");
        TestFile(temp.Path, "Library.CrossModule.IntegrationTests", "Seams", "CatalogToLending", "BookSeamContractTests.cs");
        TestFile(temp.Path, "Library.CrossModule.IntegrationTests", "Plumbing", "MigrationParityTests.cs");
        TestFile(temp.Path, "Library.CrossModule.IntegrationTests", "Support", "CrossModuleWorld.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>A per-module Integration project with the module folders at its root reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PerModuleIntegrationValidLayoutPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Lending.IntegrationTests", "Library.Lending.IntegrationTests.csproj");
        TestFile(temp.Path, "Library.Lending.IntegrationTests", "Loans", "BorrowCopy", "BorrowCopyScenarioTests.cs");
        TestFile(temp.Path, "Library.Lending.IntegrationTests", "Reactions", "OnLoanApproved", "LoanApprovedReactionTests.cs");
        TestFile(temp.Path, "Library.Lending.IntegrationTests", "Jobs", "NightlyFeeRun", "NightlyFeeRunJobTests.cs");
        TestFile(temp.Path, "Library.Lending.IntegrationTests", "Generated", "LendingCalculationExamples.generated.cs");
        TestFile(temp.Path, "Library.Lending.IntegrationTests", "Support", "LendingWorld.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>Withheld proof files in a module folder and the platform folder, with runner files in the withheld tests project, report nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void WithheldValidLayoutPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        WithheldFile(temp.Path, "lending", "loan.yaml");
        WithheldFile(temp.Path, "lending", "lending.yaml");
        WithheldFile(temp.Path, "platform", "platform.yaml");
        WithheldFile(temp.Path, "Library.WithheldTests", "Library.WithheldTests.csproj");
        WithheldFile(temp.Path, "Library.WithheldTests", "Lending", "LoanWithheldTests.cs");
        WithheldFile(temp.Path, "Library.WithheldTests", "Lending", "LendingWithheldTests.cs");
        WithheldFile(temp.Path, "Library.WithheldTests", "Platform", "PlatformWithheldTests.cs");
        WithheldFile(temp.Path, "Library.WithheldTests", "Support", "WithheldYamlLoader.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>Test projects outside the closed test project list report code-placement-drift on the project folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UnlistedTestProjectsReportDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        var acceptance = TestFolder(temp.Path, "Library.Acceptance.Tests");
        var plain = TestFolder(temp.Path, "Library.Tests");
        TestFile(temp.Path, "Library.Acceptance.Tests", "Reactions", "FlatReactionTests.cs");
        TestFile(temp.Path, "Library.Acceptance.Tests", "Whatever", "Nested", "NestedScenarioTests.cs");
        TestFile(temp.Path, "Library.Tests", "Anything", "AnythingScenarioTests.cs");

        var findings = Run(model);
        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal("code-placement-drift", finding.Code));
        Assert.Contains(findings, finding => finding.Path == acceptance);
        Assert.Contains(findings, finding => finding.Path == plain);
    }

    /// <summary>A Support folder holding twelve C# files directly reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void SupportWithTwelveFilesPasses()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");

        for (var index = 1; index <= 12; index++)
        {
            TestFile(temp.Path, "Library.IntegrationTests", "Support", $"SupportPart{index:00}.cs");
        }

        Assert.Empty(Run(model));
    }

    /// <summary>An unlisted top-level folder in the Acceptance test project reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UnlistedTopLevelFolderInAcceptanceReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.AcceptanceTests", "Library.AcceptanceTests.csproj");
        var stray = TestFolder(temp.Path, "Library.AcceptanceTests", "WebApi");
        TestFile(temp.Path, "Library.AcceptanceTests", "WebApi", "WebApiHttpTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(stray, finding.Path);
    }

    /// <summary>A Reactions folder at the top of the Integration test project reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void RootReactionsFolderInIntegrationReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var stray = TestFolder(temp.Path, "Library.IntegrationTests", "Reactions");
        TestFile(temp.Path, "Library.IntegrationTests", "Reactions", "OnLoanApproved", "LoanApprovedReactionTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(stray, finding.Path);
    }

    /// <summary>A reaction test file directly in Reactions reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void FlatReactionFileReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var file = TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Reactions", "LoanApprovedReactionTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A reaction folder that names no fact a declared reaction reacts to reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void WrongReactionFactFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var folder = TestFolder(temp.Path, "Library.IntegrationTests", "Lending", "Reactions", "OnLoanReturned");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Reactions", "OnLoanReturned", "LoanReturnedReactionTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A job test file directly in Jobs reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void FlatJobFileReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var file = TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Jobs", "NightlyFeeRunJobTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A job folder that names no declared job of the module reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UndeclaredJobFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var folder = TestFolder(temp.Path, "Library.IntegrationTests", "Lending", "Jobs", "WeeklyCleanup");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Jobs", "WeeklyCleanup", "WeeklyCleanupJobTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A process folder that names no declared process of the module reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UndeclaredProcessFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var folder = TestFolder(temp.Path, "Library.IntegrationTests", "Lending", "Processes", "OrderApproval");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Processes", "OrderApproval", "OrderApprovalProcessTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>An adapter folder that names no declared external system reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UndeclaredAdapterFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var folder = TestFolder(temp.Path, "Library.IntegrationTests", "Lending", "Adapters", "PaymentRelay");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Adapters", "PaymentRelay", "PaymentRelayAdapterTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A flow folder that names no declared flow reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UndeclaredFlowFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.AcceptanceTests", "Library.AcceptanceTests.csproj");
        var folder = TestFolder(temp.Path, "Library.AcceptanceTests", "Flows", "ReturnBook");
        TestFile(temp.Path, "Library.AcceptanceTests", "Flows", "ReturnBook", "ReturnBookFlowFeatureTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A seam folder whose consumer names no declared module reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UndeclaredSeamFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var folder = TestFolder(temp.Path, "Library.IntegrationTests", "Seams", "LendingToArchive");
        TestFile(temp.Path, "Library.IntegrationTests", "Seams", "LendingToArchive", "LoanSeamContractTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A seam test file directly in Seams reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void FlatSeamFileReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var file = TestFile(temp.Path, "Library.IntegrationTests", "Seams", "LoanSeamContractTests.cs");

        var findings = Run(model);
        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal("code-placement-drift", finding.Code));
        Assert.All(findings, finding => Assert.Equal(file, finding.Path));
    }

    /// <summary>A hand-written C# file in a Generated folder reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void HandWrittenFileInGeneratedReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var file = TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Generated", "HandWrittenScenarioTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>A subfolder in a Generated folder reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void SubfolderInGeneratedReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Lending.UnitTests", "Library.Lending.UnitTests.csproj");
        var folder = TestFolder(temp.Path, "Library.Lending.UnitTests", "Generated", "Examples");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Generated", "Examples", "ExampleTests.generated.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A subfolder in Support that names no grouping folder reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UnlistedSupportSubfolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var folder = TestFolder(temp.Path, "Library.IntegrationTests", "Support", "Cache");
        TestFile(temp.Path, "Library.IntegrationTests", "Support", "Cache", "LoanCache.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A Support folder holding thirteen C# files directly reports folder-ungrouped on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void SupportWithThirteenFilesReportsUngrouped()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");

        for (var index = 1; index <= 13; index++)
        {
            TestFile(temp.Path, "Library.IntegrationTests", "Support", $"SupportPart{index:00}.cs");
        }

        var support = TestFolder(temp.Path, "Library.IntegrationTests", "Support");
        var finding = Assert.Single(Run(model));
        Assert.Equal("folder-ungrouped", finding.Code);
        Assert.Equal(support, finding.Path);
        Assert.Contains("13 C# files", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A Reactions folder in a Domain module folder reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ReactionsFolderInDomainReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Lending.UnitTests", "Library.Lending.UnitTests.csproj");
        var folder = TestFolder(temp.Path, "Library.Lending.UnitTests", "Reactions");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Reactions", "OnLoanApproved", "LoanApprovedReactionTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A Rules folder in an Integration module folder reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void RulesFolderInIntegrationReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var folder = TestFolder(temp.Path, "Library.IntegrationTests", "Lending", "Rules");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Rules", "LoanRuleTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>An aggregate folder holding a subfolder that names no declared use case of the aggregate reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UndeclaredAggregateUseCaseFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Lending.UnitTests", "Library.Lending.UnitTests.csproj");
        var folder = TestFolder(temp.Path, "Library.Lending.UnitTests", "Loans", "UnknownAction");
        TestFile(temp.Path, "Library.Lending.UnitTests", "Loans", "UnknownAction", "UnknownActionScenarioTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A subfolder in a module use case folder reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ModuleUseCaseSubfolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.Lending.UnitTests", "Library.Lending.UnitTests.csproj");
        var folder = TestFolder(temp.Path, "Library.Lending.UnitTests", "ReserveCopy", "Nested");
        TestFile(temp.Path, "Library.Lending.UnitTests", "ReserveCopy", "Nested", "NestedScenarioTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A withheld proof file directly at the withheld proof folder root reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void FlatWithheldYamlReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        var file = WithheldFile(temp.Path, "loan.yaml");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>Withheld proof files in a module folder whose names match no declared aggregate of the module report drift on each file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void WithheldModuleEntriesFilesReportDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        var first = WithheldFile(temp.Path, "lending", "entries-a.yaml");
        var second = WithheldFile(temp.Path, "lending", "entries-b.yaml");

        var findings = Run(model);
        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal("code-placement-drift", finding.Code));
        Assert.Contains(findings, finding => finding.Path == first);
        Assert.Contains(findings, finding => finding.Path == second);
    }

    /// <summary>A withheld runner file directly at the withheld tests project root reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void WithheldFlatTestFileReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        WithheldFile(temp.Path, "Library.WithheldTests", "Library.WithheldTests.csproj");
        var file = WithheldFile(temp.Path, "Library.WithheldTests", "EntriesAWithheldTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>Withheld runner files whose names carry a banned batch or vague fragment report drift on each file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void WithheldBannedRunnerFilesReportDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        WithheldFile(temp.Path, "Library.WithheldTests", "Library.WithheldTests.csproj");
        var first = WithheldFile(temp.Path, "Library.WithheldTests", "Lending", "EntriesBWithheldTests.cs");
        var second = WithheldFile(temp.Path, "Library.WithheldTests", "Lending", "OtherWithheldTests.cs");

        var findings = Run(model);
        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal("code-placement-drift", finding.Code));
        Assert.Contains(findings, finding => finding.Path == first);
        Assert.Contains(findings, finding => finding.Path == second);
    }

    /// <summary>A folder in the withheld proof folder that is neither a declared module, platform nor the withheld tests project reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void WithheldUnknownFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        var folder = Folder(temp.Path, ".litespec", "proof", "withheld", "archive");
        WithheldFile(temp.Path, "archive", "loan.yaml");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A test file directly at a test project root reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ProjectRootTestFileReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var file = TestFile(temp.Path, "Library.IntegrationTests", "BorrowCopyScenarioTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>Framework files directly at a test project root report nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ProjectRootFrameworkFilesReportNothing()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        TestFile(temp.Path, "Library.IntegrationTests", "GlobalUsings.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "AssemblyInfo.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "ModuleInitializer.cs");
        TestFile(temp.Path, "Library.IntegrationTests", "Library.AssemblyAttributes.cs");

        Assert.Empty(Run(model));
    }

    /// <summary>A job folder in a module that declares no jobs reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void JobFolderWithNoDeclaredJobsReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        model.Records.RemoveAll(record => record.Type == RecordTypes.Job);
        var folder = TestFolder(temp.Path, "Library.IntegrationTests", "Lending", "Jobs", "NightlyFeeRun");
        TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Jobs", "NightlyFeeRun", "NightlyFeeRunJobTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>A flow folder in a product that declares no flows reports drift on that folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void FlowFolderWithNoDeclaredFlowsReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.AcceptanceTests", "Library.AcceptanceTests.csproj");
        model.Records.RemoveAll(record => record.Type == RecordTypes.Flow);
        var folder = TestFolder(temp.Path, "Library.AcceptanceTests", "Flows", "BorrowAndReturn");
        TestFile(temp.Path, "Library.AcceptanceTests", "Flows", "BorrowAndReturn", "BorrowAndReturnFlowFeatureTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(folder, finding.Path);
    }

    /// <summary>An adapter test file in a use case folder reports drift on that file.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void AdapterTestInUseCaseFolderReportsDrift()
    {
        using var temp = TestCli.Temp("closed-test-folders");
        var model = TestModel(temp.Path);
        TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj");
        var file = TestFile(temp.Path, "Library.IntegrationTests", "Lending", "Loans", "BorrowCopy", "PayoutGatewayAdapterTests.cs");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>Runs the closed test folder check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The closed test folder findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedTestFolderChecks.Run(model, findings);

        return findings;
    }

    /// <summary>A model with the lending and catalog modules, their aggregates and use cases, one reaction, job, process, external system and flow, and the test roots.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel TestModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"lending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Placed(RecordTypes.Module, "module/lending", "lending", ".litespec/behavior/modules/lending", root, "{}"));
        model.Records.Add(Placed(RecordTypes.Module, "module/catalog", "catalog", ".litespec/behavior/modules/catalog", root, "{}"));
        model.Records.Add(Placed(RecordTypes.Aggregate, "aggregate/lending.loan", "lending", ".litespec/behavior/modules/lending/aggregates/loans", root, "{}"));
        model.Records.Add(Placed(RecordTypes.Aggregate, "aggregate/catalog.book", "catalog", ".litespec/behavior/modules/catalog/aggregates/books", root, "{}"));
        model.Records.Add(Placed(RecordTypes.UseCase, "use-case/lending.borrow-copy", "lending", ".litespec/behavior/modules/lending/aggregates/loans/use-cases/borrow-copy", root, "{}"));
        model.Records.Add(Placed(RecordTypes.UseCase, "use-case/lending.reserve-copy", "lending", ".litespec/behavior/modules/lending/use-cases/reserve-copy", root, "{}"));
        model.Records.Add(Placed(RecordTypes.Reaction, "reaction/lending.payout-scheduled", "lending", ".litespec/behavior/modules/lending/reactions/payout-scheduled", root, "{\"triggeredBy\": [\"domain-event/loan-approved\"]}"));
        model.Records.Add(Placed(RecordTypes.Job, "job/lending.nightly-fee-run", "lending", ".litespec/behavior/modules/lending/jobs/nightly-fee-run", root, "{}"));
        model.Records.Add(Placed(RecordTypes.Process, "process/lending.loan-approval", "lending", ".litespec/behavior/modules/lending/processes/loan-approval", root, "{}"));
        model.Records.Add(Placed(RecordTypes.ExternalSystem, "external-system/mail-relay", null, ".litespec/behavior/external-systems/mail-relay", root, "{}"));
        model.Records.Add(Placed(RecordTypes.Flow, "flow/borrow-and-return", null, ".litespec/intent/flows/borrow-and-return", root, "{}"));

        return model;
    }

    /// <summary>One record with its folder and module.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record identifier.</param>
    /// <param name="module">The module name, or null when no module folder holds the record.</param>
    /// <param name="folder">The folder the record file sits in, relative to the consumer root.</param>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="raw">The raw record JSON.</param>
    /// <returns>The record.</returns>
    static Record Placed(string type, string id, string? module, string folder, string root, string raw)
    {
        using var document = JsonDocument.Parse(raw);

        return new Record
        {
            Type = type,
            Id = id,
            Folder = folder,
            Module = module,
            Title = id,
            File = Path.Combine(root, ".litespec", "record.md"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }

    /// <summary>One file under a test project, written on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the test roots folder.</param>
    /// <returns>The full path to the file.</returns>
    static string TestFile(string root, params string[] segments) =>
        WriteFile(Under(root, ["apps", "api", "tests", ..segments]));

    /// <summary>One folder under a test project, created on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the test roots folder.</param>
    /// <returns>The full path to the folder.</returns>
    static string TestFolder(string root, params string[] segments) =>
        Folder(root, ["apps", "api", "tests", ..segments]);

    /// <summary>One file under the withheld proof folder, written on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the withheld proof folder.</param>
    /// <returns>The full path to the file.</returns>
    static string WithheldFile(string root, params string[] segments) =>
        WriteFile(Under(root, [".litespec", "proof", "withheld", ..segments]));

    /// <summary>One folder under the fixture root, created on disk.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the fixture root.</param>
    /// <returns>The full path to the folder.</returns>
    static string Folder(string root, params string[] segments)
    {
        var folder = Under(root, segments);
        Directory.CreateDirectory(folder);

        return folder;
    }

    /// <summary>The full path under the fixture root the segments name.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the fixture root.</param>
    /// <returns>The full path.</returns>
    static string Under(string root, params string[] segments)
    {
        var parts = new List<string> { root };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>Writes one fixture file with minimal contents for its kind.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <returns>The full path to the file.</returns>
    static string WriteFile(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var text = file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            ? "namespace Fixture;\n\npublic sealed class Fixture\n{\n}\n"
            : file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                ? "<Project Sdk=\"Microsoft.NET.Sdk\" />\n"
                : "id: fixture\n";
        File.WriteAllText(file, text);

        return file;
    }
}
