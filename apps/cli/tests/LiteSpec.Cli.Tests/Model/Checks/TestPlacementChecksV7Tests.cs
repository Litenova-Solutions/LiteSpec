using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the test placement check for trigger, process and flow scenario homes, per-module Domain test projects, seam and plumbing homes, and closed or banned test file names.</summary>
public sealed class TestPlacementChecksV7Tests
{
    /// <summary>A reaction scenario test in its module Reactions On fact folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ReactionScenarioInReactionsFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        model.Records.Add(Rec(RecordTypes.Reaction, "reaction/lending.send-due-notice", "lending/reaction/send-due-notice", temp.Path,
            """{"status": "reviewed", "triggeredBy": ["domain-event/loan.loan-borrowed"]}""", "reaction/lending.send-due-notice"));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/send-due-notice.reminder-sends", "lending/reaction/send-due-notice/scenario/reminder-sends", temp.Path, pageId: "reaction/lending.send-due-notice"));
        var file = TestFile(temp.Path, "Library.Application.Tests", "Lending", "Reactions", "OnLoanBorrowed", "SendDueNoticeReactionTests.cs");
        WriteCode(file, "Library.Application.Tests.Lending.Reactions.OnLoanBorrowed", "SendDueNoticeReactionTests");
        model.Code.Elements.Add(TestElement("SendDueNoticeReactionTests", "Reminder_sends", file, "scenario/send-due-notice.reminder-sends"));

        Assert.Empty(Run(model));
    }

    /// <summary>A reaction scenario test in a use case folder reports its Reactions home.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ReactionScenarioInUseCaseFolderReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        model.Records.Add(Rec(RecordTypes.Reaction, "reaction/lending.send-due-notice", "lending/reaction/send-due-notice", temp.Path,
            """{"status": "reviewed", "triggeredBy": ["domain-event/loan.loan-borrowed"]}""", "reaction/lending.send-due-notice"));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/send-due-notice.reminder-sends", "lending/reaction/send-due-notice/scenario/reminder-sends", temp.Path, pageId: "reaction/lending.send-due-notice"));
        var file = TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "SendDueNoticeReactionTests.cs");
        WriteCode(file, "Library.Application.Tests.Lending.Loans.BorrowCopy", "SendDueNoticeReactionTests");
        model.Code.Elements.Add(TestElement("SendDueNoticeReactionTests", "Reminder_sends", file, "scenario/send-due-notice.reminder-sends"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("Test 'SendDueNoticeReactionTests.Reminder_sends' sits in folder 'Loans', but marks 'scenario/send-due-notice.reminder-sends', so it belongs in 'Lending/Reactions/OnLoanBorrowed/'.", finding.Message);
        Assert.Equal("scenario/send-due-notice.reminder-sends", finding.Subject);
    }

    /// <summary>A job scenario test in its module Jobs folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void JobScenarioInJobsFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        model.Records.Add(Rec(RecordTypes.Job, "job/lending.erase-expired", "lending/job/erase-expired", temp.Path,
            """{"status": "reviewed", "effects": [{"runs": "use-case/lending.borrow-copy"}]}""", "job/lending.erase-expired"));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/erase-expired.expired-erased", "lending/job/erase-expired/scenario/expired-erased", temp.Path, pageId: "job/lending.erase-expired"));
        var file = TestFile(temp.Path, "Library.Application.Tests", "Lending", "Jobs", "EraseExpired", "EraseExpiredJobTests.cs");
        WriteCode(file, "Library.Application.Tests.Lending.Jobs.EraseExpired", "EraseExpiredJobTests");
        model.Code.Elements.Add(TestElement("EraseExpiredJobTests", "Expired_erased", file, "scenario/erase-expired.expired-erased"));

        Assert.Empty(Run(model));
    }

    /// <summary>A job scenario test in a use case folder reports its Jobs home.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void JobScenarioInUseCaseFolderReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        model.Records.Add(Rec(RecordTypes.Job, "job/lending.erase-expired", "lending/job/erase-expired", temp.Path,
            """{"status": "reviewed", "effects": [{"runs": "use-case/lending.borrow-copy"}]}""", "job/lending.erase-expired"));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/erase-expired.expired-erased", "lending/job/erase-expired/scenario/expired-erased", temp.Path, pageId: "job/lending.erase-expired"));
        var file = TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "EraseExpiredJobTests.cs");
        WriteCode(file, "Library.Application.Tests.Lending.Loans.BorrowCopy", "EraseExpiredJobTests");
        model.Code.Elements.Add(TestElement("EraseExpiredJobTests", "Expired_erased", file, "scenario/erase-expired.expired-erased"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("Test 'EraseExpiredJobTests.Expired_erased' sits in folder 'Loans', but marks 'scenario/erase-expired.expired-erased', so it belongs in 'Lending/Jobs/EraseExpired/'.", finding.Message);
        Assert.Equal("scenario/erase-expired.expired-erased", finding.Subject);
    }

    /// <summary>A process scenario test in its module Processes folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ProcessScenarioInProcessesFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        model.Records.Add(Rec(RecordTypes.Process, "process/lending.settle-batch", "lending/process/settle-batch", temp.Path, pageId: "process/lending.settle-batch"));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/settle-batch.batch-settles", "lending/process/settle-batch/scenario/batch-settles", temp.Path, pageId: "process/lending.settle-batch"));
        var file = TestFile(temp.Path, "Library.Application.Tests", "Lending", "Processes", "SettleBatch", "SettleBatchProcessTests.cs");
        WriteCode(file, "Library.Application.Tests.Lending.Processes.SettleBatch", "SettleBatchProcessTests");
        model.Code.Elements.Add(TestElement("SettleBatchProcessTests", "Batch_settles", file, "scenario/settle-batch.batch-settles"));

        Assert.Empty(Run(model));
    }

    /// <summary>A process scenario test in a use case folder reports its Processes home.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ProcessScenarioInUseCaseFolderReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        model.Records.Add(Rec(RecordTypes.Process, "process/lending.settle-batch", "lending/process/settle-batch", temp.Path, pageId: "process/lending.settle-batch"));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/settle-batch.batch-settles", "lending/process/settle-batch/scenario/batch-settles", temp.Path, pageId: "process/lending.settle-batch"));
        var file = TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "SettleBatchProcessTests.cs");
        WriteCode(file, "Library.Application.Tests.Lending.Loans.BorrowCopy", "SettleBatchProcessTests");
        model.Code.Elements.Add(TestElement("SettleBatchProcessTests", "Batch_settles", file, "scenario/settle-batch.batch-settles"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("Test 'SettleBatchProcessTests.Batch_settles' sits in folder 'Loans', but marks 'scenario/settle-batch.batch-settles', so it belongs in 'Lending/Processes/SettleBatch/'.", finding.Message);
        Assert.Equal("scenario/settle-batch.batch-settles", finding.Subject);
    }

    /// <summary>HTTP tests in a flow folder proving the use case scenarios of that flow, and the flow scenario itself, report nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void FlowHttpTestsProvingFlowScenariosReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path, """{"status": "reviewed", "serves": ["step/borrow-a-copy.borrow"]}""");
        model.Records.Add(Rec(RecordTypes.Flow, "flow/borrow-a-copy", "borrow-a-copy", temp.Path,
            """{"status": "reviewed", "steps": [{"id": "step/borrow-a-copy.borrow", "title": "Borrow"}]}"""));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/borrow-a-copy.flow-completes", "borrow-a-copy/scenario/flow-completes", temp.Path, pageId: "flow/borrow-a-copy"));
        var http = TestFile(temp.Path, "Library.WebApi.Tests", "Flows", "BorrowACopy", "BorrowACopyHttpTests.cs");
        WriteCode(http, "Library.WebApi.Tests.Flows.BorrowACopy", "BorrowACopyHttpTests");
        model.Code.Elements.Add(TestElement("BorrowACopyHttpTests", "Borrowing_over_http_succeeds", http, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));
        var feature = TestFile(temp.Path, "Library.WebApi.Tests", "Flows", "BorrowACopy", "BorrowACopyFlowFeatureTests.cs");
        WriteCode(feature, "Library.WebApi.Tests.Flows.BorrowACopy", "BorrowACopyFlowFeatureTests");
        model.Code.Elements.Add(TestElement("BorrowACopyFlowFeatureTests", "Flow_completes", feature, "scenario/borrow-a-copy.flow-completes"));

        Assert.Empty(Run(model));
    }

    /// <summary>A test in a flow folder that no declared flow names reports the flow folder.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void FlowFolderNamingNoDeclaredFlowReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path, """{"status": "reviewed", "serves": ["step/borrow-a-copy.borrow"]}""");
        model.Records.Add(Rec(RecordTypes.Flow, "flow/borrow-a-copy", "borrow-a-copy", temp.Path,
            """{"status": "reviewed", "steps": [{"id": "step/borrow-a-copy.borrow", "title": "Borrow"}]}"""));
        var file = TestFile(temp.Path, "Library.WebApi.Tests", "Flows", "UnknownFlow", "UnknownFlowHttpTests.cs");
        WriteCode(file, "Library.WebApi.Tests.Flows.UnknownFlow", "UnknownFlowHttpTests");
        model.Code.Elements.Add(TestElement("UnknownFlowHttpTests", "Borrowing_over_http_succeeds", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("Test 'UnknownFlowHttpTests.Borrowing_over_http_succeeds' sits in flow folder 'UnknownFlow', but marks 'scenario/borrow-copy.borrowing-an-available-copy-succeeds', and no declared flow names that folder.", finding.Message);
        Assert.Equal("scenario/borrow-copy.borrowing-an-available-copy-succeeds", finding.Subject);
    }

    /// <summary>A Domain test in a per-module Domain test project, under its aggregate and use case folders, reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PerModuleDomainTestInUseCaseFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        var file = TestFile(temp.Path, "Library.Lending.Domain.Tests", "Loans", "BorrowCopy", "BorrowCopyDomainTests.cs");
        WriteCode(file, "Library.Lending.Domain.Tests.Loans.BorrowCopy", "BorrowCopyDomainTests");
        model.Code.Elements.Add(TestElement("BorrowCopyDomainTests", "Borrowing_an_available_copy_succeeds", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        Assert.Empty(Run(model));
    }

    /// <summary>A Domain test in a per-module Domain test project under a folder that names no declared aggregate reports that folder and its use case home.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PerModuleDomainTestInWrongAggregateFolderReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        var file = TestFile(temp.Path, "Library.Lending.Domain.Tests", "Holds", "BorrowCopy", "BorrowCopyDomainTests.cs");
        WriteCode(file, "Library.Lending.Domain.Tests.Holds.BorrowCopy", "BorrowCopyDomainTests");
        model.Code.Elements.Add(TestElement("BorrowCopyDomainTests", "Borrowing_an_available_copy_succeeds", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        var placed = Run(model);

        Assert.Equal(2, placed.Count);
        Assert.Single(placed, finding => finding.Message == "Test 'BorrowCopyDomainTests.Borrowing_an_available_copy_succeeds' sits in folder 'Holds', but marks 'scenario/borrow-copy.borrowing-an-available-copy-succeeds', so it belongs in 'Lending/Loans/BorrowCopy/'.");
        Assert.Single(placed, finding => finding.Message == "Folder 'apps/api/tests/Library.Lending.Domain.Tests/Holds' names no declared aggregate or module-level use case of module 'Lending'.");
    }

    /// <summary>A transitions test directly in its aggregate folder of a per-module Domain test project reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PerModuleDomainTransitionsTestInAggregateFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        var file = TestFile(temp.Path, "Library.Lending.Domain.Tests", "Loans", "LoanTransitionsTests.cs");
        WriteCode(file, "Library.Lending.Domain.Tests.Loans", "LoanTransitionsTests");
        model.Code.Elements.Add(TestElement("LoanTransitionsTests", "Borrowing_an_available_copy_succeeds", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        Assert.Empty(Run(model));
    }

    /// <summary>A seam contract test in its producer to consumer folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void SeamContractTestInSeamFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        var file = TestFile(temp.Path, "Library.Application.Tests", "Seams", "LendingToBilling", "BorrowCopySeamContractTests.cs");
        WriteCode(file, "Library.Application.Tests.Seams.LendingToBilling", "BorrowCopySeamContractTests");
        model.Code.Elements.Add(TestElement("BorrowCopySeamContractTests", "Loan_envelope_crosses_the_seam", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        Assert.Empty(Run(model));
    }

    /// <summary>A plumbing test in the plumbing folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PlumbingTestInPlumbingFolderReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        var file = TestFile(temp.Path, "Library.Application.Tests", "Plumbing", "BorrowCopyPlumbingTests.cs");
        WriteCode(file, "Library.Application.Tests.Plumbing", "BorrowCopyPlumbingTests");
        model.Code.Elements.Add(TestElement("BorrowCopyPlumbingTests", "Borrowing_an_available_copy_succeeds", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        Assert.Empty(Run(model));
    }

    /// <summary>Test and support files with banned batch or vague name fragments report the fragment, in a test project and under the withheld proof folder alike.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void BannedFileNamesReportPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        WriteCode(TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "BorrowCopyPart1ScenarioTests.cs"), "Library.Application.Tests.Lending.Loans.BorrowCopy", "BorrowCopyPart1ScenarioTests");
        WriteCode(TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "BorrowCopyCoreScenarioTests.cs"), "Library.Application.Tests.Lending.Loans.BorrowCopy", "BorrowCopyCoreScenarioTests");
        WriteCode(TestFile(temp.Path, "Library.Application.Tests", "Support", "LendingHelpers.cs"), "Library.Application.Tests.Support", "LendingHelpers");
        var withheld = Path.Combine(temp.Path, ".litespec", "proof", "withheld", "Library.Withheld.Tests", "Loans", "LoansEntriesAWithheldTests.cs");
        WriteCode(withheld, "Library.Withheld.Tests.Loans", "LoansEntriesAWithheldTests");

        var placed = Run(model);

        Assert.Equal(4, placed.Count);
        Assert.All(placed, finding => Assert.EndsWith(".", finding.Message));
        Assert.Single(placed, finding => finding.Message.Contains("BorrowCopyPart1ScenarioTests", StringComparison.Ordinal));
        Assert.Single(placed, finding => finding.Message.Contains("BorrowCopyCoreScenarioTests", StringComparison.Ordinal));
        Assert.Single(placed, finding => finding.Message.Contains("LendingHelpers", StringComparison.Ordinal));
        Assert.Single(placed, finding => finding.Message.Contains("LoansEntriesAWithheldTests", StringComparison.Ordinal));
    }

    /// <summary>A test file and a support file with non-closed role suffixes in a V7 test project report their suffixes.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void NonCanonicalSuffixesInV7ProjectsReportPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        WriteCode(TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "BorrowCopyTests.cs"), "Library.Application.Tests.Lending.Loans.BorrowCopy", "BorrowCopyTests");
        WriteCode(TestFile(temp.Path, "Library.Application.Tests", "Support", "LendingBuilder.cs"), "Library.Application.Tests.Support", "LendingBuilder");

        var placed = Run(model);

        Assert.Equal(2, placed.Count);
        Assert.Single(placed, finding => finding.Message.Contains("no closed test suffix in 'BorrowCopyTests'", StringComparison.Ordinal));
        Assert.Single(placed, finding => finding.Message.Contains("no closed support suffix in 'LendingBuilder'", StringComparison.Ordinal));
    }

    /// <summary>A support file with a closed support suffix and a test file whose PascalCase words only resemble banned words report nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void CleanPascalWordFileNamesInV7ProjectReportNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        WriteCode(TestFile(temp.Path, "Library.Application.Tests", "Support", "LendingTemplateDatabase.cs"), "Library.Application.Tests.Support", "LendingTemplateDatabase");
        WriteCode(TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "BorrowCopyAnotherScenarioTests.cs"), "Library.Application.Tests.Lending.Loans.BorrowCopy", "BorrowCopyAnotherScenarioTests");

        Assert.Empty(Run(model));
    }

    /// <summary>A reaction scenario test in the plumbing folder reports its Reactions home.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ReactionScenarioInPlumbingFolderReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        model.Records.Add(Rec(RecordTypes.Reaction, "reaction/lending.send-due-notice", "lending/reaction/send-due-notice", temp.Path,
            """{"status": "reviewed", "triggeredBy": ["domain-event/loan.loan-borrowed"]}""", "reaction/lending.send-due-notice"));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/send-due-notice.reminder-sends", "lending/reaction/send-due-notice/scenario/reminder-sends", temp.Path, pageId: "reaction/lending.send-due-notice"));
        var file = TestFile(temp.Path, "Library.Application.Tests", "Plumbing", "SendDueNoticeReactionTests.cs");
        WriteCode(file, "Library.Application.Tests.Plumbing", "SendDueNoticeReactionTests");
        model.Code.Elements.Add(TestElement("SendDueNoticeReactionTests", "Reminder_sends", file, "scenario/send-due-notice.reminder-sends"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal("Test 'SendDueNoticeReactionTests.Reminder_sends' sits in module folder 'Plumbing', but marks 'scenario/send-due-notice.reminder-sends'.", finding.Message);
        Assert.Equal("scenario/send-due-notice.reminder-sends", finding.Subject);
    }

    /// <summary>An adapter test file in a use case folder reports the module Adapters home for adapter tests.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void AdapterTestInUseCaseFolderReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        var file = TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "PayoutGatewayAdapterTests.cs");
        WriteCode(file, "Library.Application.Tests.Lending.Loans.BorrowCopy", "PayoutGatewayAdapterTests");
        model.Code.Elements.Add(TestElement("PayoutGatewayAdapterTests", "Borrowing_an_available_copy_succeeds", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Null(finding.Subject);
        Assert.Contains("ends in 'AdapterTests.cs'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("PayoutGatewayAdapterTests.cs", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A seam contract test file in a use case folder reports the seam home for seam contract tests.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void SeamContractTestInUseCaseFolderReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        var file = TestFile(temp.Path, "Library.Application.Tests", "Lending", "Loans", "BorrowCopy", "ExpenseApprovedSeamContractTests.cs");
        WriteCode(file, "Library.Application.Tests.Lending.Loans.BorrowCopy", "ExpenseApprovedSeamContractTests");
        model.Code.Elements.Add(TestElement("ExpenseApprovedSeamContractTests", "Borrowing_an_available_copy_succeeds", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Null(finding.Subject);
        Assert.Contains("ends in 'SeamContractTests.cs'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("ExpenseApprovedSeamContractTests.cs", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A use case scenario test in the flow folder of another flow reports its use case home, even though the use case serves a step of a different flow.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UseCaseScenarioInOtherFlowFolderReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path, """{"status": "reviewed", "serves": ["step/return-a-copy.return"]}""");
        model.Records.Add(Rec(RecordTypes.Flow, "flow/borrow-a-copy", "borrow-a-copy", temp.Path,
            """{"status": "reviewed", "steps": [{"id": "step/borrow-a-copy.borrow", "title": "Borrow"}]}"""));
        model.Records.Add(Rec(RecordTypes.Flow, "flow/return-a-copy", "return-a-copy", temp.Path,
            """{"status": "reviewed", "steps": [{"id": "step/return-a-copy.return", "title": "Return"}]}"""));
        var file = TestFile(temp.Path, "Library.WebApi.Tests", "Flows", "BorrowACopy", "BorrowCopyHttpTests.cs");
        WriteCode(file, "Library.WebApi.Tests.Flows.BorrowACopy", "BorrowCopyHttpTests");
        model.Code.Elements.Add(TestElement("BorrowCopyHttpTests", "Borrowing_over_http_succeeds", file, "scenario/borrow-copy.borrowing-an-available-copy-succeeds"));

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal("scenario/borrow-copy.borrowing-an-available-copy-succeeds", finding.Subject);
        Assert.Contains("sits in flow folder 'BorrowACopy'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("belongs in 'Lending/Loans/BorrowCopy/'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A support file whose name ends in the bare harness suffix reports the closed support suffixes.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void BareHarnessSupportFileReportsPlacementDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BaseModel(temp.Path);
        AddBorrowCopy(model, temp.Path);
        WriteCode(TestFile(temp.Path, "Library.Application.Tests", "Support", "FooHarness.cs"), "Library.Application.Tests.Support", "FooHarness");

        var finding = Assert.Single(Run(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("no closed support suffix in 'FooHarness'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Runs only the test placement check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        TestPlacementChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>A model with the modules root, the host, the test root and the lending module and loan aggregate records.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel BaseModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"lending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };

        model.Records.Add(Rec(RecordTypes.Module, "module/lending", "lending", root));
        model.Records.Add(Rec(RecordTypes.Aggregate, "aggregate/lending.loan", "lending/loans", root));

        return model;
    }

    /// <summary>Adds the borrow copy use case and its borrowing scenario, carried by the use case page.</summary>
    /// <param name="model">The project model to extend.</param>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="raw">The use case record fields as JSON, or null for the plain reviewed record.</param>
    static void AddBorrowCopy(ProjectModel model, string root, string? raw = null)
    {
        model.Records.Add(Rec(RecordTypes.UseCase, "use-case/lending.borrow-copy", "lending/loans/use-case/borrow-copy", root, raw));
        model.Records.Add(Rec(RecordTypes.Scenario, "scenario/borrow-copy.borrowing-an-available-copy-succeeds", "lending/loans/use-case/borrow-copy/scenario/borrowing-an-available-copy-succeeds", root, pageId: "use-case/lending.borrow-copy"));
    }

    /// <summary>One test proving the given scenario.</summary>
    /// <param name="class">The test class name.</param>
    /// <param name="method">The test method name.</param>
    /// <param name="file">The file the test sits in.</param>
    /// <param name="scenarioId">The scenario identifier the proves mark names.</param>
    /// <returns>The marked test element.</returns>
    static MarkedElement TestElement(string @class, string method, string file, string scenarioId) =>
        new(CodeKind.Test, @class, method, file, 3, [new CodeMark(scenarioId, MarkStyle.Xml, MarkVerb.Proves, file, 1)], InTests: true);

    /// <summary>One file under a named test project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="project">The test project folder name.</param>
    /// <param name="segments">The path segments under the test project.</param>
    /// <returns>The full path to the file.</returns>
    static string TestFile(string root, string project, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "tests", project };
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
    /// <param name="qualified">The placement path: module, aggregate and name joined by slashes.</param>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <param name="raw">The record fields as JSON, or null for the plain reviewed record.</param>
    /// <param name="pageId">The identifier of the page record that carries this record as an entry, or null for a page record.</param>
    /// <returns>The record.</returns>
    static LiteSpec.Cli.Model.Records.Record Rec(string type, string id, string qualified, string root, string? raw = null, string? pageId = null)
    {
        using var document = JsonDocument.Parse(raw ?? """{"status": "reviewed"}""");

        return new LiteSpec.Cli.Model.Records.Record
        {
            Type = type,
            Id = id,
            Folder = FolderOf(type, qualified),
            Module = ModuleOf(type, qualified),
            Title = id,
            File = Path.Combine(root, ".litespec", "record.md"),
            Line = 1,
            // A page record carries no page of its own, even when a caller names itself.
            IsEntry = pageId is not null && pageId != id,
            PageId = pageId is not null && pageId != id ? pageId : null,
            Raw = document.RootElement.Clone(),
        };
    }

    /// <summary>The module a record with the placement path sits under: its first segment, when the path names one.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="qualified">The placement path: module, aggregate and name joined by slashes.</param>
    /// <returns>The module name, or null when the identifier names no module.</returns>
    static string? ModuleOf(string type, string qualified)
    {
        var segments = qualified.Split('/');

        return segments.Length >= 2 && segments[0] != type ? segments[0] : null;
    }

    /// <summary>The folder a record with the placement path sits in, under the behavior modules folder.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="qualified">The placement path: module, aggregate and name joined by slashes.</param>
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
