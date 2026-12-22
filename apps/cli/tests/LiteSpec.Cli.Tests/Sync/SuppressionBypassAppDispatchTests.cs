using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the Application and Dispatch sync renderers honor suppression bypass and record suppressed audit entries for hand-written suppressors.</summary>
public sealed class SuppressionBypassAppDispatchTests
{
    /// <summary>A hand-written non-partial notification suppresses its three generated files with a suppressed audit entry, while suppression bypass renders them beside it.</summary>
    [Fact]
    public void NotificationsSuppressorIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteMessenger(temp.Path);

        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Notifications", "LoanDueReminder");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "LoanDueReminderNotification.cs"),
            "namespace Library.Lending.Application.Notifications.LoanDueReminder;\n\ninternal sealed record LoanDueReminderNotification;\n");

        var model = TestModel.Model(TestModel.Config(temp.Path), NotificationRecord(temp.Path), MailSystemRecord(temp.Path));
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "notifications", AuditSink: audit));

        Assert.Empty(suppressed.Errors);
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotification.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDeduplicationKey.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDispatcher.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "notification/lending.loan-due-reminder"
            && entry.Trigger == "non-partial-type"
            && entry.TargetPath.EndsWith("LoanDueReminderNotification.generated.cs", StringComparison.Ordinal));

        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "notifications", BypassSuppression: true));

        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotification.generated.cs", StringComparison.Ordinal));
        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDeduplicationKey.generated.cs", StringComparison.Ordinal));
        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDispatcher.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written non-partial setting accessor suppresses its generated file with a suppressed audit entry, while suppression bypass renders it beside the hand-written file.</summary>
    [Fact]
    public void SettingsAccessorSuppressorIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteSettingRecord(temp.Path);

        var settingsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Settings");
        Directory.CreateDirectory(settingsDir);
        File.WriteAllText(
            Path.Combine(settingsDir, "CustomOverriddenSettingAccessor.cs"),
            "namespace Library.Lending.Application.Settings;\n\ninternal sealed class CustomOverriddenSettingAccessor\n{\n}\n");

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "settings-accessors", AuditSink: audit));

        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("CustomOverriddenSettingAccessor.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "setting/lending.custom-overridden"
            && entry.Trigger == "non-partial-type"
            && entry.TargetPath.EndsWith("CustomOverriddenSettingAccessor.generated.cs", StringComparison.Ordinal));

        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "settings-accessors", BypassSuppression: true));

        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("CustomOverriddenSettingAccessor.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written non-partial cast type suppresses only its own generated cast file with a suppressed audit entry, while suppression bypass renders it beside the hand-written file.</summary>
    [Fact]
    public void CastSuppressorIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");

        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Http");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "CastData.cs"),
            "namespace Library.Platform.Http;\n\npublic static class CastData\n{\n}\n");

        var cast = TestModel.Record(
            "cast",
            "cast/fixture-library",
            Path.Combine(temp.Path, ".litespec", "cast.yaml"),
            """{"title": "Fixture Library Cast", "today": "2027-01-12", "timeZone": "Europe/Amsterdam"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), cast);
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cast", AuditSink: audit));

        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("CastData.generated.cs", StringComparison.Ordinal));
        Assert.Contains(suppressed.Files, file => file.AbsolutePath.EndsWith("CastFact.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.Kind == "cast"
            && entry.RecordId == "cast/fixture-library"
            && entry.Trigger == "non-partial-type"
            && entry.TargetPath.EndsWith("CastData.generated.cs", StringComparison.Ordinal));

        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "cast", BypassSuppression: true));

        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("CastData.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written context type suppresses the generated context and loader files with suppressed audit entries, while suppression bypass renders them beside it.</summary>
    [Fact]
    public void ContextSuppressorIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteHandWrittenBorrowCopyHandler(temp.Path);

        var useCaseFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy");
        Directory.CreateDirectory(useCaseFolder);
        File.WriteAllText(
            Path.Combine(useCaseFolder, "BorrowCopyContext.cs"),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;\n\ninternal sealed class BorrowCopyContext\n{\n}\n");

        var record = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "writes": ["aggregate/lending.loan"], "reads": ["aggregate/lending.copy"], "inputs": [{"name": "copyId", "meaning": "The copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}], "outputs": "none"}""");
        var loan = TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), loan, record);
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "context-loaders", AuditSink: audit));

        Assert.Empty(suppressed.Errors);
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContext.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "use-case/lending.borrow-copy"
            && entry.Trigger == "non-partial-type"
            && entry.TargetPath.EndsWith("BorrowCopyContext.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "use-case/lending.borrow-copy"
            && entry.TargetPath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));

        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "context-loaders", BypassSuppression: true));

        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContext.generated.cs", StringComparison.Ordinal));
        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>A hand-written process state type suppresses its generated state file with a suppressed audit entry while the orchestrator still generates, and suppression bypass renders the state beside it.</summary>
    [Fact]
    public void ProcessStateSuppressorIsAuditedAndBypassed()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatchSync(temp.Path);

        var dir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Processes", "FastFollowUp");
        Directory.CreateDirectory(dir);
        File.WriteAllText(
            Path.Combine(dir, "FastFollowUpProcessState.cs"),
            "namespace Library.Lending.Application.Processes.FastFollowUp;\n\ninternal sealed record FastFollowUpProcessState;\n");

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            ProcessAggregate(temp.Path, "loan", "loans", "Loans", "[\"active\", \"returned\"]"),
            ProcessAggregate(temp.Path, "hold", "holds", "Holds", "[\"active\", \"cancelled\"]"),
            ProcessAggregate(temp.Path, "copy", "copies", "Copies", "[\"available\", \"borrowed\"]"),
            BorrowedEvent(temp.Path),
            PlaceHoldCommand(temp.Path),
            ExtendLoanCommand(temp.Path),
            FastFollowUpProcess(temp.Path));
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", AuditSink: audit));

        Assert.Empty(suppressed.Errors);
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("FastFollowUpProcessState.generated.cs", StringComparison.Ordinal));
        Assert.Contains(suppressed.Files, file => file.AbsolutePath.EndsWith("FastFollowUpProcessOrchestrator.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "process/lending.fast-follow-up"
            && entry.TargetPath.EndsWith("FastFollowUpProcessState.generated.cs", StringComparison.Ordinal));

        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch", BypassSuppression: true));

        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("FastFollowUpProcessState.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>Writes the platform messenger interface the notification dispatcher needs.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void WriteMessenger(string root)
    {
        var messaging = Path.Combine(root, "apps", "api", "src", "Library.Platform", "Messaging");
        Directory.CreateDirectory(messaging);
        File.WriteAllText(
            Path.Combine(messaging, "IMessenger.cs"),
            "using System.Collections.Generic;\nusing System.Threading;\nusing System.Threading.Tasks;\n\nnamespace Library.Platform.Messaging;\n\npublic sealed record NotificationEnvelope(string TemplateKey, IReadOnlyList<string> Channels, string? ConsentRule, string Locale, string DeduplicationKey, IReadOnlyList<string> Audience, IReadOnlyDictionary<string, string> Parameters);\n\npublic interface IMessenger\n{\n    Task SendAsync(NotificationEnvelope envelope, CancellationToken cancellationToken = default);\n}\n");
    }

    /// <summary>The loan due reminder notification record.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The notification record.</returns>
    private static Record NotificationRecord(string root) => TestModel.Record(
        "notification",
        "notification/lending.loan-due-reminder",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "notifications", "loan-due-reminder", "loan-due-reminder.yaml"),
        """{"title": "Loan due reminder", "summary": "The reader hears that a loan is due soon.", "template": "loan-due-reminder-reader", "audience": ["actor/reader"], "channels": ["email", "sms"], "via": "external-system/mail", "consentRule": "rule/lending.reader-consent", "frequency": "once", "deduplicationKey": "loan-due-{loanId}-{dueDate}", "parameters": ["loanId", "dueDate", "amount", "overdue", "window", "borrowerName", "copyCount", "reminderAt"], "typedParameters": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "dueDate", "type": "date", "required": true}, {"name": "amount", "type": "money", "required": true}, {"name": "overdue", "type": "boolean", "required": true}, {"name": "window", "type": "duration", "required": true}, {"name": "borrowerName", "type": "text", "required": true}, {"name": "copyCount", "type": "integer", "required": false}, {"name": "reminderAt", "type": "date-time", "required": true}], "locale": "en"}""");

    /// <summary>The mail external system record the notification sends via.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The external system record.</returns>
    private static Record MailSystemRecord(string root) => TestModel.Record(
        "external-system",
        "external-system/mail",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "external-systems", "mail", "mail.yaml"),
        """{"summary": "Sends the mail.", "vendor": "Fixture mail", "represents": "actor/reader"}""");

    /// <summary>Writes one text setting record the settings-accessors collect reads.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void WriteSettingRecord(string root)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "settings", "custom-overridden");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "custom-overridden.yaml"),
            "type: setting\nid: setting/lending.custom-overridden\ntitle: Custom overridden\nvalue:\n  type: text\n  default: hello\nsetBy: product\n");
    }

    /// <summary>Deletes the hand-written BorrowCopy command handler the small fixture holds, so the context suppressor alone drives the skip.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeleteHandWrittenBorrowCopyHandler(string root)
    {
        var path = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs");

        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>One borrow-copy use case record under the loans aggregate, holding the JSON fields as written.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The use case record.</returns>
    private static Record BorrowCopyRecord(string root, string json) => TestModel.Record(
        "use-case",
        "use-case/lending.borrow-copy",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"),
        json);

    /// <summary>Appends the reaction-dispatch sync target to the fixture generate block.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void EnableReactionDispatchSync(string root)
    {
        var fixtureEvents = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events");

        if (Directory.Exists(fixtureEvents))
        {
            Directory.Delete(fixtureEvents, recursive: true);
        }

        SyncCommandTests.AppendGenerate(
            root,
            "sync:\n"
            + "- kind: reaction-dispatch\n"
            + "  stack: dotnet\n"
            + "  path: apps/api/src/Modules/Library.{Module}\n"
            + "  namespace: Library.{Module}\n");
    }

    /// <summary>One lending aggregate record for the process fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="name">The aggregate name in kebab-case.</param>
    /// <param name="folder">The aggregate folder name.</param>
    /// <param name="title">The aggregate title.</param>
    /// <param name="states">The states JSON array text.</param>
    /// <returns>The aggregate record.</returns>
    private static Record ProcessAggregate(string root, string name, string folder, string title, string states) => TestModel.Record(
        "aggregate",
        $"aggregate/lending.{name}",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", folder, $"{folder}.yaml"),
        $"{{\"title\": \"{title}\", \"states\": {states}}}");

    /// <summary>The loan borrowed domain event record.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The domain event record.</returns>
    private static Record BorrowedEvent(string root) => TestModel.Record(
        "domain-event",
        "domain-event/loan.loan-borrowed",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
        """{"title": "Loan Borrowed", "fields": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");

    /// <summary>The place hold command record.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The use case record.</returns>
    private static Record PlaceHoldCommand(string root) => TestModel.Record(
        "use-case",
        "use-case/lending.place-hold",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "holds", "use-cases", "place-hold", "place-hold.yaml"),
        """{"title": "Place Hold", "kind": "command", "inputs": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}]}""");

    /// <summary>The extend loan command record.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The use case record.</returns>
    private static Record ExtendLoanCommand(string root) => TestModel.Record(
        "use-case",
        "use-case/lending.extend-loan",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
        """{"title": "Extend Loan", "kind": "command", "inputs": [{"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "meaning": "Loan."}], "idempotency": {"mode": "key", "key": "saga-ext:{loanId}"}}""");

    /// <summary>The fast follow up process record.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The process record.</returns>
    private static Record FastFollowUpProcess(string root) => TestModel.Record(
        "process",
        "process/lending.fast-follow-up",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "processes", "fast-follow-up", "fast-follow-up.yaml"),
        """{"title": "Fast Follow Up", "triggeredBy": "domain-event/loan.loan-borrowed", "correlationKey": "loanId", "correlationIncludesTenant": false, "participants": ["module/lending"], "steps": [{"id": "place-hold", "runs": "use-case/lending.place-hold"}], "completesWith": {"runs": "use-case/lending.extend-loan"}}""");
}
