using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> prints the record's contract card before the provisions.</summary>
public sealed class RulesContractCardTests
{
    /// <summary>A handler prints its use case's contract card first, one line per item.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesHandlerPrintsContractCardFirst()
    {
        using var fixture = ModelFixture.Prepare("large");
        var record = Path.Combine(
            fixture.Path,
            ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases",
            "borrow-copy", "borrow-copy.yaml");
        File.AppendAllText(record, "writes:\n- aggregate/lending.loan\n");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("Contract: use-case/lending.borrow-copy - Borrow copy", result.Output);
        Assert.Contains("kind: command; access: grant=permission/borrow-copy tenant=own", result.Output);
        Assert.Contains("input copyId: id, required", result.Output);
        Assert.Contains("input readerId: id, optional", result.Output);
        Assert.Contains("result result/borrow-copy.borrowed: success - Borrowed", result.Output);
        Assert.Contains("refusal result/borrow-copy.copy-unavailable: lending.copy-not-available - This copy is not available, so it cannot be lent now.", result.Output);
        Assert.Contains("raises: domain-event/loan.loan-borrowed", result.Output);
        Assert.Contains("reads: setting/lending.active-loans-per-reader", result.Output);
        Assert.Contains("writes: aggregate/lending.loan", result.Output);
        Assert.Contains("scenario scenario/borrow-copy.borrowing-an-available-copy-succeeds: Borrowing an available copy succeeds", result.Output);
        Assert.True(
            result.Output.IndexOf("Contract: use-case/lending.borrow-copy", StringComparison.Ordinal)
                < result.Output.IndexOf("Required:", StringComparison.Ordinal),
            "The contract card prints before the judgment provisions.");
    }

