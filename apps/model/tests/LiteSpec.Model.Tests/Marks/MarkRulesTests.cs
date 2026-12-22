using System;
using LiteSpec.Model;

namespace LiteSpec.Model.Tests.Marks;

/// <summary>Tests for the per-kind mark rules and the mark finding table.</summary>
public sealed class MarkRulesTests
{
    /// <summary>RecordTypes names the expected record types for every kind.</summary>
    /// <param name="kind">The code kind under test.</param>
    /// <param name="expected">The expected result for the case.</param>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory(DisplayName = "RecordTypes names the expected record types for every kind")]
    [InlineData(CodeKind.AggregateRoot, "aggregate")]
    [InlineData(CodeKind.AggregateMethod, "use-case")]
    [InlineData(CodeKind.DomainEvent, "domain-event")]
    [InlineData(CodeKind.RuleException, "rule")]
    [InlineData(CodeKind.Handler, "use-case")]
    [InlineData(CodeKind.EventHandler, "reaction")]
    [InlineData(CodeKind.Job, "job")]
    [InlineData(CodeKind.Port, "external-system")]
    [InlineData(CodeKind.Adapter, "external-system")]
    [InlineData(CodeKind.Endpoint, "use-case")]
    [InlineData(CodeKind.FrontendModule, "use-case")]
    [InlineData(CodeKind.Test, "scenario,rule,requirement,decision,external-system,module-event,integration-event,litespec")]
    [InlineData(CodeKind.Technical, "aggregate,use-case,reaction,job,external-system,domain-event,rule,notification,setting,module-event,integration-event,read-model,process,rulebook,rule-table,module")]
    public void RecordTypesNamesExpectedTypes(CodeKind kind, string expected)
    {
        var types = MarkRules.RecordTypes(kind);

        Assert.Equal(expected.Split(','), types);
    }

    /// <summary>TakesExactlyOne matches the expected count for every kind.</summary>
    /// <param name="kind">The code kind under test.</param>
    /// <param name="expected">The expected result for the case.</param>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory(DisplayName = "TakesExactlyOne matches the expected count for every kind")]
    [InlineData(CodeKind.AggregateRoot, true)]
    [InlineData(CodeKind.AggregateMethod, false)]
    [InlineData(CodeKind.DomainEvent, true)]
    [InlineData(CodeKind.RuleException, true)]
    [InlineData(CodeKind.Handler, true)]
    [InlineData(CodeKind.EventHandler, true)]
    [InlineData(CodeKind.Job, true)]
    [InlineData(CodeKind.Port, false)]
    [InlineData(CodeKind.Adapter, false)]
    [InlineData(CodeKind.Endpoint, true)]
    [InlineData(CodeKind.FrontendModule, true)]
    [InlineData(CodeKind.Test, false)]
    [InlineData(CodeKind.Technical, false)]
    public void TakesExactlyOneMatchesExpectedCount(CodeKind kind, bool expected) =>
        Assert.Equal(expected, MarkRules.TakesExactlyOne(kind));

    /// <summary>Verb is Proves for tests and Implements otherwise, including technical classes.</summary>
    /// <param name="kind">The code kind under test.</param>
    /// <param name="expected">The expected result for the case.</param>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory(DisplayName = "Verb is Proves for tests and Implements otherwise, including technical classes")]
    [InlineData(CodeKind.AggregateRoot, MarkVerb.Implements)]
    [InlineData(CodeKind.AggregateMethod, MarkVerb.Implements)]
    [InlineData(CodeKind.DomainEvent, MarkVerb.Implements)]
    [InlineData(CodeKind.RuleException, MarkVerb.Implements)]
    [InlineData(CodeKind.Handler, MarkVerb.Implements)]
    [InlineData(CodeKind.EventHandler, MarkVerb.Implements)]
    [InlineData(CodeKind.Job, MarkVerb.Implements)]
    [InlineData(CodeKind.Port, MarkVerb.Implements)]
    [InlineData(CodeKind.Adapter, MarkVerb.Implements)]
    [InlineData(CodeKind.Endpoint, MarkVerb.Implements)]
    [InlineData(CodeKind.FrontendModule, MarkVerb.Implements)]
    [InlineData(CodeKind.Test, MarkVerb.Proves)]
    [InlineData(CodeKind.Technical, MarkVerb.Implements)]
    public void VerbMatchesExpectedVerb(CodeKind kind, MarkVerb expected) =>
        Assert.Equal(expected, MarkRules.Verb(kind));

