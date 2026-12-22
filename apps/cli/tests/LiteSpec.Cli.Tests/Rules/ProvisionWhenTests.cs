using System.Text.Json;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> evaluates applicability conditions against the marked record.</summary>
public sealed class ProvisionWhenTests : IClassFixture<ProvisionWhenTests.LargeFixture>
{
    /// <summary>The shared large fixture, prepared once for the class.</summary>
    readonly LargeFixture large;

    /// <summary>Initializes a new instance of the <see cref="ProvisionWhenTests"/> class with the shared large fixture.</summary>
    /// <param name="large">The large fixture, prepared once for the class.</param>
    public ProvisionWhenTests(LargeFixture large) => this.large = large;

    /// <summary>The large fixture prepared once, read by every plain rules case of the class.</summary>
    public sealed class LargeFixture : IDisposable
    {
        /// <summary>Initializes a new instance of the <see cref="LargeFixture"/> class and prepares the large fixture.</summary>
        public LargeFixture() => Folder = ModelFixture.Prepare("large");

        /// <summary>Gets the folder holding the prepared fixture.</summary>
        internal TempFolder Folder { get; }

        /// <summary>Deletes the prepared fixture.</summary>
        public void Dispose() => Folder.Dispose();
    }

    /// <summary>A command handler omits the upload and document-number provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesCommandHandlerOmitsUploadAndDocumentNumber()
    {
        var root = large.Folder.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("litespec/core/backend-api#bound-every-file-upload", result.Output);
        Assert.DoesNotContain("litespec/core/backend-api#store-every-upload-through-infrastructure", result.Output);
        Assert.DoesNotContain("litespec/core/backend-persistence#assign-document-numbers-from-a-sequence", result.Output);
    }

    /// <summary>A plain command prints no provision conditioned on another kind and keeps its judgment list short.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesPlainCommandOmitsEveryOtherKindCondition()
    {
        var root = large.Folder.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, result.Status);

        var conditional = ProvisionWhenSupport.ConditionalIds("query", "upload", "document-number", "erasure", "cross-module");

        Assert.NotEmpty(conditional);

        var returned = result.Output.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("- ", StringComparison.Ordinal))
            .Select(line => line[2..(line.IndexOf(':') > 2 ? line.IndexOf(':') : line.Length)].Trim())
            .Where(id => id.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var id in conditional)
        {
            Assert.DoesNotContain(id, returned);
        }

        Assert.True(
            ProvisionWhenSupport.JudgmentLines(result.Output) <= 40,
            "The judgment groups hold more than 40 lines.");
    }

    /// <summary>A use case taking a receipt keeps the upload provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesUploadUseCaseKeepsUploadProvisions()
    {
        using var fixture = ProvisionWhenSupport.PrepareLargeWithUseCase(
            "report-copy-damage",
            "use-case/lending.report-copy-damage",
            "Report Copy Damage",
            """
            - name: damagePhoto
              meaning: A photo of the damaged copy.
              type: id
              required: false
              origin: caller
              classification: internal
            """,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Copies/ReportCopyDamage/ReportCopyDamageCommandHandler.cs",
            "Library.Lending.Application.UseCases.Copies.ReportCopyDamage",
            "ReportCopyDamageCommandHandler");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Copies/ReportCopyDamage/ReportCopyDamageCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-api#store-every-upload-through-infrastructure:", result.Output);
    }

    /// <summary>A use case issuing a payout number keeps the document-number provision.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesPayoutUseCaseKeepsDocumentNumberProvision()
    {
        using var fixture = ProvisionWhenSupport.PrepareLargeWithUseCase(
            "issue-loan-voucher",
            "use-case/lending.issue-loan-voucher",
            "Issue Loan Voucher",
            """
            - name: copyId
              meaning: The copy the reader borrowed.
              type: id
              required: true
              origin: caller
              classification: internal
            """,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/IssueLoanVoucher/IssueLoanVoucherCommandHandler.cs",
            "Library.Lending.Application.UseCases.Loans.IssueLoanVoucher",
            "IssueLoanVoucherCommandHandler");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/IssueLoanVoucher/IssueLoanVoucherCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-persistence#assign-document-numbers-from-a-sequence:", result.Output);
    }

    /// <summary>A query and a command collapse different record provisions, each leaving the other kind out.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesQueryAndCommandCollapseDifferentProvisions()
    {
        var root = large.Folder.Path;
        var query = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/ListLoans/ListLoansQueryHandler.cs");
        var command = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, query.Status);
        Assert.Equal(0, command.Status);

        // 7.0.0 added command-only provisions (consistency, conflicts, replay), so the totals can match; the sets still differ.
        Assert.Contains("- litespec/core/backend-persistence#query-through-the-read-session:", query.Output);
        Assert.DoesNotContain("- litespec/core/backend-persistence#query-through-the-read-session:", command.Output);
        Assert.Contains("- litespec/core/backend-application#implement-one-outcome-path-per-command:", command.Output);
        Assert.DoesNotContain("- litespec/core/backend-application#implement-one-outcome-path-per-command:", query.Output);
    }

    /// <summary>An erasure use case collapses more than a command without erasure.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesErasureCollapsesMoreThanPlainCommand()
    {
        using var fixture = ProvisionWhenSupport.PrepareLargeWithUseCase(
            "erase-reader-data",
            "use-case/lending.erase-reader-data",
            "Erase Reader Data",
            """
            - name: readerId
              meaning: The reader whose data is erased.
              type: id
              required: true
              origin: caller
              classification: personal
            """,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Readers/EraseReaderData/EraseReaderDataCommandHandler.cs",
            "Library.Lending.Application.UseCases.Readers.EraseReaderData",
            "EraseReaderDataCommandHandler");
        var root = fixture.Path;
        var erasure = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Readers/EraseReaderData/EraseReaderDataCommandHandler.cs");
        var plain = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, erasure.Status);
        Assert.Equal(0, plain.Status);
        Assert.True(
            ProvisionWhenSupport.CollapsedCount(erasure.Output, "use-case/lending.erase-reader-data") > ProvisionWhenSupport.CollapsedCount(plain.Output, "use-case/lending.borrow-copy"),
            "The erasure handler collapses its erasure provisions while the plain command leaves them out.");
    }

    /// <summary>A record identifier prints conditional provisions with their condition shown.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesRecordIdShowsWhenCondition()
    {
        var root = large.Folder.Path;
        var result = TestCli.Run("record", "rules", "--root", root, "use-case/lending.list-loans", "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-application#validate-query-input:", result.Output);
        Assert.Contains("when query", result.Output);
    }
}