    /// <summary>A use case record id prints the same card as its handler.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesRecordIdPrintsContractCard()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run("record", "rules", "--root", root, "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        Assert.Contains("Contract: use-case/lending.borrow-copy - Borrow copy", result.Output);
        Assert.Contains("kind: command; access: grant=permission/borrow-copy tenant=own", result.Output);
        Assert.Contains("input copyId: id, required", result.Output);
    }

    /// <summary>A query handler prints each output field with its group.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesQueryHandlerPrintsGroupedOutput()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/ListLoans/ListLoansQueryHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("Contract: use-case/lending.list-loans - List loans", result.Output);
        Assert.Contains("kind: query; access: grant=permission/read-loans tenant=own", result.Output);
        Assert.Contains("output rows.loans: list", result.Output);
    }

    /// <summary>A reaction record id prints its trigger and outcomes.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesReactionIdPrintsTriggerAndOutcomes()
    {
        using var fixture = PrepareReactionFixture();
        var root = fixture.Path;
        var result = TestCli.Run("record", "rules", "--root", root, "reaction/lending.send-due-notice-on-loan-borrowed");

        Assert.Equal(0, result.Status);
        Assert.Contains("Contract: reaction/lending.send-due-notice-on-loan-borrowed - Send Due Notice on Loan Borrowed", result.Output);
        Assert.Contains("triggeredBy: domain-event/loan.loan-borrowed", result.Output);
        Assert.Contains("outcome completed: The due notice was sent to the reader.", result.Output);
        Assert.Contains("effect sends notification/lending.loan-due", result.Output);
        Assert.Contains("scenario scenario/send-due-notice-on-loan-borrowed.borrowed-loan-earns-a-notice: Borrowed Loan Earns a Notice", result.Output);
    }

    /// <summary>A job record id prints its kind, effects with timing, and outcomes.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesJobIdPrintsKindEffectsAndOutcomes()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run("record", "rules", "--root", root, "job/lending.nightly-due-scan");

        Assert.Equal(0, result.Status);
        Assert.Contains("Contract: job/lending.nightly-due-scan - Nightly due scan", result.Output);
        Assert.Contains("kind: scheduled", result.Output);
        Assert.Contains("effect sends notification/lending.loan-due", result.Output);
        Assert.Contains("outcome completed: Every loan due within the notice window was sent its notice.", result.Output);
    }

    /// <summary>With --all, the card still prints before the full checked list.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesAllKeepsContractCard()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("Contract: use-case/lending.borrow-copy - Borrow copy", result.Output);
        Assert.Contains("Checked by a tool:", result.Output);
    }

    /// <summary>A file implementing only an aggregate prints no card.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesAggregateFilePrintsNoCard()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/Domain/Invoice.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Contract:", result.Output);
    }

    /// <summary>A file whose record has no record file prints no card.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesMissingRecordPrintsNoCard()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Contract:", result.Output);
    }

    /// <summary>A process record id prints its trigger, participants, steps and completion.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesProcessIdPrintsTriggerParticipantsAndSteps()
    {
        using var fixture = PrepareProcessFixture();
        var root = fixture.Path;
        var result = TestCli.Run("record", "rules", "--root", root, "process/lending.reader-departure");

        Assert.Equal(0, result.Status);
        Assert.Contains("Contract: process/lending.reader-departure - Reader Departure", result.Output);
        Assert.Contains("triggeredBy: module-event/lending.reader-left", result.Output);
        Assert.Contains("correlationKey: readerId", result.Output);
        Assert.Contains("participants: module/lending", result.Output);
        Assert.Contains("step erase-loans: runs use-case/lending.return-copy", result.Output);
        Assert.Contains("step erase-holds: runs use-case/lending.cancel-hold, after erase-loans", result.Output);
        Assert.Contains("completesWith: use-case/lending.cancel-hold", result.Output);
        Assert.Contains("erases: tenant", result.Output);
        Assert.Contains("scenario scenario/reader-departure.reader-data-erased: Reader Data Erased", result.Output);
    }

    /// <summary>Prepares the large fixture with one scenario added to its reaction record.</summary>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder PrepareReactionFixture()
    {
        var fixture = ModelFixture.Prepare("large");
        try
        {
            var record = Path.Combine(
                fixture.Path,
                ".litespec", "behavior", "modules", "lending", "reactions",
                "send-due-notice-on-loan-borrowed", "send-due-notice-on-loan-borrowed.yaml");
            File.AppendAllText(
                record,
                """
                scenarios:
                - id: scenario/send-due-notice-on-loan-borrowed.borrowed-loan-earns-a-notice
                  title: Borrowed Loan Earns a Notice
                  given: A reader borrowed a copy.
                  when: The loan is borrowed.
                  then: The reader gets one due notice.
                  outcome: completed
                """);
            return fixture;
        }
        catch
        {
            fixture.Dispose();
            throw;
        }
    }

    /// <summary>Prepares the large fixture with one reader-departure process record added.</summary>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder PrepareProcessFixture()
    {
        var fixture = ModelFixture.Prepare("large");
        try
        {
            AddFile(
                fixture,
                ".litespec/behavior/modules/lending/processes/reader-departure/reader-departure.yaml",
                """
                type: process
                id: process/lending.reader-departure
                title: Reader Departure
                summary: When a reader leaves, the departure process erases the reader data in lending.
                triggeredBy: module-event/lending.reader-left
                correlationKey: readerId
                participants:
                - module/lending
                steps:
                - id: erase-loans
                  runs: use-case/lending.return-copy
                - id: erase-holds
                  runs: use-case/lending.cancel-hold
                  after:
                  - erase-loans
                completesWith:
                  runs: use-case/lending.cancel-hold
                erases: tenant
                scenarios:
                - id: scenario/reader-departure.reader-data-erased
                  title: Reader Data Erased
                  given: A reader left with active loans.
                  when: The departure process runs.
                  then: The reader data is erased.
                  outcome: completed
                """);
            return fixture;
        }
        catch
        {
            fixture.Dispose();
            throw;
        }
    }

    /// <summary>Adds one file to a temporary consumer root.</summary>
    /// <param name="root">The temporary consumer root.</param>
    /// <param name="relative">The file path, with forward-slash segments.</param>
    /// <param name="contents">The file contents.</param>
    static void AddFile(TempFolder root, string relative, string contents)
    {
        var file = Path.Combine(root.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, contents);
    }
}
