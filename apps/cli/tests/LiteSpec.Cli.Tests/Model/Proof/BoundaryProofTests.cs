using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Proof;

/// <summary>Proves a test confirms through the boundary it drives: a Domain unit test through the aggregate act, and a background scenario one hop out through its trigger.</summary>
public sealed class BoundaryProofTests
{
    /// <summary>A Domain unit test invoking the aggregate act and asserting the refusal code confirms a refusal scenario.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void DomainRefusalScenarioConfirms()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Domain.Tests/Loans/BorrowCopyDomainTests.cs", DomainRefusalFile);

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A Domain unit test invoking the aggregate act and asserting the loan confirms a success scenario.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void DomainSuccessScenarioConfirms()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/success-scenario.yaml", SuccessScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Domain.Tests/Loans/BorrowCopyDomainTests.cs", DomainSuccessFile);

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-available-copy-succeeds").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A Domain unit test invoking the governed aggregate's act and asserting its refusal code confirms a rule claim.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void DomainRuleClaimConfirms()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, "apps/api/tests/Library.Domain.Tests/Loans/BorrowerRuleDomainTests.cs", DomainRuleFile);

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "rule/loan.has-one-borrower").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A Domain unit test constructing a handler directly confirms nothing: no boundary allows handler construction.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void DomainTestConstructingAHandlerDoesNotConfirm()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/success-scenario.yaml", SuccessScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Domain.Tests/Loans/DirectDomainTests.cs", DomainHandlerFile);

        using var document = Build(temp.Path);

        Assert.False(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-available-copy-succeeds").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An integration test constructing the aggregate directly confirms nothing: the allowance holds only at the Domain boundary.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void IntegrationTestConstructingTheAggregateDoesNotConfirm()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/success-scenario.yaml", SuccessScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/DirectAggregateTests.cs", IntegrationAggregateFile);

        using var document = Build(temp.Path);

        Assert.False(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-available-copy-succeeds").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An integration test sending a producer message one hop upstream and asserting the outcome confirms a reaction scenario, with no steps.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void ReactionScenarioConfirmsThroughProducerDispatch()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteBackgroundRecords(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/DueNoticeProducerTests.cs", ProducerFile);

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/send-due-notice.due-notice-sent").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An integration test dispatching the trigger event through the mediator and asserting the outcome confirms a reaction scenario, with no steps.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void ReactionScenarioConfirmsThroughTriggerDispatch()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteBackgroundRecords(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/DueNoticeTriggerTests.cs", TriggerFile);

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/send-due-notice.due-notice-sent").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An integration test executing the job through its host and asserting the outcome confirms a job scenario, with no steps.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void JobScenarioConfirmsThroughHostExecution()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteBackgroundRecords(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/DueScanJobTests.cs", JobFile);

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/send-due-notice.due-notice-sent").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A background dispatch without any assertion confirms nothing.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void BackgroundDispatchWithoutAnAssertionDoesNotConfirm()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteBackgroundRecords(temp.Path);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/DueNoticeSilentTests.cs", SilentFile);

        using var document = Build(temp.Path);

        Assert.False(ProvesLink(document.RootElement, "scenario/send-due-notice.due-notice-sent").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>Writes the background use case, the reaction and job that run it, and its success scenario.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    static void WriteBackgroundRecords(string root)
    {
        TestRecords.Write(root, ".litespec/behavior/modules/lending/aggregates/loans/use-cases/send-due-notice/send-due-notice.yaml", SendDueNoticeJson);
        TestRecords.Write(root, ".litespec/behavior/modules/lending/reactions/send-due-notice-on-loan-borrowed/send-due-notice-on-loan-borrowed.yaml", ReactionJson);
        TestRecords.Write(root, ".litespec/behavior/modules/lending/jobs/nightly-due-scan/nightly-due-scan.yaml", JobJson);
        TestRecords.Write(root, ".litespec/behavior/modules/lending/aggregates/loans/due-notice-scenario.yaml", DueNoticeScenarioJson);
    }

    static JsonElement ProvesLink(JsonElement root, string claim)
    {
        foreach (var link in root.GetProperty("links").GetProperty("proves").EnumerateArray())
        {
            if (link.GetProperty("claim").GetString() == claim)
            {
                return link;
            }
        }

        throw new InvalidOperationException($"No proves link claims '{claim}'.");
    }

    static JsonDocument Build(string root)
    {
        var config = ConsumerConfig.Load(root);
        var model = ModelBuilder.Build(config);

        return JsonDocument.Parse(model.ToJson());
    }

    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    const string SuccessScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-available-copy-succeeds",
          "title": "Borrowing an available copy succeeds",
          "given": "A copy sits available on its shelf.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.borrowed",
          "then": "The loan is active."
        }
        """;

    const string RefusalScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses",
          "title": "Borrowing an unavailable copy refuses",
          "given": "A copy is lent out.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.copy-unavailable",
          "then": "The copy stays shelved."
        }
        """;

    const string SendDueNoticeJson = """
        {
          "type": "use-case",
          "id": "use-case/lending.send-due-notice",
          "title": "Send due notice",
          "kind": "command",
          "access": { "grant": "permission/borrow-copy", "tenant": "own" },
          "fulfills": ["requirement/borrowing.max-active-loans"],
          "via": ["entry-point/library-app"],
          "idempotency": { "mode": "none", "reason": "Each notice is sent once per loan." },
          "audit": { "exemptBecause": "Internal state transition covered by its aggregate lifecycle." },
          "steps": [{ "statement": "Send the due notice for the borrowed copy." }],
          "results": [{ "id": "result/send-due-notice.sent", "title": "Sent", "outcome": "success", "meaning": "The due notice is sent." }]
        }
        """;

    const string ReactionJson = """
        {
          "type": "reaction",
          "id": "reaction/lending.send-due-notice-on-loan-borrowed",
          "title": "Send Due Notice on Loan Borrowed",
          "triggeredBy": ["domain-event/loan.loan-borrowed"],
          "effects": [{ "runs": "use-case/lending.send-due-notice" }],
          "outcomes": [{ "name": "completed", "meaning": "The due notice was sent." }],
          "fulfills": ["requirement/borrowing.max-active-loans"]
        }
        """;

    const string JobJson = """
        {
          "type": "job",
          "id": "job/lending.nightly-due-scan",
          "title": "Nightly due scan",
          "kind": "scheduled",
          "schedule": { "every": "P1D", "timeZone": "Europe/Amsterdam" },
          "effects": [{ "runs": "use-case/lending.send-due-notice" }],
          "outcomes": [{ "name": "completed", "meaning": "Every due loan was sent its notice." }],
          "fulfills": ["requirement/borrowing.max-active-loans"]
        }
        """;

    const string DueNoticeScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/send-due-notice.due-notice-sent",
          "title": "The due notice is sent",
          "given": "A copy is borrowed.",
          "when": "The loan is borrowed.",
          "result": "result/send-due-notice.sent",
          "then": "The reader holds the due notice."
        }
        """;

    const string DomainSuccessFile = """
        namespace Library.Domain.Tests.Loans;

        public sealed class BorrowCopyDomainTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public void BorrowingAnAvailableCopySucceeds()
            {
                var copy = Copy.Register("barcode-1");
                var loan = Loan.Borrow(copy, "reader-1");
                Assert.NotNull(loan);
            }
        }
        """;

    const string DomainRefusalFile = """
        namespace Library.Domain.Tests.Loans;

        public sealed class BorrowCopyDomainTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            [Fact]
            public void BorrowingAnUnavailableCopyRefuses()
            {
                var copy = Copy.Register("barcode-1");
                var refusal = Assert.Throws<LoanCopyUnavailableDomainException>(() => Loan.Borrow(copy, "reader-1"));
                Assert.Contains("lending.copy-not-available", refusal.Code);
            }
        }
        """;

    const string DomainRuleFile = """
        namespace Library.Domain.Tests.Loans;

        public sealed class BorrowerRuleDomainTests
        {
            /// <proves>rule/loan.has-one-borrower</proves>
            [Fact]
            public void ASecondBorrowerRefuses()
            {
                var loan = Loan.Borrow(Copy.Register("barcode-1"), "reader-1");
                var refusal = Assert.Throws<LoanCopyUnavailableDomainException>(() => loan.AssignBorrower("reader-2"));
                Assert.Contains("lending.copy-not-available", refusal.Code);
            }
        }
        """;

    const string DomainHandlerFile = """
        namespace Library.Domain.Tests.Loans;

        public sealed class DirectDomainTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public void BorrowingThroughAHandler()
            {
                var handler = new BorrowCopyCommandHandler();
                var copy = Copy.Register("barcode-1");
                Assert.NotNull(handler);
                Assert.NotNull(copy);
            }
        }
        """;

    const string IntegrationAggregateFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class DirectAggregateTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
            [Fact]
            public async Task BorrowingBesideTheAggregate()
            {
                var loan = new Loan("loan-1");
                var command = new BorrowCopyCommand { CopyId = "copy-1" };
                var outcome = await gateway.SendAsync(command);
                Assert.NotNull(outcome);
                Assert.NotNull(loan);
            }
        }
        """;

    const string ProducerFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class DueNoticeProducerTests(TestApi api)
        {
            /// <proves>scenario/send-due-notice.due-notice-sent</proves>
            [Fact]
            public async Task BorrowingSendsTheDueNotice()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var commands = scope.ServiceProvider.GetRequiredService<ICommandMediator>();
                var outcome = await commands.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
                Assert.NotNull(outcome);
            }
        }
        """;

    const string TriggerFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class DueNoticeTriggerTests(TestApi api)
        {
            /// <proves>scenario/send-due-notice.due-notice-sent</proves>
            [Fact]
            public async Task DispatchingTheBorrowSendsTheDueNotice()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var mediator = scope.ServiceProvider.GetRequiredService<ICommandMediator>();
                await mediator.PublishAsync(new LoanBorrowedDomainEvent("loan-1"));
                Assert.NotNull(mediator);
            }
        }
        """;

    const string JobFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class DueScanJobTests(TestApi api)
        {
            /// <proves>scenario/send-due-notice.due-notice-sent</proves>
            [Fact]
            public async Task TheNightlyScanSendsDueNotices()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var host = scope.ServiceProvider.GetRequiredService<INightlyDueScanHost>();
                var outcome = await host.RunAsync();
                Assert.NotNull(outcome);
            }
        }
        """;

    const string SilentFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class DueNoticeSilentTests(TestApi api)
        {
            /// <proves>scenario/send-due-notice.due-notice-sent</proves>
            [Fact]
            public async Task BorrowingWithoutAnAssertion()
            {
                await using var scope = api.Services.CreateAsyncScope();
                var commands = scope.ServiceProvider.GetRequiredService<ICommandMediator>();
                await commands.SendAsync(new BorrowCopyCommand { CopyId = "copy-1" });
            }
        }
        """;
}