    /// <summary>RecordTypes rejects an unknown kind.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "RecordTypes rejects an unknown kind")]
    public void RecordTypesRejectsUnknownKind() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkRules.RecordTypes((CodeKind)99));

    /// <summary>Accepts takes an identifier of the kind's type.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Accepts takes an identifier of the kind's type")]
    public void AcceptsTakesMatchingIdentifier()
    {
        Assert.True(MarkRules.Accepts(CodeKind.Handler, "use-case/spending.submit-expense"));
        Assert.True(MarkRules.Accepts(CodeKind.Test, "scenario/submit-expense.succeeds"));
        Assert.True(MarkRules.Accepts(CodeKind.Test, "rule/expense.approver-is-not-submitter"));
        Assert.True(MarkRules.Accepts(CodeKind.Test, "requirement/spending.month-end-submissions"));
        Assert.True(MarkRules.Accepts(CodeKind.Test, "decision/0002-keep-expenses-as-documents"));
        Assert.True(MarkRules.Accepts(CodeKind.Test, "external-system/payout-bank"));
        Assert.True(MarkRules.Accepts(CodeKind.Test, "integration-event/expense-submitted"));
        Assert.True(MarkRules.Accepts(CodeKind.Test, "litespec/core/backend-architecture#point-dependencies-inward"));
        Assert.False(MarkRules.Accepts(CodeKind.Test, "aggregate/spending.expense"));
        Assert.False(MarkRules.Accepts(CodeKind.Test, "use-case/spending.submit-expense"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "aggregate/spending.expense"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "use-case/spending.submit-expense"));
        Assert.True(MarkRules.Accepts(CodeKind.EventHandler, "reaction/spending.remind-approver"));
        Assert.False(MarkRules.Accepts(CodeKind.EventHandler, "job/spending.remind-approvers"));
        Assert.True(MarkRules.Accepts(CodeKind.Job, "job/spending.remind-approvers"));
        Assert.False(MarkRules.Accepts(CodeKind.Job, "reaction/spending.remind-approver"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "reaction/spending.remind-approver"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "job/spending.remind-approvers"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "external-system/payments"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "domain-event/expense.submitted"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "rule/spending.receipt-required"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "notification/spending.approval-reminder"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "setting/spending.max-open-expenses"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "process/spending.account-closure"));
        Assert.True(MarkRules.Accepts(CodeKind.Technical, "integration-event/expense-submitted"));
        Assert.False(MarkRules.Accepts(CodeKind.Technical, "decision/0002-keep-expenses-as-documents"));
        Assert.False(MarkRules.Accepts(CodeKind.Technical, "waiver/export-review-bypass"));
        Assert.False(MarkRules.Accepts(CodeKind.Technical, "litespec/core/backend-persistence#commit-each-command-pipeline-once"));
    }

    /// <summary>FollowsRecordTypes names the provision namespace, decision and waiver.</summary>
    /// <proves>litespec/core/system#point-every-technical-class-up-to-its-record-or-choice</proves>
    [Fact(DisplayName = "FollowsRecordTypes names the provision namespace, decision, waiver and migration")]
    public void FollowsRecordTypesNamesExpectedTypes() =>
        Assert.Equal(["litespec", "decision", "waiver", "migration"], MarkRules.FollowsRecordTypes);

    /// <summary>AcceptsFollows takes a provision, decision or waiver and rejects a Behavior record.</summary>
    /// <proves>litespec/core/system#point-every-technical-class-up-to-its-record-or-choice</proves>
    [Fact(DisplayName = "AcceptsFollows takes a provision, decision or waiver and rejects a Behavior record")]
    public void AcceptsFollowsTakesChoices()
    {
        Assert.True(MarkRules.AcceptsFollows("litespec/core/backend-persistence#commit-each-command-pipeline-once"));
        Assert.True(MarkRules.AcceptsFollows("decision/0002-keep-expenses-as-documents"));
        Assert.True(MarkRules.AcceptsFollows("waiver/export-review-bypass"));
        Assert.False(MarkRules.AcceptsFollows("use-case/spending.submit-expense"));
        Assert.False(MarkRules.AcceptsFollows("decision/"));
        Assert.False(MarkRules.AcceptsFollows("decision"));
    }

    /// <summary>TakesVerb takes implements or follows for technical classes and one verb otherwise.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "TakesVerb takes implements or follows for technical classes and one verb otherwise")]
    public void TakesVerbTakesEitherVerbForTechnical()
    {
        Assert.True(MarkRules.TakesVerb(CodeKind.Technical, MarkVerb.Implements));
        Assert.True(MarkRules.TakesVerb(CodeKind.Technical, MarkVerb.Follows));
        Assert.False(MarkRules.TakesVerb(CodeKind.Technical, MarkVerb.Proves));
        Assert.True(MarkRules.TakesVerb(CodeKind.Handler, MarkVerb.Implements));
        Assert.False(MarkRules.TakesVerb(CodeKind.Handler, MarkVerb.Follows));
        Assert.True(MarkRules.TakesVerb(CodeKind.Test, MarkVerb.Proves));
        Assert.False(MarkRules.TakesVerb(CodeKind.Test, MarkVerb.Implements));
    }

    /// <summary>Accepts rejects another type, an empty name, and a prefix without a slash.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Accepts rejects another type, an empty name, and a prefix without a slash")]
    public void AcceptsRejectsOtherTypes()
    {
        Assert.False(MarkRules.Accepts(CodeKind.Handler, "domain-event/expense.submitted"));
        Assert.False(MarkRules.Accepts(CodeKind.Handler, "use-case/"));
        Assert.False(MarkRules.Accepts(CodeKind.Handler, "use-case"));
        Assert.False(MarkRules.Accepts(CodeKind.Handler, "use-casex/spending.submit-expense"));
    }

    /// <summary>FindingCodes lists the eight mark findings in rule order.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "FindingCodes lists the eight mark findings in rule order")]
    public void FindingCodesListsMarkFindings() =>
        Assert.Equal(
            [
                "mark-missing",
                "mark-unknown",
                "mark-count-invalid",
                "mark-style-invalid",
                "runtime-value-drift",
                "partial-missing",
                "act-event-undeclared",
                "act-event-unimplemented",
            ],
            MarkRules.FindingCodes);

    /// <summary>RecordTypes names the expected record types for every new kind.</summary>
    /// <param name="kind">The code kind under test.</param>
    /// <param name="expected">The expected result for the case.</param>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Theory(DisplayName = "RecordTypes names the expected record types for every new kind")]
    [InlineData(CodeKind.PipelineDefinition, "use-case")]
    [InlineData(CodeKind.Validator, "use-case")]
    [InlineData(CodeKind.Parser, "use-case")]
    [InlineData(CodeKind.Mappings, "use-case")]
    [InlineData(CodeKind.InputPart, "use-case")]
    [InlineData(CodeKind.OutputPart, "use-case")]
    [InlineData(CodeKind.TransportPart, "use-case")]
    [InlineData(CodeKind.McpTool, "use-case")]
    [InlineData(CodeKind.ContractEvent, "module-event,integration-event")]
    [InlineData(CodeKind.ReadModelDocument, "read-model")]
    [InlineData(CodeKind.ReadModelPart, "read-model")]
    [InlineData(CodeKind.ProcessOrchestrator, "process")]
    [InlineData(CodeKind.ProcessPart, "process")]
    [InlineData(CodeKind.JobPart, "job")]
    [InlineData(CodeKind.TypedIdentifier, "aggregate")]
    [InlineData(CodeKind.AggregateState, "aggregate")]
    [InlineData(CodeKind.AggregatePart, "aggregate")]
    [InlineData(CodeKind.Repository, "aggregate")]
    [InlineData(CodeKind.PersistencePart, "aggregate,read-model,module")]
    [InlineData(CodeKind.PortPart, "external-system")]
    [InlineData(CodeKind.RuleTable, "rule-table,rulebook")]
    [InlineData(CodeKind.RuleTableRow, "rule-table,rulebook")]
    [InlineData(CodeKind.ModuleEntry, "module")]
    [InlineData(CodeKind.PipelineHandler, "use-case")]
    public void RecordTypesNamesNewKindTypes(CodeKind kind, string expected) =>
        Assert.Equal(expected.Split(','), MarkRules.RecordTypes(kind));

    /// <summary>Every new kind takes exactly one mark in the implements verb.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Every new kind takes exactly one mark in the implements verb")]
    public void NewKindsTakeExactlyOneImplementsMark()
    {
        CodeKind[] newKinds =
        [
            CodeKind.PipelineDefinition, CodeKind.Validator, CodeKind.Parser, CodeKind.Mappings,
            CodeKind.InputPart, CodeKind.OutputPart, CodeKind.TransportPart, CodeKind.McpTool,
            CodeKind.ContractEvent, CodeKind.ReadModelDocument, CodeKind.ReadModelPart,
            CodeKind.ProcessOrchestrator, CodeKind.ProcessPart, CodeKind.JobPart,
            CodeKind.TypedIdentifier, CodeKind.AggregateState, CodeKind.AggregatePart,
            CodeKind.Repository, CodeKind.PersistencePart, CodeKind.PortPart, CodeKind.RuleTable,
            CodeKind.RuleTableRow, CodeKind.ModuleEntry, CodeKind.PipelineHandler,
        ];

        foreach (var kind in newKinds)
        {
            Assert.True(MarkRules.TakesExactlyOne(kind), kind.ToString());
            Assert.Equal(MarkVerb.Implements, MarkRules.Verb(kind));
        }
    }

    /// <summary>ProvesImplementation is true exactly for the primary kinds.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "ProvesImplementation is true exactly for the primary kinds")]
    public void ProvesImplementationMatchesPrimaryKinds()
    {
        CodeKind[] primary =
        [
            CodeKind.AggregateRoot, CodeKind.AggregateMethod, CodeKind.DomainEvent, CodeKind.RuleException,
            CodeKind.Handler, CodeKind.EventHandler, CodeKind.Job, CodeKind.Port, CodeKind.Adapter,
            CodeKind.Endpoint, CodeKind.DomainService, CodeKind.FrontendModule, CodeKind.FrontendRoute,
            CodeKind.McpTool, CodeKind.PipelineHandler, CodeKind.ProcessOrchestrator, CodeKind.ContractEvent,
            CodeKind.ReadModelDocument, CodeKind.RuleTable, CodeKind.ModuleEntry, CodeKind.EventTranslator,
        ];

        foreach (var kind in Enum.GetValues<CodeKind>())
        {
            Assert.Equal(Array.IndexOf(primary, kind) >= 0, MarkRules.ProvesImplementation(kind));
        }
    }

    /// <summary>IsRequired is false exactly for the permitted supporting kinds.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "IsRequired is false exactly for the permitted supporting kinds")]
    public void IsRequiredMatchesPermittedKinds()
    {
        CodeKind[] permitted =
        [
            CodeKind.InputPart, CodeKind.OutputPart, CodeKind.TransportPart, CodeKind.Parser,
            CodeKind.Mappings, CodeKind.AggregateState, CodeKind.AggregatePart, CodeKind.TypedIdentifier,
            CodeKind.Repository, CodeKind.PersistencePart, CodeKind.PortPart, CodeKind.RuleTableRow,
            CodeKind.ReadModelPart, CodeKind.FrontendPart,
        ];

        foreach (var kind in Enum.GetValues<CodeKind>())
        {
            Assert.Equal(Array.IndexOf(permitted, kind) < 0, MarkRules.IsRequired(kind));
        }
    }

    /// <summary>FacetsOf names each kind's closed facet vocabulary, empty for bare-only kinds.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "FacetsOf names each kind's closed facet vocabulary")]
    public void FacetsOfNamesKindVocabulary()
    {
        Assert.Equal(["authorization", "audit", "tenancy", "idempotency", "hold"], MarkRules.FacetsOf(CodeKind.PipelineDefinition));
        Assert.Equal(["validation"], MarkRules.FacetsOf(CodeKind.Validator));
        Assert.Equal(["parser"], MarkRules.FacetsOf(CodeKind.Parser));
        Assert.Equal(["mappings"], MarkRules.FacetsOf(CodeKind.Mappings));
        Assert.Equal(["inputs"], MarkRules.FacetsOf(CodeKind.InputPart));
        Assert.Equal(["outputs"], MarkRules.FacetsOf(CodeKind.OutputPart));
        Assert.Equal(["request", "response", "route", "query-string"], MarkRules.FacetsOf(CodeKind.TransportPart));
        Assert.Equal(["key", "reader", "projection", "persistence", "row"], MarkRules.FacetsOf(CodeKind.ReadModelPart));
        Assert.Equal(["schedule", "selection", "validation"], MarkRules.FacetsOf(CodeKind.JobPart));
        Assert.Equal(["state"], MarkRules.FacetsOf(CodeKind.ProcessPart));
        Assert.Equal(["row", "closed-set"], MarkRules.FacetsOf(CodeKind.RuleTableRow));
        Assert.Equal(["model", "options", "exception", "outcome"], MarkRules.FacetsOf(CodeKind.PortPart));
        Assert.Equal([], MarkRules.FacetsOf(CodeKind.Handler));
        Assert.Equal([], MarkRules.FacetsOf(CodeKind.Job));
        Assert.Equal([], MarkRules.FacetsOf(CodeKind.ReadModelDocument));
        Assert.Equal([], MarkRules.FacetsOf(CodeKind.RuleTable));
        Assert.Equal([], MarkRules.FacetsOf(CodeKind.ModuleEntry));
        Assert.Equal([], MarkRules.FacetsOf(CodeKind.DomainEvent));
    }

    /// <summary>Bare-only primary kinds accept no facet.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Bare-only primary kinds accept no facet")]
    public void BareOnlyKindsAcceptNoFacet()
    {
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Job, "job/spending.remind-approvers", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Job, "job/spending.remind-approvers", "schedule"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Handler, "use-case/spending.submit-expense", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Handler, "use-case/spending.submit-expense", "inputs"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.DomainEvent, "domain-event/expense.submitted", "state"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ModuleEntry, "module/spending", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.ModuleEntry, "module/spending", "state"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Port, "external-system/payments", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Port, "external-system/payments", "model"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ReadModelDocument, "read-model/spending.reimbursed-expenses", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.ReadModelDocument, "read-model/spending.reimbursed-expenses", "key"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ProcessOrchestrator, "process/spending.account-closure", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.ProcessOrchestrator, "process/spending.account-closure", "state"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.RuleTable, "rule-table/spending.limits", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.RuleTable, "rule-table/spending.limits", "row"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ContractEvent, "module-event/expense-submitted", null));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ContractEvent, "integration-event/expense-submitted", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.ContractEvent, "domain-event/expense.submitted", null));
    }

    /// <summary>Supporting kinds accept their own facets and no others.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Supporting kinds accept their own facets and no others")]
    public void SupportingKindsAcceptTheirFacets()
    {
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Validator, "use-case/spending.submit-expense", "validation"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Validator, "use-case/spending.submit-expense", "inputs"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Parser, "use-case/spending.submit-expense", "parser"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Mappings, "use-case/spending.submit-expense", "mappings"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.InputPart, "use-case/spending.submit-expense", "inputs"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.OutputPart, "use-case/spending.submit-expense", "outputs"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.TransportPart, "use-case/spending.submit-expense", "route"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.TransportPart, "use-case/spending.submit-expense", "query-string"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.TransportPart, "use-case/spending.submit-expense", "request"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.TransportPart, "use-case/spending.submit-expense", "response"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.TransportPart, "use-case/spending.submit-expense", "validation"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PipelineDefinition, "use-case/spending.submit-expense", "authorization"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PipelineDefinition, "use-case/spending.submit-expense", "audit"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PipelineDefinition, "use-case/spending.submit-expense", "tenancy"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PipelineDefinition, "use-case/spending.submit-expense", "idempotency"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PipelineDefinition, "use-case/spending.submit-expense", "hold"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.PipelineDefinition, "use-case/spending.submit-expense", "validation"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.TypedIdentifier, "aggregate/spending.expense", "identifier"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.AggregateState, "aggregate/spending.expense", "state"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.AggregatePart, "aggregate/spending.expense", "entity"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.AggregatePart, "aggregate/spending.expense", "value"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.AggregatePart, "aggregate/spending.expense", "closed-set"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.AggregatePart, "aggregate/spending.expense", "model"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.AggregatePart, "aggregate/spending.expense", "state"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Repository, "aggregate/spending.expense", "repository"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PersistencePart, "aggregate/spending.expense", "persistence"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PersistencePart, "aggregate/spending.expense", "snapshot"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PersistencePart, "read-model/spending.reimbursed-expenses", "persistence"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.PersistencePart, "read-model/spending.reimbursed-expenses", "snapshot"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PortPart, "external-system/payments", "model"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PortPart, "external-system/payments", "options"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.PortPart, "external-system/payments", "exception"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.PortPart, "external-system/payments", "charge-card"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ReadModelPart, "read-model/spending.reimbursed-expenses", "key"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ReadModelPart, "read-model/spending.reimbursed-expenses", "reader"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ReadModelPart, "read-model/spending.reimbursed-expenses", "projection"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ReadModelPart, "read-model/spending.reimbursed-expenses", "persistence"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.JobPart, "job/spending.remind-approvers", "schedule"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.JobPart, "job/spending.remind-approvers", "selection"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.JobPart, "job/spending.remind-approvers", "validation"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.ProcessPart, "process/spending.account-closure", "state"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.RuleTableRow, "rule-table/spending.limits", "row"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.RuleTableRow, "rule-table/spending.limits", "closed-set"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.RuleTableRow, "rulebook/spending.limits", "row"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.RuleTableRow, "rulebook/spending.limits", "closed-set"));
    }

    /// <summary>AcceptsFacet reads the facet from the identifier and rejects a conflicting facet argument.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "AcceptsFacet reads the facet from the identifier and rejects a conflicting facet argument")]
    public void AcceptsFacetReadsEmbeddedFacet()
    {
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Validator, "use-case/spending.submit-expense#validation", null));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Validator, "use-case/spending.submit-expense#validation", "validation"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Validator, "use-case/spending.submit-expense#validation", "inputs"));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Validator, "use-case/spending.submit-expense#Bad_Facet", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Test, "scenario/submit-expense.succeeds", "inputs"));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Test, "scenario/submit-expense.succeeds", null));
    }

    /// <summary>A technical class facet must belong to the named record type.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A technical class facet must belong to the named record type")]
    public void TechnicalFacetScopedByRecordType()
    {
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Technical, "use-case/spending.submit-expense#validation", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Technical, "aggregate/spending.expense#validation", null));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Technical, "aggregate/spending.expense#state", null));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Technical, "external-system/payments#model", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Technical, "external-system/payments#charge-card", null));
        Assert.True(MarkRules.AcceptsFacet(CodeKind.Technical, "domain-event/expense.submitted", null));
        Assert.False(MarkRules.AcceptsFacet(CodeKind.Technical, "domain-event/expense.submitted", "state"));
    }

    /// <summary>Accepts validates an embedded implements facet with the base record type.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Accepts validates an embedded implements facet with the base record type")]
    public void AcceptsValidatesEmbeddedFacet()
    {
        Assert.True(MarkRules.Accepts(CodeKind.Validator, "use-case/spending.submit-expense#validation"));
        Assert.False(MarkRules.Accepts(CodeKind.Handler, "use-case/spending.submit-expense#validation"));
        Assert.False(MarkRules.Accepts(CodeKind.Validator, "use-case/spending.submit-expense#inputs"));
        Assert.False(MarkRules.Accepts(CodeKind.Validator, "use-case/spending.submit-expense#Bad_Facet"));
        Assert.True(MarkRules.Accepts(CodeKind.Handler, "use-case/spending.submit-expense"));
        Assert.True(MarkRules.Accepts(CodeKind.Test, "litespec/core/backend-architecture#point-dependencies-inward"));
    }

    /// <summary>The facet methods reject an unknown kind.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "The facet methods reject an unknown kind")]
    public void FacetMethodsRejectUnknownKind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkRules.FacetsOf((CodeKind)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkRules.ProvesImplementation((CodeKind)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkRules.IsRequired((CodeKind)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkRules.AcceptsFacet((CodeKind)99, "use-case/spending.submit-expense", null));
    }
}
