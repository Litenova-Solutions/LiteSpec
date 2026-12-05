using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the read-model checks accept a same-module domain event as a source and a composite key as a key: fields taken from an owning module's domain event, removal by it, the foreign finding for another module's domain event, consumption of the projected event, and aggregate, composite and natural keys.</summary>
public sealed class ReadModelChecksTests
{
    /// <summary>The five finding codes the read-model checks report.</summary>
    static readonly string[] ReadModelCodes = ["reference-unknown", "read-model-erasure-missing", "read-model-unused", "read-model-key-invalid", "read-model-source-foreign"];

    /// <summary>A read-model field taken from the order identifier of the confirmed domain event of the read model's own module, internal.</summary>
    const string OwnModuleField = """{"name": "orderId", "meaning": "The confirmed order.", "type": "id", "from": "domain-event/order.confirmed#orderId", "classification": "internal"}""";

    /// <summary>A read-model field taken from the expense identifier of another module's domain event, internal.</summary>
    const string ForeignModuleField = """{"name": "expenseId", "meaning": "The reimbursed expense.", "type": "id", "from": "domain-event/expense.reimbursed#expenseId", "classification": "internal"}""";

    /// <summary>A field taken from a domain event of the read model's own module passes the source rule.</summary>
    /// <proves>litespec/core/automation#declare-each-read-model-field-from-a-published-field</proves>
    [Fact]
    public void FieldFromOwnModuleDomainEventPassesSourceRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField),
            Reader(temp.Path));

        Assert.Empty(ReadModelFindings(model));
    }

    /// <summary>A read model removed by a domain event of its own module passes the source rule.</summary>
    /// <proves>litespec/core/automation#declare-each-read-model-field-from-a-published-field</proves>
    [Fact]
    public void RemovedByOwnModuleDomainEventPassesSourceRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            CancelledDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField, """, "removedBy": ["domain-event/order.cancelled"]"""),
            Reader(temp.Path));

        Assert.Empty(ReadModelFindings(model));
    }

    /// <summary>A read model's removedBy accepts a domain event as a link target, so it reports no record-invalid finding.</summary>
    /// <proves>litespec/core/automation#declare-each-read-model-field-from-a-published-field</proves>
    [Fact]
    public void RemovedByDomainEventIsAValidLinkTarget()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            CancelledDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField, """, "removedBy": ["domain-event/order.cancelled"]"""),
            Reader(temp.Path));

        var findings = new List<Finding>();
        LiteSpec.Cli.Model.Checks.RecordShape.Schema.SchemaLinkResolution.CheckLinkTypes(
            model, model.ById["read-model/reporting.confirmed-order"], findings);

        Assert.Empty(findings);
    }

    /// <summary>A read model's removedBy still refuses a target that is no event, so the link type check stays in force.</summary>
    /// <proves>litespec/core/automation#declare-each-read-model-field-from-a-published-field</proves>
    [Fact]
    public void RemovedByAggregateIsAnInvalidLinkTarget()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField, """, "removedBy": ["aggregate/reporting.order"]"""),
            Reader(temp.Path));

        var findings = new List<Finding>();
        LiteSpec.Cli.Model.Checks.RecordShape.Schema.SchemaLinkResolution.CheckLinkTypes(
            model, model.ById["read-model/reporting.confirmed-order"], findings);

        var finding = Assert.Single(findings);
        Assert.Equal("record-invalid", finding.Code);
    }

    /// <summary>A personal field erased by a domain event of its own module passes the erasure rule.</summary>
    /// <proves>litespec/core/automation#erase-a-read-model-personal-field-with-its-owner</proves>
    [Fact]
    public void PersonalFieldErasedByOwnModuleDomainEventPassesErasure()
    {
        using var temp = TestCli.Temp("checks");
        const string erasedField = """{"name": "orderId", "meaning": "The confirmed order.", "type": "id", "from": "domain-event/order.confirmed#orderId", "classification": "personal", "erasedBy": "domain-event/order.cancelled"}""";
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            CancelledDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, erasedField),
            Reader(temp.Path));

        Assert.Empty(ReadModelFindings(model));
    }

    /// <summary>A field taken from a domain event of another module reports read-model-source-foreign.</summary>
    /// <proves>litespec/core/automation#declare-each-read-model-field-from-a-published-field</proves>
    [Fact]
    public void FieldFromAnotherModuleDomainEventReportsSourceForeign()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ReimbursedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, ForeignModuleField),
            Reader(temp.Path));

        var finding = Assert.Single(ReadModelFindings(model), found => found.Code == "read-model-source-foreign");
        Assert.Equal("G", finding.Tier);
        Assert.Contains("domain-event/expense.reimbursed", finding.Message);
    }

    /// <summary>A personal field erased by a domain event of another module reports read-model-source-foreign.</summary>
    /// <proves>litespec/core/automation#erase-a-read-model-personal-field-with-its-owner</proves>
    [Fact]
    public void ErasedByAnotherModuleDomainEventReportsSourceForeign()
    {
        using var temp = TestCli.Temp("checks");
        const string erasedField = """{"name": "expenseId", "meaning": "The reimbursed expense.", "type": "id", "from": "domain-event/expense.reimbursed#expenseId", "classification": "personal", "erasedBy": "domain-event/expense.erased"}""";
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ReimbursedDomainEvent(temp.Path),
            ErasedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, erasedField),
            Reader(temp.Path));

        var finding = Assert.Single(ReadModelFindings(model), found => found.Code == "read-model-source-foreign");
        Assert.Equal("G", finding.Tier);
        Assert.Contains("domain-event/expense.erased", finding.Message);
    }

    /// <summary>A field taken from a domain event field the event does not declare reports reference-unknown.</summary>
    /// <proves>litespec/core/automation#declare-each-read-model-field-from-a-published-field</proves>
    [Fact]
    public void FieldNamingAMissingDomainEventFieldReportsSourceUnknown()
    {
        using var temp = TestCli.Temp("checks");
        const string shippedField = """{"name": "shippedOn", "meaning": "The shipment date.", "type": "date", "from": "domain-event/order.confirmed#shippedOn", "classification": "internal"}""";
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, shippedField),
            Reader(temp.Path));

        var finding = Assert.Single(ReadModelFindings(model), found => found.Code == "reference-unknown");
        Assert.Contains("shippedOn", finding.Message);
    }

    /// <summary>A read model projecting its own module's domain event marks the event consumed: no outcome-missing finding.</summary>
    /// <proves>litespec/core/automation#declare-each-read-model-field-from-a-published-field</proves>
    [Fact]
    public void ReadModelProjectionMarksOwnDomainEventConsumed()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField),
            Reader(temp.Path));

        Assert.Empty(ReadModelFindings(model));
        Assert.DoesNotContain("domain-event-outcome-missing", TestModel.Codes(model));
        Assert.DoesNotContain("domain-event-outcome-drift", TestModel.Codes(model));
    }

    /// <summary>A read model projecting an ignored domain event of its own module reports outcome drift naming the read model.</summary>
    /// <proves>litespec/core/outbox#decide-every-domain-event-outcome</proves>
    [Fact]
    public void IgnoredDomainEventWithReadModelProjectionReportsDrift()
    {
        using var temp = TestCli.Temp("checks");
        var ignored = In("reporting", TestModel.Record(
            "domain-event",
            "domain-event/order.confirmed",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "reporting", "aggregates", "orders", "domain-events", "confirmed", "confirmed.yaml"),
            """{"meaning": "An order was confirmed.", "ignored": true, "fields": [{"name": "orderId", "type": "id"}, {"name": "amount", "type": "money"}]}"""));
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ignored,
            OrderAggregate(temp.Path),
            ExpenseAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField),
            Reader(temp.Path));

        var drift = Checker.Check(model).Findings.Single(finding => finding.Code == "domain-event-outcome-drift");
        Assert.Contains("domain-event/order.confirmed", drift.Message, StringComparison.Ordinal);
        Assert.Contains("read-model/reporting.confirmed-order", drift.Message, StringComparison.Ordinal);
    }

    /// <summary>A read model keyed by an aggregate of its own module passes the key rule as a same-module view.</summary>
    /// <proves>litespec/core/backend-application#read-another-modules-state-through-a-read-model</proves>
    [Fact]
    public void ReadModelKeyedByItsOwnModuleAggregatePassesKeyRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField, keyedBy: "aggregate/reporting.order"),
            Reader(temp.Path));

        Assert.Empty(ReadModelFindings(model));
    }

    /// <summary>A read model keyed by a composite key of two fields passes the key rule.</summary>
    /// <proves>litespec/core/backend-application#read-another-modules-state-through-a-read-model</proves>
    [Fact]
    public void ReadModelKeyedByACompositeKeyPassesKeyRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField, keyedBy: "(EntryId, LineIndex)"),
            Reader(temp.Path));

        Assert.Empty(ReadModelFindings(model));
    }

    /// <summary>A read model keyed by a natural key of four fields passes the key rule.</summary>
    /// <proves>litespec/core/backend-application#read-another-modules-state-through-a-read-model</proves>
    [Fact]
    public void ReadModelKeyedByANaturalKeyPassesKeyRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField, keyedBy: "(BusinessId, AccountCode, Year, Month)"),
            Reader(temp.Path));

        Assert.Empty(ReadModelFindings(model));
    }

    /// <summary>A read model keyed by an identifier that is neither an aggregate nor a composite key reports read-model-key-invalid at tier G.</summary>
    /// <proves>litespec/core/backend-application#read-another-modules-state-through-a-read-model</proves>
    [Fact]
    public void ReadModelKeyedByNeitherAggregateNorCompositeKeyReportsKeyInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField, keyedBy: "module/reporting"),
            Reader(temp.Path));

        var finding = Assert.Single(ReadModelFindings(model), found => found.Code == "read-model-key-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Contains("module/reporting", finding.Message);
    }

    /// <summary>A read model keyed by a single field in parentheses reports read-model-key-invalid: a composite key names two or more fields.</summary>
    /// <proves>litespec/core/backend-application#read-another-modules-state-through-a-read-model</proves>
    [Fact]
    public void ReadModelKeyedByASingleParenthesizedFieldReportsKeyInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ConfirmedDomainEvent(temp.Path),
            OrderAggregate(temp.Path),
            ReadModel(temp.Path, OwnModuleField, keyedBy: "(EntryId)"),
            Reader(temp.Path));

        Assert.Contains(ReadModelFindings(model), found => found.Code == "read-model-key-invalid");
    }

    /// <summary>The read-model findings of a model, in the order the checks raise them.</summary>
    /// <param name="model">The model under test.</param>
    /// <returns>The findings whose code is one of the four read-model codes.</returns>
    static List<Finding> ReadModelFindings(ProjectModel model) =>
        Checker.Check(model).Findings.Where(found => ReadModelCodes.Contains(found.Code, StringComparer.Ordinal)).ToList();

    /// <summary>A copy of the record carrying the module its file sits under, as the record reader sets it.</summary>
    /// <param name="module">The module folder the record file sits under.</param>
    /// <param name="record">The record the file reader yields for the file.</param>
    /// <returns>The record with its module set.</returns>
    static Record In(string module, Record record) => new()
    {
        Type = record.Type,
        Id = record.Id,
        Folder = record.Folder,
        Module = module,
        Title = record.Title,
        File = record.File,
        Line = record.Line,
        Raw = record.Raw,
    };

    /// <summary>The domain event the read model's own reporting module confirms, carrying the order fields.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The domain event record.</returns>
    static Record ConfirmedDomainEvent(string root) => In("reporting", TestModel.Record(
        "domain-event",
        "domain-event/order.confirmed",
        Path.Combine(root, ".litespec", "behavior", "modules", "reporting", "aggregates", "orders", "domain-events", "confirmed", "confirmed.yaml"),
        """{"meaning": "An order was confirmed.", "fields": [{"name": "orderId", "type": "id"}, {"name": "amount", "type": "money"}]}"""));

    /// <summary>The domain event that cancels an order of the reporting module, carrying the erased order.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The domain event record.</returns>
    static Record CancelledDomainEvent(string root) => In("reporting", TestModel.Record(
        "domain-event",
        "domain-event/order.cancelled",
        Path.Combine(root, ".litespec", "behavior", "modules", "reporting", "aggregates", "orders", "domain-events", "cancelled", "cancelled.yaml"),
        """{"meaning": "An order was cancelled.", "fields": [{"name": "orderId", "type": "id"}]}"""));

    /// <summary>The spending aggregate the default keyed-by cites.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The aggregate record.</returns>
    static Record ExpenseAggregate(string root) => In("spending", TestModel.Record(
        "aggregate",
        "aggregate/spending.expense",
        Path.Combine(root, ".litespec", "behavior", "modules", "spending", "aggregates", "expense", "aggregate.yaml"),
        """{"states": [{"name": "Active", "meaning": "The expense is open."}]}"""));

    /// <summary>The domain event of another module that a read model must not read directly.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The domain event record.</returns>
    static Record ReimbursedDomainEvent(string root) => In("spending", TestModel.Record(
        "domain-event",
        "domain-event/expense.reimbursed",
        Path.Combine(root, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "domain-events", "reimbursed", "reimbursed.yaml"),
        """{"meaning": "An expense was reimbursed.", "fields": [{"name": "expenseId", "type": "id"}]}"""));

    /// <summary>The domain event of another module that erases nothing the read model may name.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The domain event record.</returns>
    static Record ErasedDomainEvent(string root) => In("spending", TestModel.Record(
        "domain-event",
        "domain-event/expense.erased",
        Path.Combine(root, ".litespec", "behavior", "modules", "spending", "aggregates", "expenses", "domain-events", "erased", "erased.yaml"),
        """{"meaning": "An expense was erased.", "fields": [{"name": "expenseId", "type": "id"}]}"""));

    /// <summary>The reporting aggregate the read model is keyed by.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The aggregate record.</returns>
    static Record OrderAggregate(string root) => In("reporting", TestModel.Record(
        "aggregate",
        "aggregate/reporting.order",
        Path.Combine(root, ".litespec", "behavior", "modules", "reporting", "aggregates", "order", "aggregate.yaml"),
        """{"states": [{"name": "Active", "meaning": "The order is open."}]}"""));

    /// <summary>The read model of confirmed orders, keyed by an aggregate of the spending module by default.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="field">One field entry as JSON.</param>
    /// <param name="extra">Further JSON members that follow the fields, such as removedBy.</param>
    /// <param name="keyedBy">The aggregate or composite key the read model is keyed by.</param>
    /// <returns>The read-model record.</returns>
    static Record ReadModel(string root, string field, string extra = "", string keyedBy = "aggregate/spending.expense") => In("reporting", TestModel.Record(
        "read-model",
        "read-model/reporting.confirmed-order",
        Path.Combine(root, ".litespec", "behavior", "modules", "reporting", "read-models", "confirmed-order", "confirmed-order.yaml"),
        "{\"summary\": \"What Reporting keeps about each confirmed order.\", \"keyedBy\": \"" + keyedBy + "\", \"fields\": [" + field + "], \"freshness\": \"PT5S\"" + extra + "}"));

    /// <summary>The query that reads the read model, so the read model is not unread.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <returns>The use case record.</returns>
    static Record Reader(string root) => In("reporting", TestModel.Record(
        "use-case",
        "use-case/reporting.total-orders",
        Path.Combine(root, ".litespec", "behavior", "modules", "reporting", "use-cases", "total-orders", "total-orders.yaml"),
        """{"kind": "query", "reads": ["read-model/reporting.confirmed-order"]}"""));
}
