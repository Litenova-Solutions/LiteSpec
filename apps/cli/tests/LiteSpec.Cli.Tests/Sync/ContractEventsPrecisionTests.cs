using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves contract events refuse duplicate wire names, render primitive money pairs on integration events, and convert translated identifier fields declared as text to identifier text in the From factory.</summary>
public sealed class ContractEventsPrecisionTests
{
    /// <summary>An integration event money field renders as a decimal amount and a string currency code pair, with no domain money type or Kernel Values using.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventExpandsMoneyFieldToDecimalAmountAndCurrencyCode()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                    new DomainEventsRenderer.DomainEventField("total", "Money"),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: null,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: [],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("        decimal totalAmount,\n        string totalCurrencyCode)", text);
        Assert.Contains("public decimal TotalAmount { get; init; }", text);
        Assert.Contains("public string TotalCurrencyCode { get; init; }", text);
        Assert.DoesNotContain("sealed record", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Money", text);
        Assert.DoesNotContain("Kernel.Values", text);
    }

    /// <summary>An optional money field of an integration event renders as nullable decimal and nullable string primitives.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventExpandsNullableMoneyFieldToNullablePrimitives()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("total", "Money?"),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: null,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: [],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("        decimal? totalAmount,\n        string? totalCurrencyCode)", text);
        Assert.Contains("public decimal? TotalAmount { get; init; }", text);
        Assert.Contains("public string? TotalCurrencyCode { get; init; }", text);
        Assert.DoesNotContain("Money", text);
    }

    /// <summary>A module event keeps its money field as the domain type, because module events stay inside the bounded context.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEventKeepsMoneyFieldUnchanged()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "module-event/lending.loan-borrowed",
                "LoanBorrowedModuleEvent",
                "A copy was lent to a reader.",
                [
                    new DomainEventsRenderer.DomainEventField("total", "Money"),
                ],
                EventType: null,
                Source: null,
                Subject: null,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: []),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("using Library.Kernel.Values;", text);
        Assert.Contains("public LoanBorrowedModuleEvent(Money total)", text);
        Assert.Contains("public Money Total { get; init; }", text);
    }

    /// <summary>The From factory of an integration event reads a translated money field as its amount and currency pair.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventFromFactoryReadsMoneyAmountAndCurrency()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                    new DomainEventsRenderer.DomainEventField("total", "Money"),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: null,
                DomainEventType: "LoanBorrowedDomainEvent",
                DomainEventNamespace: "Library.Lending.Domain.Loans.Events",
                TranslatedFields: ["loanId", "total"],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("            domainEvent.LoanId,\n            domainEvent.Total.Amount,\n            domainEvent.Total.Currency);", text);
        Assert.DoesNotContain("domainEvent.Total,", text);
        Assert.DoesNotContain("domainEvent.Total)", text);
    }

    /// <summary>The From factory of an integration event reads a translated optional money field through conditional access.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventNullableMoneyFromFactoryUsesConditionalAccess()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("total", "Money?"),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: null,
                DomainEventType: "LoanBorrowedDomainEvent",
                DomainEventNamespace: "Library.Lending.Domain.Loans.Events",
                TranslatedFields: ["total"],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("            domainEvent.Total?.Amount,\n            domainEvent.Total?.Currency);", text);
    }

    /// <summary>A money field inside a nested object of an integration event renders as primitives inside the standalone payload class, and the event class names that payload type unqualified.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventNestedMoneyFieldExpandsInsideNestedRecord()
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
                        new DomainEventsRenderer.DomainEventField("displayName", "string"),
                        new DomainEventsRenderer.DomainEventField("total", "Money"),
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
        Assert.DoesNotContain("Money", text);
        Assert.DoesNotContain("record Borrower", text);

        var payload = Assert.Single(ContractEventsRenderer.PayloadFilesOf(contractEvent, "Library.Lending.Contracts.Loans.Events"));

        Assert.Equal("LoanBorrowedIntegrationEventBorrower", payload.TypeName);
        Assert.Contains("/// <summary>One borrower entry carried by LoanBorrowedIntegrationEvent.</summary>", payload.Content);
        Assert.Contains("/// <implements>integration-event/lending.loan-borrowed#payload</implements>", payload.Content);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEventBorrower\n{", payload.Content);
        Assert.Contains("        string displayName,\n        decimal totalAmount,\n        string totalCurrencyCode)", payload.Content);
        Assert.Contains("public decimal TotalAmount { get; init; }", payload.Content);
        Assert.Contains("public string TotalCurrencyCode { get; init; }", payload.Content);
        Assert.DoesNotContain("sealed record", payload.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("Money", payload.Content);
    }

    /// <summary>An integration field holding money inside a composite type is refused instead of rendering the domain type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventListOfMoneyIsRefused()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("totals", "IReadOnlyList<Money>"),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: null,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: [],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events"));

        Assert.Contains("totals", exception.Message);
        Assert.Contains("primitive decimal amount and string currency code fields", exception.Message);
    }

    /// <summary>Claiming a wire name twice for the same record deduplicates, claiming it for a second record refuses, and the module suffix wire name stays distinct.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RegisterWireNameRefusesCollisionAndDeduplicatesSameRecord()
    {
        var emitted = new Dictionary<string, string>();

        Assert.True(ContractEventsRenderer.RegisterWireName(emitted, "lending.loan-borrowed", "integration-event/lending.loan-borrowed"));
        Assert.False(ContractEventsRenderer.RegisterWireName(emitted, "lending.loan-borrowed", "integration-event/lending.loan-borrowed"));
        Assert.True(ContractEventsRenderer.RegisterWireName(emitted, "lending.loan-borrowed.module", "module-event/lending.loan-borrowed"));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            ContractEventsRenderer.RegisterWireName(emitted, "lending.loan-borrowed", "integration-event/loan-borrowed"));

        Assert.Contains("lending.loan-borrowed", exception.Message);
        Assert.Contains("integration-event/lending.loan-borrowed", exception.Message);
        Assert.Contains("integration-event/loan-borrowed", exception.Message);
    }

    /// <summary>The sync plan refuses two integration records that claim the same wire name and emits no contract event file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanRefusesDuplicateWireNamesAcrossRecords()
    {
        using var temp = ModelFixture.Prepare("small");
        var homed = TestModel.Record(
            "integration-event",
            "integration-event/loan-borrowed.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader, published to other contexts.", "direction": "send", "eventType": "loan.borrowed", "source": "/lending/loans", "subject": "loans", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "business", "type": "id", "identifies": "aggregate/lending.loan"}], "via": "entry-point/library-app", "compatibility": "v1"}""");
        var unhomed = TestModel.Record(
            "integration-event",
            "integration-event/loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader, published to other contexts.", "direction": "send", "eventType": "loan.borrowed", "source": "/lending/loans", "subject": "loans", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "business", "type": "id", "identifies": "aggregate/lending.loan"}], "via": "entry-point/library-app", "compatibility": "v1"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), homed, unhomed);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Files);
        var error = Assert.Single(plan.Errors);
        Assert.Contains("loan-borrowed.loan-borrowed", error);
        Assert.Contains("integration-event/loan-borrowed", error);
        Assert.Contains("integration-event/loan-borrowed.loan-borrowed", error);
    }

    /// <summary>The sync plan emits one file when the same record is collected twice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanDeduplicatesSameRecordEmittedTwice()
    {
        using var temp = ModelFixture.Prepare("small");
        var first = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader.", "fields": ["loanId"]}""");
        var second = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader.", "fields": ["loanId"]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), first, second);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        Assert.Single(plan.Files);
    }

    /// <summary>A module event and an integration event with the same name keep distinct wire names and both render.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanRendersModuleAndIntegrationEventsWithSameName()
    {
        using var temp = ModelFixture.Prepare("small");
        var moduleEvent = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader.", "fields": ["loanId"]}""");
        var integrationEvent = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader, published to other contexts.", "direction": "send", "eventType": "loan.borrowed", "source": "/lending/loans", "subject": "loans", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "business", "type": "id", "identifies": "aggregate/lending.loan"}], "via": "entry-point/library-app", "compatibility": "v1"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), moduleEvent, integrationEvent);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        Assert.Equal(2, plan.Files.Count);
        Assert.Contains(plan.Files, file => file.Content.Contains("[MessageContract(\"lending.loan-borrowed.module\", 1)]", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.Content.Contains("[MessageContract(\"lending.loan-borrowed\", 1)]", StringComparison.Ordinal));
    }

    /// <summary>A hand-written contract event claiming the same <c>[MessageContract]</c> wire name under a different type name suppresses the generated sibling so LiteBus never sees a duplicate contract registration at startup.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenContractEventWithSameWireNameSuppressesGeneratedSibling()
    {
        using var temp = ModelFixture.Prepare("small");
        var handDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Contracts", "Loans", "Events");
        Directory.CreateDirectory(handDir);
        File.WriteAllText(
            Path.Combine(handDir, "CustomLoanBorrowedModuleEvent.cs"),
            """
            using LiteBus.Messaging.Abstractions;

            namespace Library.Lending.Contracts.Loans.Events;

            /// <summary>Custom hand-written module event.</summary>
            /// <implements>module-event/lending.loan-borrowed</implements>
            [MessageContract("lending.loan-borrowed.module", 1)]
            public sealed record CustomLoanBorrowedModuleEvent(System.Guid LoanId);
            """);

        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "borrowed", "borrowed.yaml"),
            """{"title": "Loan borrowed", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}]}""");
        var moduleEvent = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader.", "translates": "domain-event/loan.borrowed", "fields": ["loanId"]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, moduleEvent);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Files);
    }

    /// <summary>The sync plan renders an integration record money field as primitive decimal and currency code fields.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanIntegrationEventMapsMoneyFieldToPrimitives()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader, published to other contexts.", "direction": "send", "eventType": "loan.borrowed", "source": "/lending/loans", "subject": "loans", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "business", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "total", "meaning": "The total charged.", "classification": "business", "type": "money", "required": true}], "via": "entry-point/library-app", "compatibility": "v1"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("        decimal totalAmount,\n        string totalCurrencyCode)", file.Content);
        Assert.Contains("public decimal TotalAmount { get; init; }", file.Content);
        Assert.DoesNotContain("Money", file.Content);
        Assert.DoesNotContain("Kernel.Values", file.Content);
    }

    /// <summary>The From factory of an integration event reads a text field translated from a typed identifier domain field through its value text.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventFromFactoryConvertsTypedIdentifierFieldDeclaredAsText()
    {
        var text = RenderTextTranslation("string", "LoanId");

        Assert.Contains("public LoanBorrowedIntegrationEvent(string loanId)", text);
        Assert.Contains("return new LoanBorrowedIntegrationEvent(domainEvent.LoanId.Value.ToString());", text);
        Assert.DoesNotContain("domainEvent.LoanId,", text);
        Assert.DoesNotContain("domainEvent.LoanId)", text);
    }

    /// <summary>The From factory of an integration event reads a text field translated from a plain identifier domain field through its text conversion.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventFromFactoryConvertsGuidFieldDeclaredAsText()
    {
        var text = RenderTextTranslation("string", "Guid");

        Assert.Contains("return new LoanBorrowedIntegrationEvent(domainEvent.LoanId.ToString());", text);
        Assert.DoesNotContain(".Value.ToString()", text);
        Assert.DoesNotContain("domainEvent.LoanId,", text);
    }

    /// <summary>The From factory of an integration event reads a nullable text field translated from a nullable plain identifier domain field through conditional access.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventNullableGuidFromFactoryUsesConditionalAccess()
    {
        var text = RenderTextTranslation("string?", "Guid?");

        Assert.Contains("return new LoanBorrowedIntegrationEvent(domainEvent.LoanId?.ToString());", text);
        Assert.DoesNotContain("domainEvent.LoanId.ToString()", text);
    }

    /// <summary>The From factory of an integration event reads a nullable text field translated from a nullable typed identifier domain field through conditional access to its value text.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventNullableTypedIdentifierFromFactoryUsesConditionalAccess()
    {
        var text = RenderTextTranslation("string?", "LoanId?");

        Assert.Contains("return new LoanBorrowedIntegrationEvent(domainEvent.LoanId?.Value.ToString());", text);
    }

    /// <summary>The From factory of an integration event copies a text field translated from a text domain field plainly, with no text conversion.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventFromFactoryCopiesTextFieldTranslatedFromTextPlainly()
    {
        var text = RenderTextTranslation("string", "string");

        Assert.Contains("return new LoanBorrowedIntegrationEvent(domainEvent.LoanId);", text);
        Assert.DoesNotContain("domainEvent.LoanId.ToString()", text);
        Assert.DoesNotContain("domainEvent.LoanId.Value", text);
    }

    /// <summary>The From factory of an integration event without stated domain fields reads an identifier-named text field through its text conversion.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventFromFactoryConvertsIdentifierNamedTextFieldWithoutDomainFields()
    {
        var text = RenderTextTranslation("string", null);

        Assert.Contains("return new LoanBorrowedIntegrationEvent(domainEvent.LoanId.ToString());", text);
    }

    /// <summary>The sync plan From factory of an integration event converts translated identifier fields declared as text to identifier text, for a typed identifier source and a plain identifier source, and copies a text field plainly.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanIntegrationEventFromFactoryConvertsIdentifierFieldsDeclaredAsText()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "meaning": "A copy was lent to a reader.", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "ownerId", "type": "id", "identifies": "actor/owner"}, {"name": "note", "type": "text"}]}""");
        var integrationEvent = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader, published to other contexts.", "direction": "send", "eventType": "loan.borrowed", "source": "/lending/loans", "subject": "loans", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "business", "type": "text"}, {"name": "ownerId", "meaning": "The owner.", "classification": "business", "type": "text"}, {"name": "note", "meaning": "The note.", "classification": "business", "type": "text"}], "via": "entry-point/library-app", "compatibility": "v1", "translates": "domain-event/loan.loan-borrowed"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, integrationEvent);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("        string loanId,\n        string ownerId,\n        string note)", file.Content);
        Assert.Contains("            domainEvent.LoanId.Value.ToString(),\n            domainEvent.OwnerId.ToString(),\n            domainEvent.Note);", file.Content);
        Assert.DoesNotContain("domainEvent.LoanId,", file.Content);
        Assert.DoesNotContain("domainEvent.OwnerId,", file.Content);
    }

    /// <summary>One rendered integration contract event carrying one loanId field of the given contract type translated from one domain field of the given type, or from no stated domain field when the source type is null.</summary>
    /// <param name="targetType">The contract field type as written.</param>
    /// <param name="sourceType">The translated domain field type as written, or null for none stated.</param>
    /// <returns>The rendered contract event file text.</returns>
    private static string RenderTextTranslation(string targetType, string? sourceType) =>
        ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", targetType),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: null,
                DomainEventType: "LoanBorrowedDomainEvent",
                DomainEventNamespace: "Library.Lending.Domain.Loans.Events",
                TranslatedFields: ["loanId"],
                IsIntegrationEvent: true,
                TranslatedDomainFields: sourceType is null
                    ? null
                    : new DomainEventsRenderer.DomainEventField[] { new("loanId", sourceType) }),
            "Library.Lending.Contracts.Loans.Events");
}
