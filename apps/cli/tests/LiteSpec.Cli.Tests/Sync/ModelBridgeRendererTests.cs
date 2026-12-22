using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the model bridge lists translated contract events as reaction triggers and every declared cross-module dispatch.</summary>
public sealed class ModelBridgeRendererTests
{
    /// <summary>A reaction on a domain event also lists the module and integration events translating it, with their own visibility.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void ReactionOnDomainEventAlsoListsTranslatingContractEventsAsTriggers()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            WithModule(TestModel.Record("domain-event", "domain-event/loans.loan-returned", "loan-returned.yaml", """{"title": "Loan returned"}"""), "lending"),
            WithModule(TestModel.Record("module-event", "module-event/lending.loan-returned", "loan-returned-module.yaml", """{"title": "Loan returned", "translates": "domain-event/loans.loan-returned"}"""), "lending"),
            WithModule(TestModel.Record("integration-event", "integration-event/lending.loan-returned", "loan-returned-integration.yaml", """{"title": "Loan returned", "translates": "domain-event/loans.loan-returned"}"""), "lending"),
            WithModule(TestModel.Record("reaction", "reaction/reminders.schedule-reminder", "schedule-reminder.yaml", """{"title": "Schedule reminder", "triggeredBy": "domain-event/loans.loan-returned"}"""), "reminders"));

        var bridge = Render(model);

        var triggers = bridge.GetProperty("reactions").EnumerateArray()
            .Select(reaction => (reaction.GetProperty("triggerEventId").GetString(), reaction.GetProperty("expectedVisibility").GetString()))
            .ToList();
        Assert.Contains(("domain-event/loans.loan-returned", "domain"), triggers);
        Assert.Contains(("module-event/lending.loan-returned", "module"), triggers);
        Assert.Contains(("integration-event/lending.loan-returned", "integration"), triggers);

        var events = bridge.GetProperty("events").EnumerateArray()
            .Select(entry => (entry.GetProperty("id").GetString(), entry.GetProperty("clrType").GetString()))
            .ToList();
        Assert.Contains(("domain-event/loans.loan-returned", "LoansLoanReturnedDomainEvent"), events);
        Assert.Contains(("module-event/lending.loan-returned", "LoansLoanReturnedModuleEvent"), events);
        Assert.Contains(("integration-event/lending.loan-returned", "LoansLoanReturnedIntegrationEvent"), events);
    }

    /// <summary>A hand-written contract event type claiming the record by message contract wire name sets the bridge type name.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void HandWrittenContractEventTypeNameSetsTheBridgeTypeName()
    {
        using var temp = ModelFixture.Prepare("small");
        var handDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Contracts", "Loans", "Events");
        Directory.CreateDirectory(handDir);
        File.WriteAllText(
            Path.Combine(handDir, "LoanReturnedMessage.cs"),
            """
            using LiteBus.Messaging.Abstractions;

            namespace Library.Lending.Contracts.Loans.Events;

            /// <summary>Hand-written integration event.</summary>
            /// <implements>integration-event/lending.loan-returned</implements>
            [MessageContract("lending.loan-returned", 1)]
            public sealed record LoanReturnedMessage(System.Guid LoanId);
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            WithModule(TestModel.Record("domain-event", "domain-event/loans.loan-returned", "loan-returned.yaml", """{"title": "Loan returned"}"""), "lending"),
            WithModule(TestModel.Record("integration-event", "integration-event/lending.loan-returned", "loan-returned-integration.yaml", """{"title": "Loan returned", "translates": "domain-event/loans.loan-returned"}"""), "lending"));

        var bridge = Render(model);

        var entry = Assert.Single(
            bridge.GetProperty("events").EnumerateArray(),
            candidate => candidate.GetProperty("id").GetString() == "integration-event/lending.loan-returned");
        Assert.Equal("LoanReturnedMessage", entry.GetProperty("clrType").GetString());
    }

    /// <summary>A cross-module command whose via names the calling module or the calling use case appears in crossModuleDispatches.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void CrossModuleCommandReachedThroughViaAppearsInCrossModuleDispatches()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            WithModule(TestModel.Record("use-case", "use-case/lending.borrow-copy", "borrow-copy.yaml", """{"title": "Borrow copy", "kind": "command"}"""), "lending"),
            WithModule(TestModel.Record("use-case", "use-case/reminders.schedule-reminder", "schedule-reminder.yaml", """{"title": "Schedule reminder", "kind": "command", "via": ["module/lending"]}"""), "reminders"),
            WithModule(TestModel.Record("use-case", "use-case/tasks.send-due-notice", "send-due-notice.yaml", """{"title": "Send due notice", "kind": "command", "via": ["use-case/lending.borrow-copy"]}"""), "tasks"));

        var bridge = Render(model);

        var dispatches = DispatchesOf(bridge, "use-case/lending.borrow-copy");
        Assert.Contains("ScheduleReminderCommand", dispatches);
        Assert.Contains("SendDueNoticeCommand", dispatches);
    }

    /// <summary>Commands named by calls, sends, and top-level runs fields appear in crossModuleDispatches.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void CommandsNamedByCallsSendsAndRunsAppearInCrossModuleDispatches()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            WithModule(
                TestModel.Record(
                    "use-case",
                    "use-case/lending.borrow-copy",
                    "borrow-copy.yaml",
                    """{"title": "Borrow copy", "kind": "command", "effects": [{"calls": "use-case/tasks.send-due-notice"}], "sends": ["use-case/reminders.schedule-reminder"]}"""),
                "lending"),
            WithModule(TestModel.Record("use-case", "use-case/reminders.schedule-reminder", "schedule-reminder.yaml", """{"title": "Schedule reminder", "kind": "command"}"""), "reminders"),
            WithModule(TestModel.Record("use-case", "use-case/tasks.send-due-notice", "send-due-notice.yaml", """{"title": "Send due notice", "kind": "command"}"""), "tasks"));

        var bridge = Render(model);

        var dispatches = DispatchesOf(bridge, "use-case/lending.borrow-copy");
        Assert.Contains("SendDueNoticeCommand", dispatches);
        Assert.Contains("ScheduleReminderCommand", dispatches);
    }

    /// <summary>Renders the bridge JSON of one model and returns its root element.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The parsed bridge JSON root.</returns>
    private static JsonElement Render(ProjectModel model)
    {
        using var document = JsonDocument.Parse(ModelBridgeRenderer.RenderJson(model));

        return document.RootElement.Clone();
    }

    /// <summary>The crossModuleDispatches of one use-case entry of a rendered bridge.</summary>
    /// <param name="bridge">The parsed bridge JSON root.</param>
    /// <param name="useCaseId">The use-case identifier to read.</param>
    /// <returns>The declared cross-module dispatch message type names.</returns>
    private static List<string> DispatchesOf(JsonElement bridge, string useCaseId)
    {
        var entry = Assert.Single(
            bridge.GetProperty("useCases").EnumerateArray(),
            candidate => candidate.GetProperty("id").GetString() == useCaseId);

        return [.. entry.GetProperty("crossModuleDispatches").EnumerateArray().Select(dispatch => dispatch.GetString()!)];
    }

    /// <summary>Returns the record with its module set, as the model builder yields it from its folder.</summary>
    /// <param name="record">The hand-built record.</param>
    /// <param name="module">The module slug.</param>
    /// <returns>The record carrying the module.</returns>
    private static Record WithModule(Record record, string module) =>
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
            ExplanationFile = record.ExplanationFile,
            Explanation = record.Explanation,
            IsEntry = record.IsEntry,
            PageId = record.PageId,
            Raw = record.Raw,
        };
}
