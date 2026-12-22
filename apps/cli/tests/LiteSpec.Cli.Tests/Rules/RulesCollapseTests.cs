using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves a code path collapses the record's provisions into one line per record.</summary>
public sealed class RulesCollapseTests
{
    /// <summary>A handler collapses the provisions matched only through its marked record.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesHandlerCollapsesRecordProvisions()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("use-case/lending.borrow-copy: ", result.Output);
        Assert.Contains(" provisions about the record; model check checks ", result.Output);
        Assert.Contains("run rules use-case/lending.borrow-copy for the rest", result.Output);
        Assert.DoesNotContain("- litespec/core/model#connect-every-behavior-record-to-intent:", result.Output);
    }

    /// <summary>A record identifier still prints the record provisions in full.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesRecordIdPrintsRecordProvisionsInFull()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run("record", "rules", "--root", root, "use-case/lending.borrow-copy", "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/model#connect-every-behavior-record-to-intent:", result.Output);
        Assert.DoesNotContain("provisions about the record", result.Output);
    }

    /// <summary>A record file still prints the record provisions in full.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesRecordFilePrintsRecordProvisionsInFull()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            ".litespec/behavior/modules/lending/aggregates/loans/use-cases/borrow-copy/borrow-copy.yaml",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/model#connect-every-behavior-record-to-intent:", result.Output);
        Assert.DoesNotContain("provisions about the record", result.Output);
    }

    /// <summary>A handler still prints the provisions matching its own kind one by one.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesHandlerKeepsCodeProvisionsIndividual()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage:", result.Output);
    }
}
