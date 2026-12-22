using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves an integration event whose payload declares MessageId or OccurredAt renders that member once, as a constructor parameter and property.</summary>
public sealed class ContractEventsPayloadCollisionTests
{
    /// <summary>An integration event whose payload includes occurred-at renders OccurredAt as a constructor parameter and property and not as an envelope property.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventWithOccurredAtPayloadFieldRendersOccurredAtOnlyAsConstructorParameter()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            IntegrationEventWith(
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField("occurred-at", "DateTimeOffset")),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("        DateTimeOffset occurredAt)", text);
        Assert.Contains("public DateTimeOffset OccurredAt { get; init; }", text);
        Assert.DoesNotContain("public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;", text);
        Assert.Contains("public Guid MessageId { get; init; } = Guid.CreateVersion7();", text);
    }

    /// <summary>An integration event whose payload includes message-id renders MessageId as a constructor parameter and property and not as an envelope property.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventWithMessageIdPayloadFieldRendersMessageIdOnlyAsConstructorParameter()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            IntegrationEventWith(
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField("message-id", "Guid")),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("        Guid messageId)", text);
        Assert.Contains("public Guid MessageId { get; init; }", text);
        Assert.DoesNotContain("public Guid MessageId { get; init; } = Guid.CreateVersion7();", text);
        Assert.Contains("public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;", text);
    }

    /// <summary>An integration event whose payload includes neither occurred-at nor message-id emits both envelope properties.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventWithoutPayloadCollisionFieldsEmitsBothEnvelopeProperties()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            IntegrationEventWith(
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan")),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("public LoanBorrowedIntegrationEvent(LoanId loanId)", text);
        Assert.Contains("public Guid MessageId { get; init; } = Guid.CreateVersion7();", text);
        Assert.Contains("public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;", text);
    }

    /// <summary>An integration event whose nested payload field is named occurred-at keeps the envelope OccurredAt property on the event record and renders the payload field inside the standalone payload class.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventWithNestedOccurredAtFieldKeepsEnvelopeAndRendersPayloadParameter()
    {
        var contractEvent = new ContractEventsRenderer.ContractEvent(
            "integration-event/lending.loan-borrowed",
            "LoanBorrowedIntegrationEvent",
            "A copy was lent to a reader, published to other contexts.",
            [
                new DomainEventsRenderer.DomainEventField(
                    "borrower",
                    "LoanBorrowedIntegrationEvent.Borrower",
                    NestedFields:
                    [
                        new DomainEventsRenderer.DomainEventField("occurred-at", "DateTimeOffset"),
                    ],
                    NestedTypeName: "Borrower"),
            ],
            EventType: "loan.borrowed",
            Source: "/lending/loans",
            Subject: null,
            DomainEventType: null,
            DomainEventNamespace: null,
            TranslatedFields: [],
            IsIntegrationEvent: true);
        var text = ContractEventsRenderer.RenderDotnet(contractEvent, "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("public LoanBorrowedIntegrationEvent(LoanBorrowedIntegrationEventBorrower borrower)", text);
        Assert.Contains("public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;", text);
        Assert.Contains("public Guid MessageId { get; init; } = Guid.CreateVersion7();", text);

        var payload = Assert.Single(ContractEventsRenderer.PayloadFilesOf(contractEvent, "Library.Lending.Contracts.Loans.Events"));

        Assert.Equal("LoanBorrowedIntegrationEventBorrower", payload.TypeName);
        Assert.Contains("public LoanBorrowedIntegrationEventBorrower(DateTimeOffset occurredAt)", payload.Content);
        Assert.Contains("public DateTimeOffset OccurredAt { get; init; }", payload.Content);
        Assert.Contains("/// <implements>integration-event/lending.loan-borrowed#payload</implements>", payload.Content);
    }

    /// <summary>An integration event carrying the given payload fields and no translated domain event.</summary>
    /// <param name="fields">The payload fields the integration event carries.</param>
    /// <returns>The contract event to render.</returns>
    private static ContractEventsRenderer.ContractEvent IntegrationEventWith(params DomainEventsRenderer.DomainEventField[] fields) =>
        new(
            "integration-event/lending.loan-borrowed",
            "LoanBorrowedIntegrationEvent",
            "A copy was lent to a reader, published to other contexts.",
            fields,
            EventType: "loan.borrowed",
            Source: "/lending/loans",
            Subject: null,
            DomainEventType: null,
            DomainEventNamespace: null,
            TranslatedFields: [],
            IsIntegrationEvent: true);
}
