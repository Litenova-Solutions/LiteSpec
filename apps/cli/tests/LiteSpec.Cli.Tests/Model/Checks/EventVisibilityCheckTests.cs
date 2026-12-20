using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the event visibility checks: declared visibility matches the event type, reactions answer matching events, and integration events carry no money fields.</summary>
public sealed class EventVisibilityCheckTests
{
    /// <summary>A domain event declaring domain visibility passes.</summary>
    [Fact]
    public void DomainEventDeclaringDomainVisibilityPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainEvent(temp.Path, """{"meaning": "An expense was approved.", "visibility": "domain", "fields": [{"name": "expenseId", "type": "text"}]}"""));

        Assert.DoesNotContain("event-visibility-mismatch", TestModel.Codes(model));
    }

    /// <summary>A domain event declaring module visibility reports on the event.</summary>
    [Fact]
    public void DomainEventDeclaringModuleVisibilityReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainEvent(temp.Path, """{"meaning": "An expense was approved.", "visibility": "module", "fields": [{"name": "expenseId", "type": "text"}]}"""));

        Assert.True(ReportsOn(model, "event-visibility-mismatch", "domain-event/expense.approved"));
    }

    /// <summary>A module event declaring integration visibility reports on the event.</summary>
    [Fact]
    public void ModuleEventDeclaringIntegrationVisibilityReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ModuleEvent(temp.Path, """{"summary": "An expense was approved.", "translates": "domain-event/expense.approved", "visibility": "integration", "fields": ["expenseId"]}"""));

        Assert.True(ReportsOn(model, "event-visibility-mismatch", "module-event/spending.expense-approved"));
    }

    /// <summary>An integration event declaring domain visibility reports on the event.</summary>
    [Fact]
    public void IntegrationEventDeclaringDomainVisibilityReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            IntegrationEvent(temp.Path, """{"direction": "send", "visibility": "domain", "fields": [{"name": "expenseId", "meaning": "The expense.", "classification": "public", "type": "text", "required": true}]}"""));

        Assert.True(ReportsOn(model, "event-visibility-mismatch", "integration-event/expense-approved"));
    }

    /// <summary>An event declaring a visibility no event type carries reports on the event.</summary>
    [Fact]
    public void EventWithUnknownVisibilityReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainEvent(temp.Path, """{"meaning": "An expense was approved.", "visibility": "public", "fields": [{"name": "expenseId", "type": "text"}]}"""));

        Assert.True(ReportsOn(model, "event-visibility-mismatch", "domain-event/expense.approved"));
    }

    /// <summary>An event declaring no visibility passes, because its type implies one.</summary>
    [Fact]
    public void EventWithoutDeclaredVisibilityPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ModuleEvent(temp.Path, """{"summary": "An expense was approved.", "translates": "domain-event/expense.approved", "fields": ["expenseId"]}"""));

        Assert.DoesNotContain("event-visibility-mismatch", TestModel.Codes(model));
    }

    /// <summary>A reaction triggering on an event whose declared visibility contradicts its type reports on the reaction and on the event.</summary>
    [Fact]
    public void ReactionTriggeringOnMismatchedEventReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ModuleEvent(temp.Path, """{"summary": "An expense was approved.", "translates": "domain-event/expense.approved", "visibility": "integration", "fields": ["expenseId"]}"""),
            Reaction(temp.Path, "payouts", "module-event/spending.expense-approved"));

        Assert.True(ReportsOn(model, "event-visibility-mismatch", "reaction/payouts.on-expense-approved"));
        Assert.True(ReportsOn(model, "event-visibility-mismatch", "module-event/spending.expense-approved"));
    }

    /// <summary>A reaction triggering on an event whose declared visibility matches its type passes.</summary>
    [Fact]
    public void ReactionTriggeringOnMatchingEventPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ModuleEvent(temp.Path, """{"summary": "An expense was approved.", "translates": "domain-event/expense.approved", "visibility": "module", "fields": ["expenseId"]}"""),
            Reaction(temp.Path, "payouts", "module-event/spending.expense-approved"));

        Assert.DoesNotContain("event-visibility-mismatch", TestModel.Codes(model));
    }

    /// <summary>A reaction in another module triggering on a domain-visibility event reports the module boundary on the reaction.</summary>
    [Fact]
    public void CrossModuleReactionOnDomainVisibilityEventReportsBoundary()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ModuleEvent(temp.Path, """{"summary": "An expense was approved.", "translates": "domain-event/expense.approved", "visibility": "domain", "fields": ["expenseId"]}"""),
            Reaction(temp.Path, "payouts", "module-event/spending.expense-approved"));

        Assert.True(ReportsOn(model, "event-visibility-mismatch", "reaction/payouts.on-expense-approved"));
        Assert.True(ReportsText(model, "event-visibility-mismatch", "cannot answer a domain-visibility event"));
    }

    /// <summary>A reaction in another module triggering on a correctly declared domain-visibility event reports the module boundary on the reaction.</summary>
    [Fact]
    public void CrossModuleReactionOnCorrectlyDeclaredDomainVisibilityEventReportsBoundary()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            InModule(DomainEvent(temp.Path, """{"meaning": "An expense was approved.", "visibility": "domain", "fields": [{"name": "expenseId", "type": "text"}]}"""), "spending"),
            Reaction(temp.Path, "payouts", "domain-event/expense.approved"));

        Assert.True(ReportsOn(model, "event-visibility-mismatch", "reaction/payouts.on-expense-approved"));
        Assert.True(ReportsText(model, "event-visibility-mismatch", "cannot answer a domain-visibility event"));
        Assert.False(ReportsOn(model, "event-visibility-mismatch", "domain-event/expense.approved"));
    }

    /// <summary>A reaction in the publishing module triggering on a domain-visibility event passes.</summary>
    [Fact]
    public void SameModuleReactionOnDomainVisibilityEventPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            InModule(DomainEvent(temp.Path, """{"meaning": "An expense was approved.", "visibility": "domain", "fields": [{"name": "expenseId", "type": "text"}]}"""), "spending"),
            Reaction(temp.Path, "spending", "domain-event/expense.approved"));

        Assert.DoesNotContain("event-visibility-mismatch", TestModel.Codes(model));
    }

    /// <summary>An integration event with a money field reports the field on the event.</summary>
    [Fact]
    public void IntegrationEventWithMoneyFieldReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            IntegrationEvent(temp.Path, """{"direction": "send", "fields": [{"name": "amount", "meaning": "The approved amount.", "classification": "public", "type": "money", "required": true}]}"""));

        Assert.True(ReportsOn(model, "integration-event-value-invalid", "integration-event/expense-approved"));
        Assert.True(ReportsText(model, "integration-event-value-invalid", "field 'amount'"));
        Assert.True(ReportsText(model, "integration-event-value-invalid", "primitive amount and currency code fields"));
    }

    /// <summary>An integration event declaring domain visibility with a money field reports the value rule and the visibility mismatch on the event.</summary>
    [Fact]
    public void IntegrationEventDeclaringDomainVisibilityWithMoneyFieldReportsValueRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            IntegrationEvent(temp.Path, """{"direction": "send", "visibility": "domain", "fields": [{"name": "amount", "meaning": "The approved amount.", "classification": "public", "type": "money", "required": true}]}"""));

        Assert.True(ReportsOn(model, "integration-event-value-invalid", "integration-event/expense-approved"));
        Assert.True(ReportsText(model, "integration-event-value-invalid", "field 'amount'"));
        Assert.True(ReportsOn(model, "event-visibility-mismatch", "integration-event/expense-approved"));
    }

    /// <summary>An integration event declaring module visibility with a money field reports the value rule and the visibility mismatch on the event.</summary>
    [Fact]
    public void IntegrationEventDeclaringModuleVisibilityWithMoneyFieldReportsValueRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            IntegrationEvent(temp.Path, """{"direction": "send", "visibility": "module", "fields": [{"name": "amount", "meaning": "The approved amount.", "classification": "public", "type": "money", "required": true}]}"""));

        Assert.True(ReportsOn(model, "integration-event-value-invalid", "integration-event/expense-approved"));
        Assert.True(ReportsText(model, "integration-event-value-invalid", "field 'amount'"));
        Assert.True(ReportsOn(model, "event-visibility-mismatch", "integration-event/expense-approved"));
    }

    /// <summary>An integration event with money in a nested object field and in list items reports each field once.</summary>
    [Fact]
    public void IntegrationEventWithNestedAndListMoneyFieldsReport()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            IntegrationEvent(temp.Path, """{"direction": "send", "fields": [{"name": "price", "meaning": "The price.", "classification": "public", "type": "object", "required": true, "fields": [{"name": "amount", "meaning": "The amount.", "classification": "public", "type": "money", "required": true}]}, {"name": "prices", "meaning": "The prices.", "classification": "public", "type": "list", "required": true, "items": {"type": "money"}}]}"""));

        var findings = new List<LiteSpec.Model.Finding>();
        LiteSpec.Cli.Model.Checks.Behavior.EventVisibilityChecks.Run(model, findings);

        Assert.Equal(2, findings.Count(finding => finding.Code == "integration-event-value-invalid"));
        Assert.Contains(findings, finding => finding.Message.Contains("field 'amount'", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Message.Contains("field 'prices'", StringComparison.Ordinal));
    }

    /// <summary>An integration event carrying a primitive amount and currency code passes.</summary>
    [Fact]
    public void IntegrationEventWithPrimitiveAmountAndCurrencyPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            IntegrationEvent(temp.Path, """{"direction": "send", "fields": [{"name": "amount", "meaning": "The approved amount.", "classification": "public", "type": "decimal", "required": true}, {"name": "currency", "meaning": "The currency code.", "classification": "public", "type": "text", "required": true}]}"""));

        Assert.DoesNotContain("integration-event-value-invalid", TestModel.Codes(model));
    }

    /// <summary>A domain event with a money field passes the integration value rule.</summary>
    [Fact]
    public void DomainEventWithMoneyFieldPassesValueRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            DomainEvent(temp.Path, """{"meaning": "An expense was approved.", "fields": [{"name": "amount", "type": "money"}]}"""));

        Assert.DoesNotContain("integration-event-value-invalid", TestModel.Codes(model));
    }

    /// <summary>A module event with a money field passes the integration value rule.</summary>
    [Fact]
    public void ModuleEventWithMoneyFieldPassesValueRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ModuleEvent(temp.Path, """{"summary": "An expense was approved.", "translates": "domain-event/expense.approved", "fields": [{"name": "amount", "type": "money"}]}"""));

        Assert.DoesNotContain("integration-event-value-invalid", TestModel.Codes(model));
        Assert.DoesNotContain("event-visibility-mismatch", TestModel.Codes(model));
    }

    /// <summary>A module event declaring integration visibility with a money field reports the value rule on the event.</summary>
    [Fact]
    public void ModuleEventDeclaringIntegrationWithMoneyFieldReportsValueRule()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ModuleEvent(temp.Path, """{"summary": "An expense was approved.", "translates": "domain-event/expense.approved", "visibility": "integration", "fields": [{"name": "amount", "type": "money"}]}"""));

        Assert.True(ReportsOn(model, "integration-event-value-invalid", "module-event/spending.expense-approved"));
    }

    /// <summary>The domain event the module event translates.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="json">The record fields as JSON.</param>
    /// <returns>The domain event record.</returns>
    private static Record DomainEvent(string root, string json) => TestModel.Record(
        "domain-event", "domain-event/expense.approved", Path.Combine(root, "approved.yaml"), json);

    /// <summary>The module event the spending module publishes.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="json">The record fields as JSON.</param>
    /// <returns>The module event record.</returns>
    private static Record ModuleEvent(string root, string json) => TestModel.Record(
        "module-event", "module-event/spending.expense-approved", Path.Combine(root, "module-approved.yaml"), json);

    /// <summary>The integration event the product sends.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="json">The record fields as JSON.</param>
    /// <returns>The integration event record.</returns>
    private static Record IntegrationEvent(string root, string json) => TestModel.Record(
        "integration-event", "integration-event/expense-approved", Path.Combine(root, "external-approved.yaml"), json);

    /// <summary>A reaction of one module answering the spending module event.</summary>
    /// <param name="root">The consumer folder.</param>
    /// <param name="module">The module the reaction belongs to.</param>
    /// <param name="trigger">The event identifier the reaction triggers on.</param>
    /// <returns>The reaction record.</returns>
    private static Record Reaction(string root, string module, string trigger) => TestModel.Record(
        "reaction", $"reaction/{module}.on-expense-approved", Path.Combine(root, "reaction.yaml"),
        "{\"triggeredBy\": [\"" + trigger + "\"]}");

    /// <summary>A copy of the record placed in the module, as the file reader places a record under its module folder.</summary>
    /// <param name="record">The record to place.</param>
    /// <param name="module">The module the copy belongs to.</param>
    /// <returns>The record copy in the module.</returns>
    private static Record InModule(Record record, string module) =>
        new()
        {
            Type = record.Type,
            Id = record.Id,
            Folder = record.Folder,
            Module = module,
            Title = record.Title,
            Derived = record.Derived,
            File = record.File,
            Line = record.Line,
            IsFileCanonical = record.IsFileCanonical,
            TemplateFile = record.TemplateFile,
            ExplanationFile = record.ExplanationFile,
            Explanation = record.Explanation,
            IsEntry = record.IsEntry,
            PageId = record.PageId,
            Raw = record.Raw,
        };

    /// <summary>Whether the check reports the code on the subject record.</summary>
    /// <param name="model">The model to run the check against.</param>
    /// <param name="code">The finding code to look for.</param>
    /// <param name="subject">The subject identifier the finding must name.</param>
    /// <returns>True when a finding holds the code on the subject.</returns>
    private static bool ReportsOn(ProjectModel model, string code, string subject) =>
        Checker.Check(model).Findings.Any(finding =>
            finding.Code == code && finding.Subject == subject);

    /// <summary>Whether the check reports the code with the text in its message.</summary>
    /// <param name="model">The model to run the check against.</param>
    /// <param name="code">The finding code to look for.</param>
    /// <param name="text">The text the finding message must contain.</param>
    /// <returns>True when a finding holds the code and the text.</returns>
    private static bool ReportsText(ProjectModel model, string code, string text) =>
        Checker.Check(model).Findings.Any(finding =>
            finding.Code == code && finding.Message.Contains(text, StringComparison.Ordinal));
}
