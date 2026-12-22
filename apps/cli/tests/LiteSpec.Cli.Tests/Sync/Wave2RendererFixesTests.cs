using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the wave 2 renderer precision fixes: a Contracts-published typed identifier never leaves a dead Domain identifier-folder using on a message or its dispatch factory, ISO 8601 week durations parse as seven days each, and a real property named <c>Summary</c> never renders the placeholder summary.</summary>
public sealed class Wave2RendererFixesTests
{
    /// <summary>A command message rendered into a Contracts namespace without a model emits the Contracts identifier folder using and no Domain identifier folder using.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ContractsMessageEmitsNoDomainIdentifierUsing()
    {
        var text = UseCaseMessagesRenderer.RenderMessageDotnet(
            "use-case/lending.borrow-copy",
            "Borrow copy",
            "command",
            "BorrowCopyCommand",
            "BorrowCopyCommandResult",
            [new("copyId", "The copy the reader borrows.", "CopyId", "aggregate/lending.copy")],
            "Library.Lending.Contracts.Loans.BorrowCopy.Inputs",
            "Library.Lending.Contracts.Loans.BorrowCopy.Outputs",
            "Library.{Module}");

        Assert.Contains("using Library.Lending.Contracts.Copies.Identifiers;", text);
        Assert.DoesNotContain(".Domain.Copies.Identifiers", text);
    }

    /// <summary>The dispatch factory of a Contracts command rendered without a model carries the Contracts identifier folder using and no Domain identifier folder using.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ContractsDispatchEmitsNoDomainIdentifierUsing()
    {
        var text = UseCaseMessagesRenderer.RenderDispatchDotnet(
            "BorrowCopyCommand",
            [new("copyId", "The copy the reader borrows.", "CopyId", "aggregate/lending.copy")],
            "Library.Lending.Contracts.Loans.BorrowCopy.Inputs",
            "Library.{Module}");

        Assert.Contains("using Library.Lending.Contracts.Copies.Identifiers;", text);
        Assert.DoesNotContain(".Domain.Copies.Identifiers", text);
    }

    /// <summary>Pure ISO 8601 week durations convert at seven days per week, other valid durations keep the XML duration parser, and zero or malformed values stay rejected.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WeekDurationsParseAsSevenDaysEach()
    {
        Assert.True(ReactionDispatchRenderer.TryParseIsoDuration("P1W", out var oneWeek));
        Assert.Equal(TimeSpan.FromDays(7), oneWeek);
        Assert.True(ReactionDispatchRenderer.TryParseIsoDuration("P2W", out var twoWeeks));
        Assert.Equal(TimeSpan.FromDays(14), twoWeeks);
        Assert.True(ReactionDispatchRenderer.TryParseIsoDuration("p3w", out var threeWeeks));
        Assert.Equal(TimeSpan.FromDays(21), threeWeeks);
        Assert.True(ReactionDispatchRenderer.TryParseIsoDuration("PT30M", out var thirtyMinutes));
        Assert.Equal(TimeSpan.FromMinutes(30), thirtyMinutes);
        Assert.False(ReactionDispatchRenderer.TryParseIsoDuration("P0W", out _));
        Assert.False(ReactionDispatchRenderer.TryParseIsoDuration("PW", out _));
        Assert.False(ReactionDispatchRenderer.TryParseIsoDuration("P1X", out _));
        Assert.False(ReactionDispatchRenderer.TryParseIsoDuration("", out _));
    }

    /// <summary>A message field named summary with no meaning, and one whose meaning is the bare property name, both render a full-shape fallback summary instead of the placeholder summary.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SummaryNamedMessageFieldNeverRendersPlaceholderSummary()
    {
        var text = UseCaseMessagesRenderer.RenderMessageDotnet(
            "use-case/lending.summarize-copy",
            "Summarize copy",
            "command",
            "SummarizeCopyCommand",
            "SummarizeCopyCommandResult",
            [
                new("summary", "", "string"),
                new("headline", "Headline", "string"),
            ],
            "Library.Lending.Application.UseCases.Loans.SummarizeCopy.Inputs",
            "Library.Lending.Application.UseCases.Loans.SummarizeCopy.Outputs",
            "Library.{Module}");

        Assert.Contains("/// <summary>Gets the summary value.</summary>", text);
        Assert.Contains("/// <summary>Gets the headline value.</summary>", text);
        Assert.DoesNotContain("/// <summary>Summary.</summary>", text);
        Assert.DoesNotContain("/// <summary>Headline.</summary>", text);
    }

    /// <summary>A transport DTO field named summary with no meaning, and one whose meaning is the bare property name, render the full-shape fallback summary instead of the placeholder summary.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SummaryNamedTransportFieldNeverRendersPlaceholderSummary()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "List Loans", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans"}, "inputs": [{"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");
        var fields = new[]
        {
            new WebApiTransportRenderer.TransportField("summary", "", "string"),
            new WebApiTransportRenderer.TransportField("headline", "Headline", "string"),
        };

        var part = WebApiTransportRenderer.RenderPartDotnet(
            record, "ListLoansQueryStringFilter", fields,
            "Library.Lending.WebApi.Loans.ListLoans.Requests", "Library.{Module}", "The loan filter.", "query-string");

        Assert.Contains("/// <summary>Gets the summary value.</summary>", part);
        Assert.Contains("/// <summary>Gets the headline value.</summary>", part);
        Assert.DoesNotContain("/// <summary>Summary.</summary>", part);
        Assert.DoesNotContain("/// <summary>Headline.</summary>", part);
    }
}
