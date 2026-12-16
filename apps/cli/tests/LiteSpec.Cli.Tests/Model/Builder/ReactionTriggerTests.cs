using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Builder;

/// <summary>Proves a reaction or job without a mark links no use case and reports mark-missing.</summary>
public sealed class ReactionTriggerTests
{
    /// <summary>An unmarked reaction links nothing, whatever its trigger names.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ReactionWithoutAMarkLinksNothingAndReportsMarkMissing()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/notify-overdue.yaml", UseCaseJson);
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/reactions/send-notice-on-loan-borrowed.yaml", ReactionJson);
        Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/OnLoanBorrowed/NotifyReaderOnLoanBorrowedHandler.cs", ReactionFile);

        using var document = Build(temp.Path);
        var root = document.RootElement;

        Assert.DoesNotContain(root.GetProperty("links").GetProperty("implements").EnumerateArray(), link => link.GetProperty("path").GetString() == "apps/api/src/Modules/Library.Lending/Application/OnLoanBorrowed/NotifyReaderOnLoanBorrowedHandler.cs");
        var completion = CompletionOf(root, "use-case/lending.notify-overdue");

        Assert.Equal("unfulfilled", completion.GetProperty("stage").GetString());
        Assert.Equal(0, completion.GetProperty("counts").GetProperty("code found").GetProperty("done").GetInt32());

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var missing = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("mark-missing") && candidate.Contains("NotifyReaderOnLoanBorrowedHandler.cs"));

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", missing);
    }

    /// <summary>An unmarked job with no job record links nothing and reports job-unrecorded, whatever its name names.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void JobWithoutAMarkOrRecordLinksNothingAndReportsJobUnrecorded()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/ListLoans/ListLoansJob.cs", JobFile);

        using var document = Build(temp.Path);

        Assert.DoesNotContain(document.RootElement.GetProperty("links").GetProperty("implements").EnumerateArray(), link => link.GetProperty("path").GetString() == "apps/api/src/Modules/Library.Lending/Application/ListLoans/ListLoansJob.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unrecorded = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("job-unrecorded") && candidate.Contains("ListLoansJob.cs"));

        Assert.Equal(1, check.Status);
        Assert.Contains("[G]", unrecorded);
        Assert.DoesNotContain(check.Output.Split('\n'), candidate => candidate.Contains("mark-missing") && candidate.Contains("ListLoansJob.cs"));
    }

    /// <summary>A marked handler subscribed to a domain event does not answer a module-event trigger.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ModuleEventTriggerWithoutSubscriberReportsUnhandled()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/notify-overdue.yaml", UseCaseJson);
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/reactions/send-notice-on-loan-borrowed.yaml", ModuleReactionJson);
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/loan-borrowed/loan-borrowed.yaml", ModuleEventJson);
        Write(temp.Path, "apps/api/src/Modules/Library.Lending/Domain/Loans/Events/LoanBorrowedEvent.cs", DomainEventFile);
        Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/OnLoanBorrowed/NotifyReaderOnLoanBorrowedHandler.cs", MarkedReactionFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var unhandled = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("reaction-trigger-unhandled") && candidate.Contains("reaction/lending.send-notice-on-loan-borrowed"));

        Assert.Equal(1, check.Status);
        Assert.Contains("module-event/lending.loan-borrowed", unhandled);
    }

    static JsonDocument Build(string root)
    {
        var config = ConsumerConfig.Load(root);
        var model = ModelBuilder.Build(config);

        return JsonDocument.Parse(model.ToJson());
    }

    static JsonElement CompletionOf(JsonElement root, string id) =>
        root.GetProperty("records").EnumerateArray()
            .Single(record => record.GetProperty("id").GetString() == id)
            .GetProperty("completion");

    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    const string UseCaseJson = """
        {
          "type": "use-case",
          "id": "use-case/lending.notify-overdue",
          "title": "Notify overdue",
          "kind": "command",
          "access": {
            "grant": "system",
            "tenant": "own"
          },
          "via": [
            "entry-point/library-app"
          ],
          "fulfills": [
            "requirement/borrowing.loan-period-days"
          ],
          "results": [
            {
              "id": "result/notify-overdue.notified",
              "title": "Notified",
              "outcome": "success",
              "meaning": "The reader is told."
            }
          ]
        }
        """;

    const string ReactionJson = """
        {
          "type": "reaction",
          "id": "reaction/lending.send-notice-on-loan-borrowed",
          "title": "Send notice on loan borrowed",
          "triggeredBy": [
            "domain-event/loan.loan-borrowed"
          ],
          "effects": [
            {
              "runs": "use-case/lending.notify-overdue",
              "timing": "async"
            }
          ],
          "fulfills": [
            "requirement/borrowing.loan-period-days"
          ]
        }
        """;

    const string ModuleReactionJson = """
        {
          "type": "reaction",
          "id": "reaction/lending.send-notice-on-loan-borrowed",
          "title": "Send notice on loan borrowed",
          "triggeredBy": [
            "module-event/lending.loan-borrowed"
          ],
          "effects": [
            {
              "runs": "use-case/lending.notify-overdue",
              "timing": "async"
            }
          ],
          "fulfills": [
            "requirement/borrowing.loan-period-days"
          ]
        }
        """;

    const string ModuleEventJson = """
        {
          "type": "module-event",
          "id": "module-event/lending.loan-borrowed",
          "title": "Loan borrowed",
          "translates": "domain-event/loan.loan-borrowed",
          "fields": [
            "loanId"
          ],
          "compatibility": "Adding a field with a default is compatible."
        }
        """;

    const string DomainEventFile = """
        namespace Library.Lending.Domain.Loans.Events;

        /// <implements>domain-event/loan.loan-borrowed</implements>
        public sealed record LoanBorrowedEvent : IDomainEvent
        {
        }
        """;

    const string MarkedReactionFile = """
        namespace Library.Application.Lending.Loans.OnLoanBorrowed;

        /// <implements>reaction/lending.send-notice-on-loan-borrowed</implements>
        public sealed class NotifyReaderOnLoanBorrowedHandler : IEventHandler<LoanBorrowedEvent>
        {
            public Task HandleAsync(LoanBorrowedEvent raised) => Task.CompletedTask;
        }
        """;

    const string ReactionFile = """
        namespace Library.Application.Lending.Loans.OnLoanBorrowed;

        /// <summary>Notifies the reader when a loan is borrowed.</summary>
        public sealed class NotifyReaderOnLoanBorrowedHandler : IEventHandler<LoanBorrowedEvent>
        {
            public Task HandleAsync(LoanBorrowedEvent raised) => Task.CompletedTask;
        }
        """;

    const string JobFile = """
        namespace Library.Application.Lending.Loans.ListLoans;

        /// <summary>Warms the loan list on a schedule.</summary>
        public sealed class ListLoansJob : BackgroundService
        {
            protected override Task ExecuteAsync(CancellationToken stopping) => Task.CompletedTask;
        }
        """;
}
