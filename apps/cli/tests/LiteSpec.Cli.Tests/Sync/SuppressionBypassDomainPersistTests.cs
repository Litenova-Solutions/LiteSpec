using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the Domain and Persistence sync renderers honor suppression bypass and deleted paths, record a suppressed audit entry naming the hand-written suppressor whenever a hand-written file suppresses generation, and resolve an ambiguous transition refusal mapping from an explicit transition refusal field.</summary>
public sealed class SuppressionBypassDomainPersistTests
{
    /// <summary>A hand-written Domain typed identifier suppresses only its own generated file with a suppressed audit entry, while a bypassed build or a build deleting the suppressor emits it again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DomainTypedIdSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        var identifiers = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Identifiers");
        Directory.CreateDirectory(identifiers);
        var handWrittenPath = Path.Combine(identifiers, "LoanId.cs");
        File.WriteAllText(
            handWrittenPath,
            """
            namespace Library.Lending.Domain.Loans.Identifiers;

            /// <summary>The hand-written loan identifier.</summary>
            public readonly record struct LoanId(System.Guid Value);
            """);
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            AggregateRecord("aggregate/lending.loan", "lending"),
            AggregateRecord("aggregate/lending.copy", "lending"));

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Identifiers", "LoanId.generated.cs"), StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Copies", "Identifiers", "CopyId.generated.cs"), StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("Loans/Identifiers/LoanId.generated.cs", StringComparison.Ordinal));
        Assert.Equal("typed-ids", suppressed.Kind);
        Assert.Equal("aggregate/lending.loan", suppressed.RecordId);
        Assert.Equal("file-name", suppressed.Trigger);
        Assert.EndsWith("LoanId.cs", suppressed.SuppressorPath);

        var bypassAudit = new List<SyncPlan.SyncAuditEntry>();
        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true, AuditSink: bypassAudit));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Identifiers", "LoanId.generated.cs"), StringComparison.Ordinal));
        Assert.DoesNotContain(
            bypassAudit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("Loans/Identifiers/LoanId.generated.cs", StringComparison.Ordinal));

        var afterDeletion = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(DeletedPaths: new HashSet<string> { Path.GetFullPath(handWrittenPath) }));

        Assert.Contains(afterDeletion.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Identifiers", "LoanId.generated.cs"), StringComparison.Ordinal));
    }

    /// <summary>A hand-written Contracts typed identifier suppresses only its own generated file with a suppressed audit entry, while a bypassed build emits it again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ContractsTypedIdSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        var sibling = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts");
        Directory.CreateDirectory(Path.Combine(sibling, "Loans"));
        File.WriteAllText(
            Path.Combine(sibling, "Loans", "LoanId.cs"),
            """
            namespace Library.Lending.Contracts;

            /// <summary>The hand-written loan identifier.</summary>
            public readonly record struct LoanId(System.Guid Value);
            """);
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            AggregateRecord("aggregate/lending.loan", "lending"),
            AggregateRecord("aggregate/lending.copy", "lending"));

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "LoanId.generated.cs"), StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Copies", "CopyId.generated.cs"), StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("Loans/LoanId.generated.cs", StringComparison.Ordinal));
        Assert.Equal("typed-ids", suppressed.Kind);
        Assert.Equal("aggregate/lending.loan", suppressed.RecordId);
        Assert.EndsWith("LoanId.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "LoanId.generated.cs"), StringComparison.Ordinal));
    }

    /// <summary>A hand-written domain event file suppresses its generated shell with a suppressed audit entry, while bypassing suppression or deleting that file in the active pass renders the shell again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DomainEventFileSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            EventRecord(
                "domain-event/loan.loan-borrowed",
                "lending",
                """{"meaning": "A copy was lent.", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}]}"""),
            EventRecord(
                "domain-event/loan.loan-returned",
                "lending",
                """{"meaning": "A copy came back.", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}]}"""));
        var eventsFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events");
        Directory.CreateDirectory(eventsFolder);
        var handWrittenPath = Path.Combine(eventsFolder, "LoanBorrowedDomainEvent.cs");
        File.WriteAllText(
            handWrittenPath,
            """
            using Library.Kernel.Domain;
            using Library.Lending.Domain.Loans.Identifiers;

            namespace Library.Lending.Domain.Loans.Events;

            /// <summary>A copy was lent.</summary>
            internal sealed class LoanBorrowedDomainEvent(LoanId LoanId) : IDomainEvent;
            """);

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedDomainEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LoanReturnedDomainEvent.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("Loans/Events/LoanBorrowedDomainEvent.generated.cs", StringComparison.Ordinal));
        Assert.Equal("domain-events", suppressed.Kind);
        Assert.Equal("domain-event/loan.loan-borrowed", suppressed.RecordId);
        Assert.Equal("file-name", suppressed.Trigger);
        Assert.EndsWith("LoanBorrowedDomainEvent.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));

        Assert.Equal(
            2,
            bypassPlan.Files.Count(file => file.AbsolutePath.EndsWith("DomainEvent.generated.cs", StringComparison.Ordinal)));

        var afterDeletion = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(DeletedPaths: new HashSet<string> { Path.GetFullPath(handWrittenPath) }));

        Assert.Equal(
            2,
            afterDeletion.Files.Count(file => file.AbsolutePath.EndsWith("DomainEvent.generated.cs", StringComparison.Ordinal)));
    }

    /// <summary>A hand-written payload type file suppresses only its own generated payload file with a suppressed audit entry, while the event file still renders and a bypassed build emits the payload again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DomainEventPayloadSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            EventRecord(
                "domain-event/loan.loan-borrowed",
                "lending",
                """{"meaning": "A copy was lent.", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "borrower", "type": "object", "meaning": "The borrower who took the copy.", "fields": [{"name": "readerId", "type": "id", "identifies": "aggregate/lending.reader"}, {"name": "joinedOn", "type": "date"}]}]}"""));
        var eventsFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events");
        Directory.CreateDirectory(eventsFolder);
        File.WriteAllText(
            Path.Combine(eventsFolder, "LoanBorrowedDomainEventBorrower.cs"),
            """
            namespace Library.Lending.Domain.Loans.Events;

            /// <summary>The hand-written borrower payload.</summary>
            internal sealed class LoanBorrowedDomainEventBorrower
            {
            }
            """);

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedDomainEvent.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedDomainEventBorrower.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("Loans/Events/LoanBorrowedDomainEventBorrower.generated.cs", StringComparison.Ordinal));
        Assert.Equal("domain-event/loan.loan-borrowed", suppressed.RecordId);
        Assert.EndsWith("LoanBorrowedDomainEventBorrower.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedDomainEventBorrower.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written contract payload record file suppresses only that payload file with a suppressed audit entry, while the event record and its other payload records still render and a bypassed build emits the payload again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ContractEventPayloadSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        var handDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Contracts", "Loans", "Events");
        Directory.CreateDirectory(handDir);
        File.WriteAllText(
            Path.Combine(handDir, "LoanBorrowedIntegrationEventBorrower.cs"),
            """
            namespace Library.Lending.Contracts.Loans.Events;

            /// <summary>Hand-written borrower payload.</summary>
            public sealed record LoanBorrowedIntegrationEventBorrower(string DisplayName);
            """);

        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "borrowed", "borrowed.yaml"),
            """{"title": "Loan borrowed", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}]}""");
        var integrationEvent = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan borrowed",
              "summary": "A copy was lent.",
              "direction": "send",
              "eventType": "loan.borrowed",
              "source": "/lending/loans",
              "subject": "loans",
              "translates": "domain-event/loan.borrowed",
              "fields": [
                {
                  "name": "borrower",
                  "meaning": "The borrower details.",
                  "classification": "business",
                  "type": "object",
                  "fields": [
                    {"name": "displayName", "type": "text", "required": true}
                  ]
                },
                {
                  "name": "inspection",
                  "meaning": "The inspection details.",
                  "classification": "business",
                  "type": "object",
                  "fields": [
                    {"name": "passed", "type": "boolean", "required": true}
                  ]
                }
              ],
              "via": "entry-point/library-app",
              "compatibility": "v1"
            }
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, integrationEvent);

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "contract-events", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventBorrower.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventInspection.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("LoanBorrowedIntegrationEventBorrower.generated.cs", StringComparison.Ordinal));
        Assert.Equal("contract-events", suppressed.Kind);
        Assert.Equal("integration-event/lending.loan-borrowed", suppressed.RecordId);
        Assert.EndsWith("LoanBorrowedIntegrationEventBorrower.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "contract-events", BypassSuppression: true));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventBorrower.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written contract event suppresses its generated event file and every payload file beside it, recording one suppressed audit entry per skipped file, while a bypassed build emits all of them.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenContractEventSuppressesEventAndPayloadsWithAudit()
    {
        using var temp = ModelFixture.Prepare("small");
        var eventsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Contracts", "Loans", "Events");
        Directory.CreateDirectory(eventsDir);
        File.WriteAllText(
            Path.Combine(eventsDir, "LoanBorrowedIntegrationEvent.cs"),
            """
            using LiteBus.Messaging.Abstractions;

            namespace Library.Lending.Contracts.Loans.Events;

            /// <summary>A copy was lent.</summary>
            /// <implements>integration-event/lending.loan-borrowed</implements>
            [MessageContract("lending.loan-borrowed", 1)]
            public sealed record LoanBorrowedIntegrationEvent(string LoanId);
            """);

        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "borrowed", "borrowed.yaml"),
            """{"title": "Loan borrowed", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}]}""");
        var integrationEvent = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan borrowed",
              "summary": "A copy was lent.",
              "direction": "send",
              "eventType": "loan.borrowed",
              "source": "/lending/loans",
              "subject": "loans",
              "translates": "domain-event/loan.borrowed",
              "fields": [
                {
                  "name": "borrower",
                  "meaning": "The borrower details.",
                  "classification": "business",
                  "type": "object",
                  "fields": [
                    {"name": "displayName", "type": "text", "required": true}
                  ]
                },
                {
                  "name": "inspection",
                  "meaning": "The inspection details.",
                  "classification": "business",
                  "type": "object",
                  "fields": [
                    {"name": "passed", "type": "boolean", "required": true}
                  ]
                }
              ],
              "via": "entry-point/library-app",
              "compatibility": "v1"
            }
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, integrationEvent);

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "contract-events", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventBorrower.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventInspection.generated.cs", StringComparison.Ordinal));

        foreach (var targetFile in new[]
        {
            "LoanBorrowedIntegrationEvent.generated.cs",
            "LoanBorrowedIntegrationEventBorrower.generated.cs",
            "LoanBorrowedIntegrationEventInspection.generated.cs",
        })
        {
            var suppressed = Assert.Single(
                audit,
                entry => entry.Status == "suppressed"
                    && entry.TargetPath.EndsWith(targetFile, StringComparison.Ordinal));
            Assert.Equal("contract-events", suppressed.Kind);
            Assert.Equal("integration-event/lending.loan-borrowed", suppressed.RecordId);
            Assert.EndsWith("LoanBorrowedIntegrationEvent.cs", suppressed.SuppressorPath);
        }

        var bypassPlan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "contract-events", BypassSuppression: true));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventBorrower.generated.cs", StringComparison.Ordinal));
        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventInspection.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written projection handling one source event suppresses only that event's generated handler file with a suppressed audit entry, while a bypassed build emits it again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProjectorHandlerSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        var projectionsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "ReadModels", "LoanLedgers", "Projections");
        Directory.CreateDirectory(projectionsDir);
        File.WriteAllText(
            Path.Combine(projectionsDir, "LoanLedgerOnRecordedProjection.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using LiteBus.Events.Abstractions;
            using Library.Lending.Domain.Loans.Events;

            namespace Library.Lending.ReadModels.LoanLedgers.Projections;

            internal sealed class LoanLedgerOnRecordedProjection : IEventHandler<LoanRecordedDomainEvent>
            {
                public Task HandleAsync(LoanRecordedDomainEvent @event, CancellationToken cancellationToken) => Task.CompletedTask;
            }
            """);

        var recordedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.recorded",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-recorded.yaml"),
            """{"title": "Loan recorded", "summary": "A loan was recorded.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true}]}""");
        var notedEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.noted",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-noted.yaml"),
            """{"title": "Loan noted", "summary": "A note was added.", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "noteCount", "meaning": "Note increment.", "type": "integer", "required": true}]}""");
        var readModel = TestModel.Record(
            "read-model",
            "read-model/lending.loan-ledger",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "loan-ledger", "loan-ledger.yaml"),
            """{"title": "Loan ledger", "summary": "Tracks loan notes.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "from": "domain-event/loan.recorded#loanId", "classification": "public"}, {"name": "readerName", "meaning": "The reader name.", "type": "text", "required": true, "from": "domain-event/loan.recorded#readerName", "classification": "personal"}, {"name": "noteCount", "meaning": "Total notes.", "type": "integer", "required": true, "from": "domain-event/loan.noted#noteCount", "accumulate": "count", "classification": "public"}]}""");

        var model = TestModel.Model(TestModel.Config(temp.Path), recordedEvent, notedEvent, readModel);

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("ProjectLoanLedgerOnLoanRecordedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("ProjectLoanLedgerOnLoanNotedEventHandler.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("ProjectLoanLedgerOnLoanRecordedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Equal("read-model-projectors", suppressed.Kind);
        Assert.Equal("read-model/lending.loan-ledger", suppressed.RecordId);
        Assert.Equal("interface-impl", suppressed.Trigger);
        Assert.EndsWith("LoanLedgerOnRecordedProjection.cs", suppressed.SuppressorPath);

        var bypassAudit = new List<SyncPlan.SyncAuditEntry>();
        var bypassPlan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors", BypassSuppression: true, AuditSink: bypassAudit));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("ProjectLoanLedgerOnLoanRecordedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(
            bypassAudit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("ProjectLoanLedgerOnLoanRecordedEventHandler.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written store JSON configuration file suppresses only the generated store JSON configuration file with a suppressed audit entry, while the persistence registry still renders and a bypassed build emits the configuration again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void StoreJsonConfigurationSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        UseEfCoreBinding(temp.Path);
        var persistenceFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Infrastructure", "Persistence");
        Directory.CreateDirectory(persistenceFolder);
        File.WriteAllText(
            Path.Combine(persistenceFolder, "LendingStoreJsonConfiguration.cs"),
            "#nullable enable\n\nnamespace Library.Lending.Infrastructure.Persistence;\n\ninternal sealed class LendingStoreJsonConfiguration\n{\n}\n");
        var aggregate = TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(temp.Path, "loan.yaml"),
            """
            {"title": "Loan",
             "parts": [
               {"name": "payment-method", "choices": ["card", "bank-transfer"]},
               {"name": "shelf-label"},
               {"name": "copy-bin", "identity": true}],
             "states": [{"name": "Active", "meaning": "Out on loan."}, {"name": "Returned", "meaning": "Back on the shelf."}]}
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), aggregate);

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "persistence-registry", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LendingPersistenceRegistry.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LendingStoreJsonConfiguration.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("LendingStoreJsonConfiguration.generated.cs", StringComparison.Ordinal));
        Assert.Equal("persistence-registry", suppressed.Kind);
        Assert.Equal("aggregate/lending.loan", suppressed.RecordId);
        Assert.EndsWith("LendingStoreJsonConfiguration.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "persistence-registry", BypassSuppression: true));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("LendingStoreJsonConfiguration.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written product DbContext under the Platform folder suppresses the generated product DbContext file with a suppressed audit entry, while a bypassed build emits it again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProductDbContextSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        UseEfCoreBinding(temp.Path);
        var handWrittenFolder = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Persistence");
        Directory.CreateDirectory(handWrittenFolder);
        File.WriteAllText(
            Path.Combine(handWrittenFolder, "LibraryDbContext.cs"),
            "#nullable enable\n\nnamespace Library.Platform.Persistence;\n\npublic sealed class LibraryDbContext\n{\n}\n");
        var model = ModelBuilder.Build(TestModel.Config(temp.Path));

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LibraryDbContext.generated.cs", StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("LibraryDbContext.generated.cs", StringComparison.Ordinal));
        Assert.Equal("persistence-registry", suppressed.Kind);
        Assert.False(string.IsNullOrEmpty(suppressed.RecordId), "the DbContext audit entry names a determining record");
        Assert.Equal("file-name", suppressed.Trigger);
        Assert.EndsWith("LibraryDbContext.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true));

        Assert.Single(bypassPlan.Files, file => file.AbsolutePath.EndsWith("LibraryDbContext.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written root that owns its lifecycle without a guard body hook suppresses the generated companion with a suppressed audit entry, while a bypassed build emits the companion again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GuardsRootSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        var loansFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans");
        File.WriteAllText(
            Path.Combine(loansFolder, "Loan.cs"),
            """
            namespace Library.Lending.Domain.Loans;

            internal sealed partial class Loan
            {
                public LoanState State { get; private set; } = new LoanActiveState();
            }
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanAggregate());

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "aggregate-transition-guards", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Loan.generated.cs"), StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("Loans/Loan.generated.cs", StringComparison.Ordinal));
        Assert.Equal("aggregate-transition-guards", suppressed.Kind);
        Assert.Equal("aggregate/lending.loan", suppressed.RecordId);
        Assert.Equal("partial-companion", suppressed.Trigger);
        Assert.EndsWith("Loan.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "aggregate-transition-guards", BypassSuppression: true));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Loan.generated.cs"), StringComparison.Ordinal));
    }

    /// <summary>A hand-written value record suppresses only its own generated standalone record file with a suppressed audit entry, while the root companion still renders and a bypassed build emits the record again.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GuardsValuesRecordSuppressionIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        var valuesFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Values");
        Directory.CreateDirectory(valuesFolder);
        File.WriteAllText(
            Path.Combine(valuesFolder, "LoanPickupNoticeData.cs"),
            """
            namespace Library.Lending.Domain.Loans.Values;

            /// <summary>The hand-written pickup notice.</summary>
            internal sealed class LoanPickupNoticeData
            {
            }
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanAggregate(withPickupNotice: true));

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "aggregate-transition-guards", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Loan.generated.cs"), StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Values", "LoanPickupNoticeData.generated.cs"), StringComparison.Ordinal));
        var suppressed = Assert.Single(
            audit,
            entry => entry.Status == "suppressed"
                && entry.TargetPath.EndsWith("Loans/Values/LoanPickupNoticeData.generated.cs", StringComparison.Ordinal));
        Assert.Equal("aggregate-transition-guards", suppressed.Kind);
        Assert.Equal("aggregate/lending.loan", suppressed.RecordId);
        Assert.EndsWith("LoanPickupNoticeData.cs", suppressed.SuppressorPath);

        var bypassPlan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "aggregate-transition-guards", BypassSuppression: true));

        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Values", "LoanPickupNoticeData.generated.cs"), StringComparison.Ordinal));
    }

    /// <summary>Without an explicit refusal, a transition trigger mapping two refusal codes reports the ambiguous mapping warning and writes no guard for that transition.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AmbiguousRefusalMappingWarnsAndSkipsGuard()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = AmbiguousLoanModel(temp.Path, refusal: null);

        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "aggregate-transition-guards"));

        Assert.Contains(plan.Warnings, warning => warning.Contains("ambiguous refusal mapping", StringComparison.Ordinal));
        var companion = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Loan.generated.cs"), StringComparison.Ordinal));
        Assert.DoesNotContain("ReturnCopy", companion.Content);
        Assert.Contains("BorrowCopy(", companion.Content);
    }

    /// <summary>A transition stating its refusal as a refusal identifier resolves an ambiguous inferred mapping to that code, with no warning and a guard throwing the mapped exception.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExplicitRefusalIdentifierResolvesAmbiguousMapping()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = AmbiguousLoanModel(temp.Path, refusal: "refusal/lending.copy-not-available");

        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "aggregate-transition-guards"));

        Assert.DoesNotContain(plan.Warnings, warning => warning.Contains("ambiguous refusal mapping", StringComparison.Ordinal));
        var companion = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Loan.generated.cs"), StringComparison.Ordinal));
        Assert.Contains("ReturnCopy(", companion.Content);
        Assert.Contains("LoanCopyNotAvailableDomainException", companion.Content);
    }

    /// <summary>A transition stating its refusal as a bare refusal code resolves an ambiguous inferred mapping to that code, with no warning and a guard throwing the mapped exception.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExplicitRefusalCodeResolvesAmbiguousMapping()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = AmbiguousLoanModel(temp.Path, refusal: "lending.copy-not-available");

        var plan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "aggregate-transition-guards"));

        Assert.DoesNotContain(plan.Warnings, warning => warning.Contains("ambiguous refusal mapping", StringComparison.Ordinal));
        var companion = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("Loans", "Loan.generated.cs"), StringComparison.Ordinal));
        Assert.Contains("ReturnCopy(", companion.Content);
        Assert.Contains("LoanCopyNotAvailableDomainException", companion.Content);
    }

    /// <summary>One loan aggregate record in the lending module, with Active and Returned states and creation plus return transitions.</summary>
    /// <param name="refusal">The explicit refusal stated on the return transition, or null for none.</param>
    /// <param name="withPickupNotice">Whether the loan carries an object pickup notice data entry.</param>
    /// <param name="root">The prepared fixture root, naming the record file.</param>
    /// <returns>The loan aggregate record.</returns>
    static Record LoanAggregate(string? refusal = null, bool withPickupNotice = false, string? root = null)
    {
        var refusalField = refusal is null ? "" : $", \"refusal\": \"{refusal}\"";
        var dataField = withPickupNotice
            ? """, "data": [{"name": "pickupNotice", "type": "object", "meaning": "The pickup notice for the loan.", "fields": [{"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true}, {"name": "note", "type": "text"}]}]"""
            : "";
        var record = TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root ?? "", "loan.yaml"),
            $$"""{"title": "Loan", "states": [{"name": "Active", "meaning": "Out on loan."}, {"name": "Returned", "meaning": "Back on the shelf."}], "transitions": [{"from": "-", "to": "Active", "movedBy": "use-case/lending.borrow-copy"}, {"from": "Active", "to": "Returned", "movedBy": "use-case/lending.return-copy"{{refusalField}}}]{{dataField}}}""");

        return WithModule(record, "lending");
    }

    /// <summary>A model whose return-copy trigger maps two refusal codes through two refusal results, so only an explicit transition refusal resolves it.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="refusal">The explicit refusal stated on the return transition, or null for none.</param>
    /// <returns>The project model holding the loan, its moving use cases, and both refusal results.</returns>
    static LiteSpec.Cli.Model.ProjectModel AmbiguousLoanModel(string root, string? refusal)
    {
        var borrowCopy = TestModel.Record(
            "use-case",
            "use-case/lending.borrow-copy",
            Path.Combine(root, "borrow-copy.yaml"),
            """{"title": "Borrow copy"}""");
        var returnCopy = TestModel.Record(
            "use-case",
            "use-case/lending.return-copy",
            Path.Combine(root, "return-copy.yaml"),
            """{"title": "Return copy"}""");
        var unavailable = TestModel.Record(
            "result",
            "result/return-copy.copy-unavailable",
            Path.Combine(root, "copy-unavailable.yaml"),
            """{"title": "Copy unavailable", "outcome": "refusal", "meaning": "The copy is not available.", "refusal": "refusal/lending.copy-not-available"}""");
        var alreadyReturned = TestModel.Record(
            "result",
            "result/return-copy.copy-already-returned",
            Path.Combine(root, "copy-already-returned.yaml"),
            """{"title": "Copy already returned", "outcome": "refusal", "meaning": "The copy already came back.", "refusal": "refusal/lending.copy-already-returned"}""");

        return TestModel.Model(
            TestModel.Config(root),
            LoanAggregate(refusal: refusal, root: root),
            borrowCopy,
            returnCopy,
            unavailable,
            alreadyReturned);
    }

    /// <summary>One aggregate record with the given identifier and module folder.</summary>
    /// <param name="id">The aggregate record identifier.</param>
    /// <param name="module">The module folder name, or null outside a module folder.</param>
    /// <returns>The aggregate record.</returns>
    static Record AggregateRecord(string id, string? module) => new()
    {
        Type = RecordTypes.Aggregate,
        Id = id,
        Title = id,
        Module = module,
        Raw = JsonElement.Parse("{}"),
    };

    /// <summary>One domain event record with the given identifier, module folder, and JSON fields.</summary>
    /// <param name="id">The domain event record identifier.</param>
    /// <param name="module">The module folder name, or null outside a module folder.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The domain event record.</returns>
    static Record EventRecord(string id, string? module, string json)
    {
        var record = TestModel.Record("domain-event", id, id.Replace('/', '_') + ".yaml", json);

        return WithModule(record, module);
    }

    /// <summary>One record copied with the given module folder.</summary>
    /// <param name="record">The record to copy.</param>
    /// <param name="module">The module folder name, or null outside a module folder.</param>
    /// <returns>The copied record.</returns>
    static Record WithModule(Record record, string? module) => new()
    {
        Type = record.Type,
        Id = record.Id,
        Folder = record.Folder,
        Module = module,
        Title = record.Title,
        Derived = record.Derived,
        File = record.File,
        Line = record.Line,
        ExplanationFile = record.ExplanationFile,
        Explanation = record.Explanation,
        IsEntry = record.IsEntry,
        PageId = record.PageId,
        Raw = record.Raw,
    };

    /// <summary>Rewrites the fixture declaration onto the EF Core persistence binding under the Library product name, so the derived persistence targets carry the efcore dialect.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void UseEfCoreBinding(string root)
    {
        var projectPath = Path.Combine(root, ".litespec", "project.yaml");
        File.WriteAllText(
            projectPath,
            File.ReadAllText(projectPath)
                .Replace("name: Fixture Library", "name: Library", StringComparison.Ordinal)
                .Replace(
                    "    modules: apps/api/src/Modules/Library.Lending",
                    "    modules: apps/api/src/Modules/Library.Lending\n    persistence:\n      provider: sqlite\n      orm: efcore",
                    StringComparison.Ordinal));
    }
}
