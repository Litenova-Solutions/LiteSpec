using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one public contract event record per module-event and integration-event record.</summary>
public sealed class ContractEventsSyncTests
{
    /// <summary>A module event renders as a public sealed partial record with one positional parameter per carried field.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEventRendersAsAPublicSealedPartialRecord()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "module-event/lending.loan-borrowed",
                "LoanBorrowedModuleEvent",
                "A copy was lent to a reader.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                    new DomainEventsRenderer.DomainEventField("copyId", "CopyId", "aggregate/lending.copy"),
                ],
                EventType: null,
                Source: null,
                Subject: null,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: []),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("namespace Library.Lending.Contracts.Loans.Events;", text);
        Assert.Contains("/// <implements>module-event/lending.loan-borrowed</implements>", text);
        Assert.Contains(
            "public sealed partial record LoanBorrowedModuleEvent(\n"
            + "    LoanId LoanId,\n"
            + "    CopyId CopyId);\n",
            text);
        Assert.DoesNotContain("EventType", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith(");\n", text);
    }

    /// <summary>An integration event renders its CloudEvents constants and its deterministic From factory over the translated domain event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventRendersCloudEventsConstantsAndFromFactory()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: null,
                DomainEventType: "LoanBorrowedDomainEvent",
                DomainEventNamespace: "Library.Lending.Domain.Loans.Events",
                TranslatedFields: ["loanId"]),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("public const string EventType = \"loan.borrowed\";", text);
        Assert.Contains("public const string Source = \"/lending/loans\";", text);
        Assert.Contains("public static LoanBorrowedIntegrationEvent From(LoanBorrowedDomainEvent domainEvent)", text);
        Assert.Contains("return new LoanBorrowedIntegrationEvent(domainEvent.LoanId);", text);
    }

    /// <summary>The sync plan collects one contract event file per module-event record under the module Contracts Events folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneFilePerModuleEvent()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: contract-events
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader.", "fields": ["loanId", "copyId"]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.EndsWith("LoanBorrowedModuleEvent.generated.cs", file.AbsolutePath);
        Assert.Contains("public sealed partial record LoanBorrowedModuleEvent(", file.Content);
        Assert.Contains("/// <implements>module-event/lending.loan-borrowed</implements>", file.Content);
    }
}
