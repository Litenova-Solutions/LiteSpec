using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one public sealed contract event class per module-event and integration-event record.</summary>
public sealed class ContractEventsSyncTests
{
    /// <summary>A module event renders as a public sealed class with an explicit constructor and one documented property per carried field.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ModuleEventRendersAsAPublicSealedClass()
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
        Assert.Contains("using LiteBus.Events.Abstractions;", text);
        Assert.Contains("using LiteBus.Messaging.Abstractions;", text);
        Assert.Contains("namespace Library.Lending.Contracts.Loans.Events;", text);
        Assert.Contains("/// <implements>module-event/lending.loan-borrowed</implements>", text);
        Assert.Contains("[MessageContract(\"lending.loan-borrowed.module\", 1)]", text);
        Assert.DoesNotContain("sealed record", text, StringComparison.Ordinal);
        Assert.Contains("public sealed class LoanBorrowedModuleEvent : IEvent\n{", text);
        Assert.Contains(
            "    public LoanBorrowedModuleEvent(\n"
            + "        LoanId loanId,\n"
            + "        CopyId copyId)\n"
            + "    {\n"
            + "        LoanId = loanId;\n"
            + "        CopyId = copyId;\n"
            + "    }",
            text);
        Assert.Contains("/// <param name=\"loanId\">The loan id.</param>", text);
        Assert.Contains("/// <summary>The loan id.</summary>\n    public LoanId LoanId { get; init; }", text);
        Assert.Contains("public CopyId CopyId { get; init; }", text);
        Assert.Contains("public const string SchemaFingerprint = \"", text);
        Assert.Equal(64, FingerprintOf(text).Length);
        Assert.DoesNotContain("IIntegrationEvent", text);
        Assert.DoesNotContain("MessageId", text);
        Assert.DoesNotContain("EventType", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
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
                TranslatedFields: ["loanId"],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("[MessageContract(\"lending.loan-borrowed\", 1)]", text);
        Assert.DoesNotContain("lending.loan-borrowed.module", text);
        Assert.Contains("using Library.Kernel.Messaging;", text);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEvent : IEvent, IIntegrationEvent\n{", text);
        Assert.Contains("public LoanBorrowedIntegrationEvent(LoanId loanId)", text);
        Assert.Contains("public LoanId LoanId { get; init; }", text);
        Assert.DoesNotContain("sealed record", text, StringComparison.Ordinal);
        Assert.Contains("public const string EventType = \"loan.borrowed\";", text);
        Assert.Contains("public const string Source = \"/lending/loans\";", text);
        Assert.Contains("public const string SchemaFingerprint = \"", text);
        Assert.Contains("public Guid MessageId { get; init; } = Guid.CreateVersion7();", text);
        Assert.Contains("public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;", text);
        Assert.Contains("public string PublishedName => EventType;", text);
        Assert.Contains("internal static LoanBorrowedIntegrationEvent From(LoanBorrowedDomainEvent domainEvent)", text);
        Assert.Contains("return new LoanBorrowedIntegrationEvent(domainEvent.LoanId);", text);
    }

    /// <summary>An integration event payload field named source renders the CloudEvents source constant as EventSource beside the Source property, with no duplicate Source constant, while an event without a colliding field keeps the Source constant.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventWithSourcePayloadFieldRendersEventSourceConstant()
    {
        var colliding = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("source", "string"),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: null,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: [],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("public LoanBorrowedIntegrationEvent(string source)", colliding);
        Assert.Contains("public string Source { get; init; }", colliding);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEvent : IEvent, IIntegrationEvent", colliding);
        Assert.Contains("public const string EventType = \"loan.borrowed\";", colliding);
        Assert.Contains("public const string EventSource = \"/lending/loans\";", colliding);
        Assert.DoesNotContain("public const string Source =", colliding);

        var nonColliding = ContractEventsRenderer.RenderDotnet(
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
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: [],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("public const string Source = \"/lending/loans\";", nonColliding);
        Assert.DoesNotContain("EventSource", nonColliding);
    }

    /// <summary>The schema fingerprint is stable for one contract event and changes when a carried field changes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SchemaFingerprintIsStableAndChangesWithFields()
    {
        ContractEventsRenderer.ContractEvent EventWith(params DomainEventsRenderer.DomainEventField[] fields) =>
            new(
                "module-event/lending.loan-borrowed",
                "LoanBorrowedModuleEvent",
                "A copy was lent to a reader.",
                fields,
                EventType: null,
                Source: null,
                Subject: null,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: []);

        var first = ContractEventsRenderer.RenderDotnet(
            EventWith(new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan")),
            "Library.Lending.Contracts.Loans.Events");
        var again = ContractEventsRenderer.RenderDotnet(
            EventWith(new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan")),
            "Library.Lending.Contracts.Loans.Events");
        var changed = ContractEventsRenderer.RenderDotnet(
            EventWith(
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField("note", "string?")),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Equal(first, again);
        Assert.Equal(FingerprintOf(first), FingerprintOf(again));
        Assert.NotEqual(FingerprintOf(first), FingerprintOf(changed));
    }

    /// <summary>The sync plan collects one contract event file per module-event record under the module Contracts Events folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneFilePerModuleEvent()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader.", "fields": ["loanId", "copyId"]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        var file = Assert.Single(plan.Files);
        Assert.EndsWith("LoanBorrowedModuleEvent.generated.cs", file.AbsolutePath);
        Assert.Contains("public sealed class LoanBorrowedModuleEvent : IEvent\n{", file.Content);
        Assert.Contains("public string LoanId { get; init; }", file.Content);
        Assert.DoesNotContain("sealed record", file.Content, StringComparison.Ordinal);
        Assert.Contains("[MessageContract(\"lending.loan-borrowed.module\", 1)]", file.Content);
        Assert.Contains("public LoanBorrowedModuleEvent(\n        string loanId,\n        string copyId)", file.Content);
        Assert.Contains("/// <implements>module-event/lending.loan-borrowed</implements>", file.Content);
    }

    /// <summary>A module event whose fields are typed entries renders their declared types, with an optional field nullable.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanRendersTypedModuleEventFieldsWithNullableOptional()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader.", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "note", "type": "text", "required": false}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("        LoanId loanId,\n        string? note)", file.Content);
        Assert.Contains("public LoanId LoanId { get; init; }", file.Content);
        Assert.Contains("public string? Note { get; init; }", file.Content);
        Assert.DoesNotContain("string LoanId", file.Content);
    }

    /// <summary>An integration event record renders its CloudEvents contract, its envelope members, and a nullable marker on its optional field.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanRendersIntegrationEventWithEnvelopeAndNullableOptionalField()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader, published to other contexts.", "direction": "send", "eventType": "loan.borrowed", "source": "/lending/loans", "subject": "loans", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "business", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "note", "meaning": "The note.", "classification": "business", "type": "text", "required": false}], "via": "entry-point/library-app", "compatibility": "v1"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", file.AbsolutePath);
        Assert.Contains("[MessageContract(\"lending.loan-borrowed\", 1)]", file.Content);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEvent : IEvent, IIntegrationEvent\n{", file.Content);
        Assert.Contains("        string? note)", file.Content);
        Assert.Contains("public string? Note { get; init; }", file.Content);
        Assert.Contains("public string PublishedName => EventType;", file.Content);
        Assert.Contains("public const string SchemaFingerprint = \"", file.Content);
    }

    /// <summary>Contract events import typed identifiers from their Domain Identifiers folders.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanUsesDomainTypedIdUsings()
    {
        using var temp = ModelFixture.Prepare("small");
        var moduleEvent = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent to a reader.", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}, {"name": "expenseId", "type": "id", "identifies": "aggregate/spending.expense"}]}""");
        var integrationEvent = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-settled",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-settled", "loan-settled.yaml"),
            """{"title": "Loan settled", "summary": "A loan settled.", "direction": "send", "eventType": "loan.settled", "source": "/lending/loans", "subject": "loans", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "business", "type": "id", "identifies": "aggregate/lending.loan"}], "via": "entry-point/library-app", "compatibility": "v1"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), moduleEvent, integrationEvent);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var renderedModuleEvent = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedModuleEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Domain.Loans.Identifiers;", renderedModuleEvent.Content);
        Assert.Contains("using Library.Spending.Domain.Expenses.Identifiers;", renderedModuleEvent.Content);
        Assert.DoesNotContain("Contracts.Loans.Identifiers", renderedModuleEvent.Content);
        Assert.DoesNotContain("Contracts.Expenses.Identifiers", renderedModuleEvent.Content);

        var renderedIntegrationEvent = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanSettledIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Domain.Loans.Identifiers;", renderedIntegrationEvent.Content);
        Assert.DoesNotContain("Contracts.Loans.Identifiers", renderedIntegrationEvent.Content);
    }

    /// <summary>Optional leaf fields inside nested object and list-row records render with nullable markers in their standalone payload records on both integration and module events, and the event records name the payload types unqualified.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanRendersNestedOptionalFieldsWithNullableMarker()
    {
        using var temp = ModelFixture.Prepare("small");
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
              "fields": [
                {
                  "name": "borrower",
                  "meaning": "The borrower details.",
                  "classification": "business",
                  "type": "object",
                  "fields": [
                    {"name": "displayName", "type": "text", "required": true},
                    {"name": "nickname", "type": "text", "required": false}
                  ]
                },
                {
                  "name": "lines",
                  "meaning": "The loan lines.",
                  "classification": "business",
                  "type": "list",
                  "items": {
                    "fields": [
                      {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true},
                      {"name": "note", "type": "text", "required": false},
                      {
                        "name": "condition",
                        "type": "object",
                        "fields": [
                          {"name": "grade", "type": "text", "required": true},
                          {"name": "comment", "type": "text", "required": false}
                        ]
                      }
                    ]
                  }
                }
              ],
              "via": "entry-point/library-app",
              "compatibility": "v1"
            }
            """);
        var moduleEvent = TestModel.Record(
            "module-event",
            "module-event/lending.loan-returned",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-returned", "loan-returned.yaml"),
            """
            {
              "title": "Loan returned",
              "summary": "A copy was returned.",
              "fields": [
                {
                  "name": "inspection",
                  "type": "object",
                  "fields": [
                    {"name": "passed", "type": "boolean", "required": true},
                    {"name": "remarks", "type": "text", "required": false}
                  ]
                }
              ]
            }
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), integrationEvent, moduleEvent);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        Assert.Equal(6, plan.Files.Count);

        var renderedIntegration = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains("        LoanBorrowedIntegrationEventBorrower borrower,\n", renderedIntegration.Content);
        Assert.Contains("        IReadOnlyList<LoanBorrowedIntegrationEventLineRow> lines)", renderedIntegration.Content);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEvent : IEvent, IIntegrationEvent", renderedIntegration.Content);
        Assert.Contains("public LoanBorrowedIntegrationEventBorrower Borrower { get; init; }", renderedIntegration.Content);
        Assert.Contains("public IReadOnlyList<LoanBorrowedIntegrationEventLineRow> Lines { get; init; }", renderedIntegration.Content);
        Assert.DoesNotContain("sealed record", renderedIntegration.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("record Borrower", renderedIntegration.Content);
        Assert.DoesNotContain("LoanBorrowedIntegrationEvent.Borrower", renderedIntegration.Content);
        Assert.DoesNotContain("LoanBorrowedIntegrationEvent.LineRow", renderedIntegration.Content);

        var borrower = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventBorrower.generated.cs", StringComparison.Ordinal));
        Assert.Contains("/// <summary>The borrower details.</summary>", borrower.Content);
        Assert.Contains("/// <implements>integration-event/lending.loan-borrowed#payload</implements>", borrower.Content);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEventBorrower\n{", borrower.Content);
        Assert.Contains("        string displayName,\n        string? nickname)", borrower.Content);
        Assert.Contains("public string DisplayName { get; init; }", borrower.Content);
        Assert.Contains("public string? Nickname { get; init; }", borrower.Content);
        Assert.DoesNotContain("sealed record", borrower.Content, StringComparison.Ordinal);

        var lineRow = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventLineRow.generated.cs", StringComparison.Ordinal));
        Assert.Contains("/// <summary>The loan lines.</summary>", lineRow.Content);
        Assert.Contains("/// <implements>integration-event/lending.loan-borrowed#payload</implements>", lineRow.Content);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEventLineRow\n{", lineRow.Content);
        Assert.Contains("        CopyId copyId,\n        string? note,\n        LoanBorrowedIntegrationEventLineRowCondition condition)", lineRow.Content);
        Assert.Contains("public CopyId CopyId { get; init; }", lineRow.Content);
        Assert.Contains("public LoanBorrowedIntegrationEventLineRowCondition Condition { get; init; }", lineRow.Content);

        var condition = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventLineRowCondition.generated.cs", StringComparison.Ordinal));
        Assert.Contains("/// <summary>One condition entry carried by LoanBorrowedIntegrationEvent.</summary>", condition.Content);
        Assert.Contains("/// <implements>integration-event/lending.loan-borrowed#payload</implements>", condition.Content);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEventLineRowCondition\n{", condition.Content);
        Assert.Contains("        string grade,\n        string? comment)", condition.Content);
        Assert.Contains("public string Grade { get; init; }", condition.Content);
        Assert.Contains("public string? Comment { get; init; }", condition.Content);

        var renderedModule = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanReturnedModuleEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains("public LoanReturnedModuleEvent(LoanReturnedModuleEventInspection inspection)", renderedModule.Content);
        Assert.Contains("public sealed class LoanReturnedModuleEvent : IEvent", renderedModule.Content);
        Assert.Contains("public LoanReturnedModuleEventInspection Inspection { get; init; }", renderedModule.Content);
        Assert.DoesNotContain("record Inspection", renderedModule.Content);

        var inspection = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanReturnedModuleEventInspection.generated.cs", StringComparison.Ordinal));
        Assert.Contains("/// <summary>One inspection entry carried by LoanReturnedModuleEvent.</summary>", inspection.Content);
        Assert.Contains("/// <implements>module-event/lending.loan-returned#payload</implements>", inspection.Content);
        Assert.Contains("public sealed class LoanReturnedModuleEventInspection\n{", inspection.Content);
        Assert.Contains("        bool passed,\n        string? remarks)", inspection.Content);
        Assert.Contains("public bool Passed { get; init; }", inspection.Content);
        Assert.Contains("public string? Remarks { get; init; }", inspection.Content);
        Assert.DoesNotContain("<summary>LoanReturnedModuleEventInspection.</summary>", inspection.Content);
    }

    /// <summary>A hand-written payload record file beside the event suppresses only that payload file, while the event record and its other payload records still render.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanSuppressesPayloadFileWithHandWrittenRecord()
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

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var rendered = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains("        LoanBorrowedIntegrationEventBorrower borrower,\n", rendered.Content);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventBorrower.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEventInspection.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>The schema fingerprint changes whenever EventType, Source, Subject, or any nested record field changes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SchemaFingerprintChangesWithEventTypeSourceSubjectAndNestedFields()
    {
        ContractEventsRenderer.ContractEvent EventWith(
            string eventType = "loan.borrowed",
            string source = "/lending/loans",
            string subject = "loans",
            DomainEventsRenderer.DomainEventField[]? nestedFields = null) =>
            new(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent.",
                [
                    new DomainEventsRenderer.DomainEventField(
                        "borrower",
                        "LoanBorrowedIntegrationEvent.Borrower",
                        NestedFields: nestedFields ??
                        [
                            new DomainEventsRenderer.DomainEventField("displayName", "string"),
                            new DomainEventsRenderer.DomainEventField("nickname", "string?"),
                        ],
                        NestedTypeName: "Borrower"),
                ],
                EventType: eventType,
                Source: source,
                Subject: subject,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: [],
                IsIntegrationEvent: true);

        var baseline = FingerprintOf(ContractEventsRenderer.RenderDotnet(EventWith(), "Library.Lending.Contracts.Loans.Events"));
        var changedEventType = FingerprintOf(ContractEventsRenderer.RenderDotnet(EventWith(eventType: "loan.issued"), "Library.Lending.Contracts.Loans.Events"));
        var changedSource = FingerprintOf(ContractEventsRenderer.RenderDotnet(EventWith(source: "/lending/checkouts"), "Library.Lending.Contracts.Loans.Events"));
        var changedSubject = FingerprintOf(ContractEventsRenderer.RenderDotnet(EventWith(subject: "checkouts"), "Library.Lending.Contracts.Loans.Events"));
        var changedNestedType = FingerprintOf(ContractEventsRenderer.RenderDotnet(
            EventWith(nestedFields:
            [
                new DomainEventsRenderer.DomainEventField("displayName", "string"),
                new DomainEventsRenderer.DomainEventField("nickname", "string"),
            ]),
            "Library.Lending.Contracts.Loans.Events"));
        var changedNestedName = FingerprintOf(ContractEventsRenderer.RenderDotnet(
            EventWith(nestedFields:
            [
                new DomainEventsRenderer.DomainEventField("displayName", "string"),
                new DomainEventsRenderer.DomainEventField("handle", "string?"),
            ]),
            "Library.Lending.Contracts.Loans.Events"));

        Assert.Equal(64, baseline.Length);
        Assert.NotEqual(baseline, changedEventType);
        Assert.NotEqual(baseline, changedSource);
        Assert.NotEqual(baseline, changedSubject);
        Assert.NotEqual(baseline, changedNestedType);
        Assert.NotEqual(baseline, changedNestedName);
    }

    /// <summary>The contract event type name joins its two segments with the seam stated once, for a module event and an integration event alike, and a record name segment alone keeps its words.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TypeNameOfDeduplicatesSeamsForModuleAndIntegrationEvents()
    {
        Assert.Equal("LoanBorrowedModuleEvent", ContractEventsRenderer.TypeNameOf("loan", "loan-borrowed", isIntegrationEvent: false));
        Assert.Equal("LoanBorrowedIntegrationEvent", ContractEventsRenderer.TypeNameOf("loan", "loan-borrowed", isIntegrationEvent: true));
        Assert.Equal("BankStatementImportedModuleEvent", ContractEventsRenderer.TypeNameOf("bank-statement", "statement-imported", isIntegrationEvent: false));
        Assert.Equal("FinancialYearClosedIntegrationEvent", ContractEventsRenderer.TypeNameOf("financial-year", "year-closed", isIntegrationEvent: true));
        Assert.Equal("LoanBorrowedIntegrationEvent", ContractEventsRenderer.TypeNameOf("loan-borrowed", null, isIntegrationEvent: true));
        Assert.DoesNotContain("LoanLoanBorrowed", ContractEventsRenderer.TypeNameOf("loan", "loan-borrowed", isIntegrationEvent: false), StringComparison.Ordinal);
    }

    /// <summary>An integration event translating a domain event takes the seam deduped type name of the translated aggregate and event, as a module event does.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanIntegrationEventTranslatingDomainEventUsesSeamDedupedTypeName()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "meaning": "A copy was lent.", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan"}]}""");
        var integrationEvent = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-lent",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-lent", "loan-lent.yaml"),
            """{"title": "Loan lent", "summary": "A copy was lent, published to other contexts.", "direction": "send", "eventType": "loan.borrowed", "source": "/lending/loans", "subject": "loans", "translates": "domain-event/loan.loan-borrowed", "fields": [{"name": "loanId", "meaning": "The loan.", "classification": "business", "type": "id", "identifies": "aggregate/lending.loan"}], "via": "entry-point/library-app", "compatibility": "v1"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, integrationEvent);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", file.AbsolutePath);
        Assert.Contains("public sealed class LoanBorrowedIntegrationEvent : IEvent, IIntegrationEvent", file.Content);
        Assert.DoesNotContain("LoanLoanBorrowed", file.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("LoanLentIntegrationEvent", file.Content, StringComparison.Ordinal);
    }

    /// <summary>A contract event whose record states no summary renders a composed summary sentence, never its bare record identifier.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ContractEventWithNoSummaryRendersComposedSummary()
    {
        var text = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "module-event/lending.loan-borrowed",
                "LoanBorrowedModuleEvent",
                "",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                ],
                EventType: null,
                Source: null,
                Subject: null,
                DomainEventType: null,
                DomainEventNamespace: null,
                TranslatedFields: []),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("/// <summary>The loan borrowed module event.</summary>", text);
        Assert.DoesNotContain("<summary>module-event/lending.loan-borrowed</summary>", text);
        Assert.DoesNotContain("<summary>LoanBorrowedModuleEvent.</summary>", text);
    }

    /// <summary>A payload class whose carrying field states no meaning renders a composed summary sentence and its payload mark, never its bare type name.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PayloadWithNoMeaningRendersComposedSummaryAndPayloadMark()
    {
        var contractEvent = new ContractEventsRenderer.ContractEvent(
            "module-event/lending.loan-borrowed",
            "LoanBorrowedModuleEvent",
            "A copy was lent to a reader.",
            [
                new DomainEventsRenderer.DomainEventField(
                    "borrower",
                    "LoanBorrowedModuleEvent.Borrower",
                    NestedFields:
                    [
                        new DomainEventsRenderer.DomainEventField("displayName", "string"),
                    ],
                    NestedTypeName: "Borrower"),
            ],
            EventType: null,
            Source: null,
            Subject: null,
            DomainEventType: null,
            DomainEventNamespace: null,
            TranslatedFields: []);
        var payload = Assert.Single(ContractEventsRenderer.PayloadFilesOf(contractEvent, "Library.Lending.Contracts.Loans.Events"));

        Assert.Equal("LoanBorrowedModuleEventBorrower", payload.TypeName);
        Assert.Contains("/// <summary>One borrower entry carried by LoanBorrowedModuleEvent.</summary>", payload.Content);
        Assert.Contains("/// <implements>module-event/lending.loan-borrowed#payload</implements>", payload.Content);
        Assert.Contains("public sealed class LoanBorrowedModuleEventBorrower\n{", payload.Content);
        Assert.DoesNotContain("<summary>LoanBorrowedModuleEventBorrower.</summary>", payload.Content);
        Assert.DoesNotContain("sealed record", payload.Content, StringComparison.Ordinal);
    }

    /// <summary>The schema fingerprint constant value written in one rendered contract event.</summary>
    /// <param name="text">The rendered file text.</param>
    /// <returns>The fingerprint hex text.</returns>
    private static string FingerprintOf(string text)
    {
        const string marker = "SchemaFingerprint = \"";
        var start = text.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var end = text.IndexOf('"', start);

        return text[start..end];
    }

    /// <summary>An integration event discovers IIntegrationEvent's declared namespace from Kernel instead of hardcoding Kernel.Messaging.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void IntegrationEventResolvesIIntegrationEventNamespaceFromKernel()
    {
        using var temp = ModelFixture.Prepare("small");
        var kernelContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Library.Kernel", "Messaging", "Contracts");
        Directory.CreateDirectory(kernelContractsDir);
        File.WriteAllText(
            Path.Combine(kernelContractsDir, "IIntegrationEvent.cs"),
            "namespace Library.Kernel.Messaging.Contracts;\n\npublic interface IIntegrationEvent { }\n");

        var integrationEvent = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan borrowed",
              "summary": "A copy was lent out.",
              "direction": "send",
              "eventType": "lending.loan.borrowed.v1",
              "fields": [
                {"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);
        var model = TestModel.Model(TestModel.Config(temp.Path), integrationEvent);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var rendered = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Kernel.Messaging.Contracts;", rendered.Content);
        Assert.DoesNotContain("using Library.Kernel.Messaging;", rendered.Content);
    }

    /// <summary>
    ///     When a separate <c>{Module}.Contracts.csproj</c> exists on disk, unreferenced cross-module typed IDs
    ///     fall back to their underlying scalar type (<c>Guid</c> or <c>string</c>), while referenced cross-module
    ///     typed IDs keep their typed ID and namespace using.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SeparateContractsProjectDowngradesUnreferencedCrossModuleTypedIdsToScalar()
    {
        using var temp = ModelFixture.Prepare("small");

        var lendingContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts");
        var admissionContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Admission.Contracts");
        var billingContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Billing.Contracts");
        var catalogContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Catalog.Contracts");
        Directory.CreateDirectory(lendingContractsDir);
        Directory.CreateDirectory(admissionContractsDir);
        Directory.CreateDirectory(Path.Combine(billingContractsDir, "Accounts", "Identifiers"));
        Directory.CreateDirectory(catalogContractsDir);

        File.WriteAllText(
            Path.Combine(lendingContractsDir, "Library.Lending.Contracts.csproj"),
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="../Library.Admission.Contracts/Library.Admission.Contracts.csproj" />
              </ItemGroup>
            </Project>
            """);
        File.WriteAllText(
            Path.Combine(admissionContractsDir, "Library.Admission.Contracts.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        File.WriteAllText(
            Path.Combine(billingContractsDir, "Library.Billing.Contracts.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        File.WriteAllText(
            Path.Combine(billingContractsDir, "Accounts", "Identifiers", "AccountId.cs"),
            "namespace Library.Billing.Contracts.Accounts.Identifiers;\n\npublic readonly record struct AccountId(string Value);\n");
        File.WriteAllText(
            Path.Combine(catalogContractsDir, "Library.Catalog.Contracts.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");

        var integrationEvent = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan borrowed",
              "summary": "A copy was lent.",
              "direction": "send",
              "eventType": "lending.loan-borrowed.v1",
              "source": "/lending/loans",
              "subject": "loans",
              "fields": [
                {"name": "loanId", "meaning": "Same-module loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                {"name": "ticketId", "meaning": "Referenced cross-module ticket.", "type": "id", "identifies": "aggregate/admission.ticket", "required": true},
                {"name": "accountId", "meaning": "Unreferenced string-backed account.", "type": "id", "identifies": "aggregate/billing.account", "required": true},
                {"name": "editionIds", "meaning": "Unreferenced guid-backed editions.", "type": "list", "items": {"type": "id", "identifies": "aggregate/catalog.edition"}, "required": false}
              ],
              "via": "entry-point/library-app",
              "compatibility": "v1"
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), integrationEvent);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        var rendered = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Contracts;", rendered.Content);
        Assert.Contains("using Library.Admission.Contracts;", rendered.Content);
        Assert.DoesNotContain("Library.Billing.Contracts", rendered.Content);
        Assert.DoesNotContain("Library.Catalog.Contracts", rendered.Content);
        Assert.Contains("        LoanId loanId,\n", rendered.Content);
        Assert.Contains("        TicketId ticketId,\n", rendered.Content);
        Assert.Contains("        string accountId,\n", rendered.Content);
        Assert.Contains("        IReadOnlyList<Guid>? editionIds)", rendered.Content);
        Assert.Contains("public LoanId LoanId { get; init; }", rendered.Content);
    }

    /// <summary>
    ///     A hand-written contract event carrying <c>[MessageContract]</c> under a different class name
    ///     and subfolder does not suppress emitting the generated <c>*.generated.cs</c> event for that contract.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenMessageContractDoesNotSuppressContractEventGeneration()
    {
        using var temp = ModelFixture.Prepare("small");

        var lendingContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts", "Notices");
        var lendingModuleDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Contracts", "Loans", "Events");
        Directory.CreateDirectory(lendingContractsDir);
        Directory.CreateDirectory(lendingModuleDir);

        File.WriteAllText(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts", "Library.Lending.Contracts.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        File.WriteAllText(
            Path.Combine(lendingContractsDir, "LoanCheckedOutNotice.cs"),
            """
            using LiteBus.Messaging.Abstractions;

            namespace Library.Lending.Contracts.Notices;

            [MessageContract("lending.loan-borrowed", 1)]
            public sealed record LoanCheckedOutNotice(string LoanId);
            """);

        // A generated file on disk must never suppress regenerating its own or another contract event.
        File.WriteAllText(
            Path.Combine(lendingContractsDir, "LoanReturnedIntegrationEvent.generated.cs"),
            """
            using LiteBus.Messaging.Abstractions;

            namespace Library.Lending.Contracts.Notices;

            [MessageContract("lending.loan-returned", 1)]
            public sealed record LoanReturnedIntegrationEvent(string LoanId);
            """);

        // Case-insensitive match on a module event contract inside the module folder.
        var moduleNoticesDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Notices");
        Directory.CreateDirectory(moduleNoticesDir);
        File.WriteAllText(
            Path.Combine(moduleNoticesDir, "LoanCheckedOutInternalNotice.cs"),
            """
            using LiteBus.Messaging.Abstractions;

            namespace Library.Lending.Application.Notices;

            [MessageContract("Lending.Loan-Borrowed.Module", 2)]
            public sealed record LoanCheckedOutInternalNotice(string LoanId);
            """);

        var borrowedIntegration = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan borrowed",
              "summary": "A copy was lent.",
              "direction": "send",
              "eventType": "lending.loan-borrowed.v1",
              "fields": [{"name": "loanId", "type": "text", "required": true}]
            }
            """);
        var returnedIntegration = TestModel.Record(
            "integration-event",
            "integration-event/lending.loan-returned",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "integration-events", "loan-returned", "loan-returned.yaml"),
            """
            {
              "title": "Loan returned",
              "summary": "A copy was returned.",
              "direction": "send",
              "eventType": "lending.loan-returned.v1",
              "fields": [{"name": "loanId", "type": "text", "required": true}]
            }
            """);
        var borrowedModule = TestModel.Record(
            "module-event",
            "module-event/lending.loan-borrowed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "module-events", "loan-borrowed", "loan-borrowed.yaml"),
            """{"title": "Loan borrowed", "summary": "A copy was lent.", "fields": ["loanId"]}""");

        var model = TestModel.Model(TestModel.Config(temp.Path), borrowedIntegration, returnedIntegration, borrowedModule);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "contract-events"));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedIntegrationEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LoanBorrowedModuleEvent.generated.cs", StringComparison.Ordinal));
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("LoanReturnedIntegrationEvent.generated.cs", StringComparison.Ordinal));
    }
}
