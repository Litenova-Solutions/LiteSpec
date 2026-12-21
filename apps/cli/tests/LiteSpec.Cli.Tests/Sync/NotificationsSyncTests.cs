using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes the typed notification, its deduplication key builder, its dispatcher, the module registry and the journal assertions the records determine.</summary>
public sealed class NotificationsSyncTests
{
    /// <summary>The declared parameter names of the loan due reminder fixture.</summary>
    const string DefaultParameters = "[\"loanId\",\"dueDate\",\"amount\",\"overdue\",\"window\",\"borrowerName\",\"copyCount\",\"reminderAt\"]";

    /// <summary>The typed parameters of the loan due reminder fixture, in declaration order.</summary>
    const string DefaultTypedParameters = "[{\"name\":\"loanId\",\"type\":\"id\",\"identifies\":\"aggregate/lending.loan\",\"required\":true},{\"name\":\"dueDate\",\"type\":\"date\",\"required\":true},{\"name\":\"amount\",\"type\":\"money\",\"required\":true},{\"name\":\"overdue\",\"type\":\"boolean\",\"required\":true},{\"name\":\"window\",\"type\":\"duration\",\"required\":true},{\"name\":\"borrowerName\",\"type\":\"text\",\"required\":true},{\"name\":\"copyCount\",\"type\":\"integer\",\"required\":false},{\"name\":\"reminderAt\",\"type\":\"date-time\",\"required\":true}]";

    /// <summary>The notification specification the direct renderer tests render.</summary>
    /// <returns>The loan due reminder specification.</returns>
    static NotificationsRenderer.NotificationSpec DirectSpec() => new(
        "notification/lending.loan-due-reminder",
        "loan-due-reminder",
        "The reader hears that a loan is due soon.",
        [
            new("loanId", "id", "LoanId", "aggregate/lending.loan", true, "LoanId"),
            new("dueDate", "date", "DateOnly", null, true, "DueDate"),
            new("amount", "money", "Money", null, true, "Amount"),
            new("overdue", "boolean", "bool", null, true, "Overdue"),
            new("window", "duration", "TimeSpan", null, true, "Window"),
            new("borrowerName", "text", "string", null, true, "BorrowerName"),
            new("copyCount", "integer", "int?", null, false, "CopyCount"),
            new("reminderAt", "date-time", "DateTimeOffset", null, true, "ReminderAt"),
        ],
        "ReaderId",
        "en",
        "loan-due-reminder-reader",
        ["email", "sms"],
        "rule/lending.reader-consent",
        "loan-due-{loanId}-{dueDate}");

    /// <summary>The notification renders as a sealed class in typed parameter order with documented init properties, its implements mark, and no template-values method of its own.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NotificationRendersSealedClassWithImplementsMark()
    {
        var text = NotificationsRenderer.RenderNotificationDotnet(
            DirectSpec(),
            "Library.Lending.Application.Notifications.LoanDueReminder");

        Assert.Contains("namespace Library.Lending.Application.Notifications.LoanDueReminder;", text);
        Assert.Contains("/// <summary>The reader hears that a loan is due soon.</summary>", text);
        Assert.Contains("/// <implements>notification/lending.loan-due-reminder</implements>", text);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", text);
        Assert.Contains(
            "internal sealed class LoanDueReminderNotification\n"
            + "{\n"
            + "    /// <summary>Creates a new <see cref=\"LoanDueReminderNotification\"/>.</summary>\n"
            + "    /// <param name=\"loanId\">The loan id.</param>\n"
            + "    /// <param name=\"dueDate\">The due date.</param>\n"
            + "    /// <param name=\"amount\">The amount.</param>\n"
            + "    /// <param name=\"overdue\">The overdue.</param>\n"
            + "    /// <param name=\"window\">The window.</param>\n"
            + "    /// <param name=\"borrowerName\">The borrower name.</param>\n"
            + "    /// <param name=\"copyCount\">The copy count.</param>\n"
            + "    /// <param name=\"reminderAt\">The reminder at.</param>\n"
            + "    /// <param name=\"audience\">The audience actors the notification is sent to.</param>\n"
            + "    /// <param name=\"locale\">The locale the notification template renders in.</param>\n"
            + "    public LoanDueReminderNotification(\n"
            + "        LoanId loanId,\n"
            + "        DateOnly dueDate,\n"
            + "        Money amount,\n"
            + "        bool overdue,\n"
            + "        TimeSpan window,\n"
            + "        string borrowerName,\n"
            + "        int? copyCount,\n"
            + "        DateTimeOffset reminderAt,\n"
            + "        IReadOnlyList<ReaderId> audience,\n"
            + "        string locale)\n",
            text);
        Assert.Contains("    public LoanId LoanId { get; init; }", text);
        Assert.Contains("    public IReadOnlyList<ReaderId> Audience { get; init; }", text);
        Assert.Contains("    public string Locale { get; init; }", text);
        Assert.DoesNotContain("ToTemplateValues", text);
        Assert.DoesNotContain("sealed record", text);
        Assert.DoesNotContain("Reflection", text);
        Assert.DoesNotContain("GetProperty", text);
        Assert.DoesNotContain("GetValue(", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>The deduplication key builder interpolates each validated placeholder through the same per-type formatter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DeduplicationKeyOfInterpolatesFormattedValues()
    {
        var text = NotificationsRenderer.RenderDeduplicationKeyDotnet(
            DirectSpec(),
            "Library.Lending.Application.Notifications.LoanDueReminder");

        Assert.Contains("internal static class LoanDueReminderNotificationDeduplicationKey", text);
        Assert.Contains("/// <implements>notification/lending.loan-due-reminder</implements>", text);
        Assert.Contains("public static string Of(LoanDueReminderNotification notification) =>", text);
        Assert.Contains(
            "$\"loan-due-{notification.LoanId.Value.ToString()}-{notification.DueDate.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture)}\";",
            text);
        Assert.DoesNotContain("Reflection", text);
    }

    /// <summary>The dispatcher injects the messenger, formats the template values without reflection, and sends the literal envelope with no suppression hook.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DispatcherRendersEnvelopeWithoutSuppressionHook()
    {
        var text = NotificationsRenderer.RenderDispatcherDotnet(
            DirectSpec(),
            "Library.Lending.Application.Notifications.LoanDueReminder",
            "Library",
            "IMessenger");

        Assert.Contains("using Library.Platform.Messaging;", text);
        Assert.Contains("using System.Collections.Generic;", text);
        Assert.Contains("using System.Globalization;", text);
        Assert.Contains("internal sealed class LoanDueReminderNotificationDispatcher", text);
        Assert.Contains("/// <implements>notification/lending.loan-due-reminder</implements>", text);
        Assert.Contains("private readonly IMessenger _messenger;", text);
        Assert.Contains("internal LoanDueReminderNotificationDispatcher(IMessenger messenger)", text);
        Assert.DoesNotContain("IsSuppressed", text);
        Assert.DoesNotContain("partial void", text);
        Assert.DoesNotContain("partial class", text);
        Assert.Contains("TemplateKey: \"loan-due-reminder-reader\",", text);
        Assert.Contains("Channels: new[] { \"email\", \"sms\" },", text);
        Assert.Contains("ConsentRule: \"rule/lending.reader-consent\",", text);
        Assert.Contains("Locale: \"en\",", text);
        Assert.Contains("DeduplicationKey: LoanDueReminderNotificationDeduplicationKey.Of(notification),", text);
        Assert.Contains("Audience: notification.Audience.Select(audience => audience.Value.ToString()).ToArray(),", text);
        Assert.Contains("Parameters: ToTemplateValues(notification));", text);
        Assert.DoesNotContain("notification.ToTemplateValues()", text);
        Assert.Contains("internal static IReadOnlyDictionary<string, string> ToTemplateValues(LoanDueReminderNotification notification) =>", text);
        Assert.Contains("[\"loanId\"] = notification.LoanId.Value.ToString(),", text);
        Assert.Contains("[\"dueDate\"] = notification.DueDate.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture),", text);
        Assert.Contains("[\"amount\"] = notification.Amount.ToString(),", text);
        Assert.Contains("[\"overdue\"] = notification.Overdue ? \"true\" : \"false\",", text);
        Assert.Contains("[\"window\"] = notification.Window.Ticks.ToString(CultureInfo.InvariantCulture),", text);
        Assert.Contains("[\"borrowerName\"] = notification.BorrowerName,", text);
        Assert.Contains("[\"copyCount\"] = notification.CopyCount?.ToString(CultureInfo.InvariantCulture) ?? \"\",", text);
        Assert.Contains("[\"reminderAt\"] = notification.ReminderAt.ToString(\"O\", CultureInfo.InvariantCulture)", text);
        Assert.Contains("await _messenger.SendAsync(envelope, cancellationToken).ConfigureAwait(false);", text);
        Assert.DoesNotContain("partial Task", text);
    }

    /// <summary>The deduplication key builder without <c>Of</c> carries no usings, and the dispatcher without <c>SendAsync</c> carries only the messenger using.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderersTrimUsingsOfEmptyBodies()
    {
        var deduplication = NotificationsRenderer.RenderDeduplicationKeyDotnet(
            DirectSpec(),
            "Library.Lending.Application.Notifications.LoanDueReminder",
            includeOf: false);

        Assert.DoesNotContain("using System.Globalization;", deduplication);
        Assert.DoesNotContain("using System.Linq;", deduplication);
        Assert.Contains("/// <implements>notification/lending.loan-due-reminder</implements>", deduplication);
        var dispatcher = NotificationsRenderer.RenderDispatcherDotnet(
            DirectSpec(),
            "Library.Lending.Application.Notifications.LoanDueReminder",
            "Library",
            "IMessenger",
            includeSendAsync: false);

        Assert.DoesNotContain("using System;", dispatcher);
        Assert.DoesNotContain("using System.Collections.Generic;", dispatcher);
        Assert.DoesNotContain("using System.Globalization;", dispatcher);
        Assert.DoesNotContain("using System.Linq;", dispatcher);
        Assert.DoesNotContain("using System.Threading;", dispatcher);
        Assert.DoesNotContain("using System.Threading.Tasks;", dispatcher);
        Assert.DoesNotContain("NotificationEnvelope", dispatcher);
        Assert.Contains("using Library.Platform.Messaging;", dispatcher);
        Assert.Contains("private readonly IMessenger _messenger;", dispatcher);
    }

    /// <summary>The notification type name appends <c>Notification</c> once when the notification name already ends with it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TypeNameOfAppendsNotificationOnce()
    {
        Assert.Equal("LoanDueReminderNotification", NotificationsRenderer.TypeNameOf("loan-due-reminder"));
        Assert.Equal("LoanNotification", NotificationsRenderer.TypeNameOf("loan-notification"));
    }

    /// <summary>The journal assertions render the three structured assertions over captured envelopes.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void JournalAssertionsRenderStructuredChecks()
    {
        var text = NotificationsRenderer.RenderJournalAssertionsDotnet(
            "Library.Lending.Application.Notifications",
            "Library");

        Assert.Contains("internal static class NotificationJournalAssertions", text);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", text);
        Assert.Contains("public static void AssertSentExactlyOnce(IReadOnlyList<NotificationEnvelope> sent, string templateKey, string deduplicationKey)", text);
        Assert.Contains("public static void AssertNotSent(IReadOnlyList<NotificationEnvelope> sent, string templateKey)", text);
        Assert.Contains("public static void AssertParameter(IReadOnlyList<NotificationEnvelope> sent, string templateKey, string deduplicationKey, string parameterKey, string expectedValue)", text);
        Assert.Contains("envelope.Parameters.TryGetValue(parameterKey, out var actual)", text);
        Assert.Contains("throw new InvalidOperationException", text);
    }

    /// <summary>The expected-template type renders as one standalone sealed class in the module Notifications namespace, with no nested type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExpectedTemplateRendersStandaloneClass()
    {
        var text = NotificationsRenderer.RenderExpectedTemplateDotnet("Library.Lending.Application.Notifications");

        Assert.Contains("using System.Collections.Generic;", text);
        Assert.Contains("namespace Library.Lending.Application.Notifications;", text);
        Assert.Contains(
            "internal sealed class NotificationExpectedTemplate\n"
            + "{\n"
            + "    /// <summary>Creates a new <see cref=\"NotificationExpectedTemplate\"/>.</summary>\n"
            + "    /// <param name=\"templateKey\">The declared template key.</param>\n"
            + "    /// <param name=\"requiredParameters\">The required parameter names.</param>\n"
            + "    /// <param name=\"channels\">The delivery channels.</param>\n"
            + "    public NotificationExpectedTemplate(\n"
            + "        string templateKey,\n"
            + "        IReadOnlyList<string> requiredParameters,\n"
            + "        IReadOnlyList<string> channels)\n",
            text);
        Assert.Contains("    public string TemplateKey { get; init; }", text);
        Assert.Contains("    public IReadOnlyList<string> RequiredParameters { get; init; }", text);
        Assert.Contains("    public IReadOnlyList<string> Channels { get; init; }", text);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", text);
        Assert.DoesNotContain("sealed record", text);
        Assert.DoesNotContain("static class", text);
        Assert.EndsWith("}\n", text);
    }

    /// <summary>The sync plan collects the three notification files, the module registry and the journal assertions for one notification.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanEmitsNotificationFilesRegistryAndJournal()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(temp.Path, withMessenger: true, Notification(temp.Path, NotificationJson()), MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        var notification = FileOf(plan, "LoanDueReminderNotification.generated.cs");
        Assert.EndsWith(
            Path.Combine("Application", "Notifications", "LoanDueReminder", "LoanDueReminderNotification.generated.cs"),
            notification.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Application.Notifications.LoanDueReminder;", notification.Content);
        Assert.Contains("internal sealed class LoanDueReminderNotification\n{", notification.Content);
        Assert.Contains("/// <implements>notification/lending.loan-due-reminder</implements>", notification.Content);
        Assert.DoesNotContain("sealed record LoanDueReminderNotification", notification.Content);
        Assert.NotNull(FileOf(plan, "LoanDueReminderNotificationDeduplicationKey.generated.cs"));
        var dispatcher = FileOf(plan, "LoanDueReminderNotificationDispatcher.generated.cs");
        Assert.Contains("internal sealed class LoanDueReminderNotificationDispatcher", dispatcher.Content);
        Assert.DoesNotContain("partial class", dispatcher.Content);
        Assert.Contains("TemplateKey: \"loan-due-reminder-reader\",", dispatcher.Content);
        Assert.Contains("Parameters: ToTemplateValues(notification));", dispatcher.Content);

        var registry = FileOf(plan, "NotificationRegistry.generated.cs");
        Assert.EndsWith(
            Path.Combine("Application", "Notifications", "NotificationRegistry.generated.cs"),
            registry.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Application.Notifications;", registry.Content);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", registry.Content);
        Assert.Contains(
            "new(\"loan-due-reminder-reader\", [\"loanId\", \"dueDate\", \"amount\", \"overdue\", \"window\", \"borrowerName\", \"reminderAt\"], [\"email\", \"sms\"]),",
            registry.Content);
        Assert.Contains("internal static IReadOnlyList<string> SmsKindTemplateKeys", registry.Content);
        Assert.Contains("\"loan-due-reminder-reader\",", registry.Content);
        Assert.Contains("internal static IReadOnlyList<NotificationExpectedTemplate> ExpectedTemplates", registry.Content);
        Assert.DoesNotContain("record ExpectedTemplate(", registry.Content);

        var expectedTemplate = FileOf(plan, "NotificationExpectedTemplate.generated.cs");
        Assert.EndsWith(
            Path.Combine("Application", "Notifications", "NotificationExpectedTemplate.generated.cs"),
            expectedTemplate.AbsolutePath);
        Assert.Contains("namespace Library.Lending.Application.Notifications;", expectedTemplate.Content);
        Assert.Contains("internal sealed class NotificationExpectedTemplate\n{", expectedTemplate.Content);
        Assert.Contains("    public string TemplateKey { get; init; }", expectedTemplate.Content);
        Assert.DoesNotContain("sealed record NotificationExpectedTemplate", expectedTemplate.Content);
        Assert.DoesNotContain("static class", expectedTemplate.Content);

        var journal = FileOf(plan, "NotificationJournalAssertions.generated.cs");
        Assert.Contains("internal static class NotificationJournalAssertions", journal.Content);
        Assert.Contains("public static void AssertParameter", journal.Content);
    }

    /// <summary>Journal assertions are always derived and emitted; the registry renders an empty sms list when no channel is sms.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanAlwaysEmitsJournalAssertions()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson(channels: "[\"email\"]")),
            MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("NotificationJournalAssertions.generated.cs", StringComparison.Ordinal));
        var registry = FileOf(plan, "NotificationRegistry.generated.cs");
        Assert.Contains("SmsKindTemplateKeys { get; } = [];", registry.Content);
    }

    /// <summary>A notification without typed parameters reports an error and emits nothing for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsAbsentTypedParameters()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(temp.Path, withMessenger: true, Notification(temp.Path, NotificationJson(typedParameters: "")), MailSystem(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("typedParameters", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
    }

    /// <summary>A notification whose typed parameter names diverge from parameters reports an error and emits nothing for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsDivergingParameterNames()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson(parameters: "[\"loanId\",\"dueDate\"]")),
            MailSystem(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("diverge from parameters", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
    }

    /// <summary>A deduplication placeholder naming no parameter reports an error and emits nothing for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsUnknownDeduplicationPlaceholder()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson(deduplicationKey: "loan-due-{shelfId}")),
            MailSystem(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("shelfId", StringComparison.Ordinal) && error.Contains("names no typed parameter", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
    }

    /// <summary>A deduplication placeholder naming an optional parameter reports an error and emits nothing for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsOptionalDeduplicationPlaceholder()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson(deduplicationKey: "loan-due-{copyCount}")),
            MailSystem(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("copyCount", StringComparison.Ordinal) && error.Contains("optional parameter", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
    }

    /// <summary>A notification with neither a template key nor a kebab-case template reports an error and emits nothing for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsMissingTemplateKey()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson(template: "\"template\":\"Loan Due Reminder\",")),
            MailSystem(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("templateKey", StringComparison.Ordinal) && error.Contains("kebab-case template", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
    }

    /// <summary>A notification whose via names no external system record reports an error and emits nothing for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsUnknownViaSystem()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson(via: "external-system/pigeon")),
            MailSystem(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("external-system/pigeon", StringComparison.Ordinal) && error.Contains("names no external-system record", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
    }

    /// <summary>A notification audience mixing two actor types reports an error and emits nothing for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsMixedAudienceActors()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson(audience: "[\"actor/reader\",\"actor/librarian\"]")),
            MailSystem(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("mixes incompatible actor types", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
    }

    /// <summary>A missing messenger interface still emits the notification and key builder, reports one error naming it, and emits no dispatcher.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsMissingMessengerButEmitsPayloadAndKey()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(temp.Path, withMessenger: false, Notification(temp.Path, NotificationJson()), MailSystem(temp.Path));

        var error = Assert.Single(plan.Errors);
        Assert.Contains("messengerInterface", error);
        Assert.Contains("IMessenger", error);
        Assert.NotNull(FileOf(plan, "LoanDueReminderNotification.generated.cs"));
        Assert.NotNull(FileOf(plan, "LoanDueReminderNotificationDeduplicationKey.generated.cs"));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDispatcher.generated.cs", StringComparison.Ordinal));
        Assert.NotNull(FileOf(plan, "NotificationRegistry.generated.cs"));
    }

    /// <summary>A non-partial hand-written notification suppresses its three generated files silently.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NonPartialHandWrittenNotificationSuppressesGeneratedFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Notifications", "LoanDueReminder");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "LoanDueReminderNotification.cs"),
            "namespace Library.Lending.Application.Notifications.LoanDueReminder;\n\ninternal sealed record LoanDueReminderNotification;\n");

        var plan = PlanFor(temp.Path, withMessenger: true, Notification(temp.Path, NotificationJson()), MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
        Assert.NotNull(FileOf(plan, "NotificationRegistry.generated.cs"));
    }

    /// <summary>Hand-written key builder and dispatcher types suppress their sealed generated files; the notification class still generates.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenCompanionsSuppressKeyAndDispatcherFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Notifications", "LoanDueReminder");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "LoanDueReminderNotificationDeduplicationKey.cs"),
            "namespace Library.Lending.Application.Notifications.LoanDueReminder;\n\ninternal static partial class LoanDueReminderNotificationDeduplicationKey\n{\n    public static string Of(LoanDueReminderNotification notification) => \"hand-written\";\n}\n");
        File.WriteAllText(
            Path.Combine(folder, "LoanDueReminderNotificationDispatcher.cs"),
            "namespace Library.Lending.Application.Notifications.LoanDueReminder;\n\ninternal sealed partial class LoanDueReminderNotificationDispatcher\n{\n    internal System.Threading.Tasks.Task SendAsync(LoanDueReminderNotification notification, System.Threading.CancellationToken cancellationToken = default) => System.Threading.Tasks.Task.CompletedTask;\n}\n");

        var plan = PlanFor(temp.Path, withMessenger: true, Notification(temp.Path, NotificationJson()), MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDeduplicationKey.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDispatcher.generated.cs", StringComparison.Ordinal));
        Assert.NotNull(FileOf(plan, "LoanDueReminderNotification.generated.cs"));
    }

    /// <summary>Hand-written key builder and dispatcher types in differently named sibling files suppress their sealed generated files.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenSiblingCompanionsSuppressKeyAndDispatcherFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Notifications", "LoanDueReminder");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "CustomKeyOverrides.cs"),
            "namespace Library.Lending.Application.Notifications.LoanDueReminder;\n\ninternal static partial class LoanDueReminderNotificationDeduplicationKey\n{\n    public static string Of(LoanDueReminderNotification notification) => \"sibling-hand-written\";\n}\n");
        File.WriteAllText(
            Path.Combine(folder, "CustomDispatcherOverrides.cs"),
            "namespace Library.Lending.Application.Notifications.LoanDueReminder;\n\ninternal sealed partial class LoanDueReminderNotificationDispatcher\n{\n    internal System.Threading.Tasks.Task SendAsync(LoanDueReminderNotification notification, System.Threading.CancellationToken cancellationToken = default) => System.Threading.Tasks.Task.CompletedTask;\n}\n");

        var plan = PlanFor(temp.Path, withMessenger: true, Notification(temp.Path, NotificationJson()), MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDeduplicationKey.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("LoanDueReminderNotificationDispatcher.generated.cs", StringComparison.Ordinal));
        Assert.NotNull(FileOf(plan, "LoanDueReminderNotification.generated.cs"));
    }

    /// <summary>A hand-written expected-template type in the module Notifications folder suppresses only its standalone generated file; the registry and the notification still generate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenExpectedTemplateSuppressesStandaloneFileOnly()
    {
        using var temp = ModelFixture.Prepare("small");
        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Notifications");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "NotificationExpectedTemplate.cs"),
            "namespace Library.Lending.Application.Notifications;\n\ninternal sealed record NotificationExpectedTemplate(string TemplateKey, System.Collections.Generic.IReadOnlyList<string> RequiredParameters, System.Collections.Generic.IReadOnlyList<string> Channels);\n");

        var plan = PlanFor(temp.Path, withMessenger: true, Notification(temp.Path, NotificationJson()), MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("NotificationExpectedTemplate.generated.cs", StringComparison.Ordinal));
        Assert.NotNull(FileOf(plan, "NotificationRegistry.generated.cs"));
        Assert.NotNull(FileOf(plan, "LoanDueReminderNotification.generated.cs"));
    }

    /// <summary>A zero-parameter notification with empty parameters and typedParameters emits a class carrying only Audience and Locale.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanEmitsZeroParameterNotificationWithAudienceAndLocaleOnly()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson(typedParameters: "[]", parameters: "[]", deduplicationKey: "loan-due-digest")),
            MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        var notification = FileOf(plan, "LoanDueReminderNotification.generated.cs");
        Assert.Contains(
            "internal sealed class LoanDueReminderNotification\n"
            + "{\n"
            + "    /// <summary>Creates a new <see cref=\"LoanDueReminderNotification\"/>.</summary>\n"
            + "    /// <param name=\"audience\">The audience actors the notification is sent to.</param>\n"
            + "    /// <param name=\"locale\">The locale the notification template renders in.</param>\n"
            + "    public LoanDueReminderNotification(\n"
            + "        IReadOnlyList<string> audience,\n"
            + "        string locale)\n",
            notification.Content);
        Assert.DoesNotContain("using Library.Kernel.Values;", notification.Content);
        Assert.DoesNotContain("ToTemplateValues", notification.Content);
        var dispatcher = FileOf(plan, "LoanDueReminderNotificationDispatcher.generated.cs");
        Assert.Contains("internal static IReadOnlyDictionary<string, string> ToTemplateValues(LoanDueReminderNotification notification) => new Dictionary<string, string>();", dispatcher.Content);
        Assert.Contains("Parameters: ToTemplateValues(notification));", dispatcher.Content);

        var key = FileOf(plan, "LoanDueReminderNotificationDeduplicationKey.generated.cs");
        Assert.Contains("$\"loan-due-digest\";", key.Content);

        var registry = FileOf(plan, "NotificationRegistry.generated.cs");
        Assert.Contains("new(\"loan-due-reminder-reader\", [], [\"email\", \"sms\"]),", registry.Content);
    }

    /// <summary>A notification whose typed parameter names diverge from message.parameters reports an error and emits nothing for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanReportsDivergingMessageParameterNames()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(
                temp.Path,
                NotificationJson(message: "\"message\":{\"templateKey\":\"custom-loan-key\",\"parameters\":[\"loanId\",\"dueDate\"]},")),
            MailSystem(temp.Path));

        Assert.Contains(plan.Errors, error => error.Contains("diverge from message.parameters", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("LoanDueReminder", StringComparison.Ordinal));
    }

    /// <summary>Decimal parameters format with invariant culture in the dispatcher template values and deduplication keys.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NotificationFormatsDecimalWithInvariantCulture()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(
                temp.Path,
                NotificationJson(
                    typedParameters: "[{\"name\":\"feeRate\",\"type\":\"decimal\",\"required\":true},{\"name\":\"optionalDiscount\",\"type\":\"decimal\",\"required\":false}]",
                    parameters: "[\"feeRate\",\"optionalDiscount\"]",
                    deduplicationKey: "loan-due-{feeRate}")),
            MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        var notification = FileOf(plan, "LoanDueReminderNotification.generated.cs");
        Assert.DoesNotContain("using System.Globalization;", notification.Content);
        Assert.Contains("decimal feeRate,", notification.Content);
        Assert.Contains("decimal? optionalDiscount,", notification.Content);
        Assert.DoesNotContain("ToTemplateValues", notification.Content);

        var dispatcher = FileOf(plan, "LoanDueReminderNotificationDispatcher.generated.cs");
        Assert.Contains("using System.Globalization;", dispatcher.Content);
        Assert.Contains("[\"feeRate\"] = notification.FeeRate.ToString(CultureInfo.InvariantCulture),", dispatcher.Content);
        Assert.Contains("[\"optionalDiscount\"] = notification.OptionalDiscount?.ToString(CultureInfo.InvariantCulture) ?? \"\"", dispatcher.Content);

        var key = FileOf(plan, "LoanDueReminderNotificationDeduplicationKey.generated.cs");
        Assert.Contains("using System.Globalization;", key.Content);
        Assert.Contains("$\"loan-due-{notification.FeeRate.ToString(CultureInfo.InvariantCulture)}\";", key.Content);
    }

    /// <summary>List parameters format their items in order and join with commas in the dispatcher template values.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NotificationFormatsListParametersInToTemplateValues()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(
                temp.Path,
                NotificationJson(
                    typedParameters: "[{\"name\":\"copyNumbers\",\"type\":\"list\",\"items\":{\"type\":\"integer\"},\"required\":true},{\"name\":\"optionalTags\",\"type\":\"list\",\"items\":{\"type\":\"text\"},\"required\":false}]",
                    parameters: "[\"copyNumbers\",\"optionalTags\"]",
                    deduplicationKey: "loan-due-{copyNumbers}")),
            MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        var notification = FileOf(plan, "LoanDueReminderNotification.generated.cs");
        Assert.DoesNotContain("using System.Globalization;", notification.Content);
        Assert.Contains("IReadOnlyList<int> copyNumbers,", notification.Content);
        Assert.Contains("IReadOnlyList<string>? optionalTags,", notification.Content);
        Assert.DoesNotContain("ToTemplateValues", notification.Content);

        var dispatcher = FileOf(plan, "LoanDueReminderNotificationDispatcher.generated.cs");
        Assert.Contains("using System.Globalization;", dispatcher.Content);
        Assert.Contains("using System.Linq;", dispatcher.Content);
        Assert.Contains("[\"copyNumbers\"] = string.Join(\",\", notification.CopyNumbers.Select(item => item.ToString(CultureInfo.InvariantCulture))),", dispatcher.Content);
        Assert.Contains("[\"optionalTags\"] = notification.OptionalTags is null ? \"\" : string.Join(\",\", notification.OptionalTags.Select(item => item))", dispatcher.Content);
    }

    /// <summary>The generated dispatcher injects the platform <c>IMessenger</c>.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanInjectsDefaultMessengerInterface()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(temp.Path, NotificationJson()),
            MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        var dispatcher = FileOf(plan, "LoanDueReminderNotificationDispatcher.generated.cs");
        Assert.Contains("using Library.Platform.Messaging;", dispatcher.Content);
        Assert.Contains("private readonly IMessenger _messenger;", dispatcher.Content);
        Assert.Contains("internal LoanDueReminderNotificationDispatcher(IMessenger messenger)", dispatcher.Content);
        Assert.DoesNotContain("IProductMessenger", dispatcher.Content);
    }

    /// <summary>A declared message template key wins over the kebab-case template key in the dispatcher and the registry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MessageTemplateKeyWinsOverTemplate()
    {
        using var temp = ModelFixture.Prepare("small");
        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            Notification(
                temp.Path,
                NotificationJson(message: "\"message\":{\"templateKey\":\"custom-loan-key\",\"parameters\":" + DefaultParameters + "},")),
            MailSystem(temp.Path));

        Assert.Empty(plan.Errors);
        var dispatcher = FileOf(plan, "LoanDueReminderNotificationDispatcher.generated.cs");
        Assert.Contains("TemplateKey: \"custom-loan-key\",", dispatcher.Content);
        var registry = FileOf(plan, "NotificationRegistry.generated.cs");
        Assert.Contains("new(\"custom-loan-key\"", registry.Content);
    }

    /// <summary>An actor typed ID declared in Kernel or a referenced module Contracts namespace is resolved with its exact type and using; an absent or inaccessible actor typed ID falls back to string.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ActorTypedIdResolvesFromKernelOrContractsAndFallsBackToString()
    {
        using var temp = ModelFixture.Prepare("small");
        var kernelValues = Path.Combine(temp.Path, "apps", "api", "src", "Library.Kernel", "Values");
        Directory.CreateDirectory(kernelValues);
        File.WriteAllText(
            Path.Combine(kernelValues, "ReaderId.cs"),
            "using System;\n\nnamespace Library.Kernel.Values;\n\npublic readonly record struct ReaderId(Guid Value);\n");

        var orgContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Organizations.Contracts", "Organizers", "Identifiers");
        Directory.CreateDirectory(orgContractsDir);
        File.WriteAllText(
            Path.Combine(orgContractsDir, "OrganizerId.cs"),
            "using System;\n\nnamespace Library.Organizations.Contracts.Organizers.Identifiers;\n\npublic readonly record struct OrganizerId(Guid Value);\n");
        File.WriteAllText(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Organizations.Contracts", "Library.Organizations.Contracts.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");

        var lendingProjectDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending");
        Directory.CreateDirectory(lendingProjectDir);
        File.WriteAllText(
            Path.Combine(lendingProjectDir, "Library.Lending.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <ProjectReference Include=\"../Library.Organizations.Contracts/Library.Organizations.Contracts.csproj\" />\n  </ItemGroup>\n</Project>\n");

        var unreferencedContractsDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Billing.Contracts", "Sponsors", "Identifiers");
        Directory.CreateDirectory(unreferencedContractsDir);
        File.WriteAllText(
            Path.Combine(unreferencedContractsDir, "SponsorId.cs"),
            "using System;\n\nnamespace Library.Billing.Contracts.Sponsors.Identifiers;\n\npublic readonly record struct SponsorId(Guid Value);\n");
        File.WriteAllText(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Billing.Contracts", "Library.Billing.Contracts.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");

        static Record NamedNotification(string root, string name, string actor) => TestModel.Record(
            "notification",
            $"notification/lending.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "notifications", name, $"{name}.yaml"),
            NotificationJson(
                typedParameters: "[]",
                parameters: "[]",
                deduplicationKey: $"{name}-key",
                template: $"\"template\":\"{name}\",",
                audience: $"[\"actor/{actor}\"]"));

        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            NamedNotification(temp.Path, "reader-alert", "reader"),
            NamedNotification(temp.Path, "organizer-alert", "organizer"),
            NamedNotification(temp.Path, "buyer-alert", "buyer"),
            NamedNotification(temp.Path, "sponsor-alert", "sponsor"),
            MailSystem(temp.Path));

        Assert.Empty(plan.Errors);

        var readerNotification = FileOf(plan, "ReaderAlertNotification.generated.cs");
        Assert.Contains("using Library.Kernel.Values;", readerNotification.Content);
        Assert.Contains("IReadOnlyList<ReaderId> Audience", readerNotification.Content);
        var readerDispatcher = FileOf(plan, "ReaderAlertNotificationDispatcher.generated.cs");
        Assert.Contains("Audience: notification.Audience.Select(audience => audience.Value.ToString()).ToArray()", readerDispatcher.Content);

        var organizerNotification = FileOf(plan, "OrganizerAlertNotification.generated.cs");
        Assert.Contains("using Library.Organizations.Contracts.Organizers.Identifiers;", organizerNotification.Content);
        Assert.Contains("IReadOnlyList<OrganizerId> Audience", organizerNotification.Content);
        Assert.DoesNotContain("using Library.Kernel.Values;", organizerNotification.Content);
        var organizerDispatcher = FileOf(plan, "OrganizerAlertNotificationDispatcher.generated.cs");
        Assert.Contains("Audience: notification.Audience.Select(audience => audience.Value.ToString()).ToArray()", organizerDispatcher.Content);

        var buyerNotification = FileOf(plan, "BuyerAlertNotification.generated.cs");
        Assert.Contains("IReadOnlyList<string> Audience", buyerNotification.Content);
        Assert.DoesNotContain("BuyerId", buyerNotification.Content);
        Assert.DoesNotContain("using Library.Kernel.Values;", buyerNotification.Content);
        var buyerDispatcher = FileOf(plan, "BuyerAlertNotificationDispatcher.generated.cs");
        Assert.Contains("Audience: notification.Audience.ToArray(),", buyerDispatcher.Content);
        Assert.DoesNotContain("audience.Value", buyerDispatcher.Content);

        var sponsorNotification = FileOf(plan, "SponsorAlertNotification.generated.cs");
        Assert.Contains("IReadOnlyList<string> Audience", sponsorNotification.Content);
        Assert.DoesNotContain("SponsorId", sponsorNotification.Content);
    }

    /// <summary>Type and messenger lookups find real C# declarations while pruning skipped folders such as <c>node_modules</c> and <c>.agents</c>.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SkipsNodeModulesAndAgentsWhenResolvingNotificationTypesAndMessenger()
    {
        using var temp = ModelFixture.Prepare("small");

        var kernelValues = Path.Combine(temp.Path, "apps", "api", "src", "Library.Kernel", "Values");
        Directory.CreateDirectory(kernelValues);
        File.WriteAllText(
            Path.Combine(kernelValues, "ReaderId.cs"),
            "using System;\n\nnamespace Library.Kernel.Values;\n\npublic readonly record struct ReaderId(Guid Value);\n");

        var nodeModulesPkg = Path.Combine(temp.Path, "apps", "web", "node_modules", "fixture-pkg", "Platform", "Messaging");
        Directory.CreateDirectory(nodeModulesPkg);
        File.WriteAllText(
            Path.Combine(nodeModulesPkg, "OrganizerId.cs"),
            "using System;\n\nnamespace Library.Kernel.Values;\n\npublic readonly record struct OrganizerId(Guid Value);\n");
        File.WriteAllText(
            Path.Combine(nodeModulesPkg, "IMessenger.cs"),
            "namespace Library.Platform.Messaging;\n\npublic interface IMessenger {}\n");

        var agentsScratch = Path.Combine(temp.Path, ".agents", "scratch");
        Directory.CreateDirectory(agentsScratch);
        File.WriteAllText(
            Path.Combine(agentsScratch, "SponsorId.cs"),
            "using System;\n\nnamespace Library.Kernel.Values;\n\npublic readonly record struct SponsorId(Guid Value);\n");

        static Record NamedNotification(string root, string name, string actor) => TestModel.Record(
            "notification",
            $"notification/lending.{name}",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "notifications", name, $"{name}.yaml"),
            NotificationJson(
                typedParameters: "[]",
                parameters: "[]",
                deduplicationKey: $"{name}-key",
                template: $"\"template\":\"{name}\",",
                audience: $"[\"actor/{actor}\"]"));

        Assert.False(NotificationsRenderer.MessengerPresent(TestModel.Model(TestModel.Config(temp.Path)), "IMessenger"));

        var plan = PlanFor(
            temp.Path,
            withMessenger: true,
            NamedNotification(temp.Path, "reader-alert", "reader"),
            NamedNotification(temp.Path, "organizer-alert", "organizer"),
            NamedNotification(temp.Path, "sponsor-alert", "sponsor"),
            MailSystem(temp.Path));

        Assert.Empty(plan.Errors);

        var readerNotification = FileOf(plan, "ReaderAlertNotification.generated.cs");
        Assert.Contains("using Library.Kernel.Values;", readerNotification.Content);
        Assert.Contains("IReadOnlyList<ReaderId> Audience", readerNotification.Content);

        var organizerNotification = FileOf(plan, "OrganizerAlertNotification.generated.cs");
        Assert.Contains("IReadOnlyList<string> Audience", organizerNotification.Content);
        Assert.DoesNotContain("OrganizerId", organizerNotification.Content);

        var sponsorNotification = FileOf(plan, "SponsorAlertNotification.generated.cs");
        Assert.Contains("IReadOnlyList<string> Audience", sponsorNotification.Content);
        Assert.DoesNotContain("SponsorId", sponsorNotification.Content);
    }

    /// <summary>The JSON body of the loan due reminder notification record, with the fragments a test varies.</summary>
    /// <param name="typedParameters">The typed parameters array JSON, or empty to omit the field.</param>
    /// <param name="parameters">The parameters array JSON.</param>
    /// <param name="deduplicationKey">The deduplication key template.</param>
    /// <param name="template">The template field fragment with its trailing comma, or empty to omit it.</param>
    /// <param name="message">The message field fragment with its trailing comma, or empty to omit it.</param>
    /// <param name="via">The via external system identifier.</param>
    /// <param name="audience">The audience array JSON.</param>
    /// <param name="channels">The channels array JSON.</param>
    /// <returns>The record JSON body.</returns>
    static string NotificationJson(
        string typedParameters = DefaultTypedParameters,
        string parameters = DefaultParameters,
        string deduplicationKey = "loan-due-{loanId}-{dueDate}",
        string template = "\"template\":\"loan-due-reminder-reader\",",
        string message = "",
        string via = "external-system/mail",
        string audience = "[\"actor/reader\"]",
        string channels = "[\"email\",\"sms\"]")
    {
        var typed = typedParameters.Length == 0 ? "" : $"\"typedParameters\":{typedParameters},";

        return "{\"title\":\"Loan due reminder\",\"summary\":\"The reader hears that a loan is due soon.\","
            + template
            + message
            + $"\"audience\":{audience},\"channels\":{channels},\"via\":\"{via}\","
            + "\"consentRule\":\"rule/lending.reader-consent\",\"frequency\":\"once\","
            + $"\"deduplicationKey\":\"{deduplicationKey}\",\"parameters\":{parameters},"
            + typed
            + "\"locale\":\"en\"}";
    }

    /// <summary>The loan due reminder notification record read from its JSON body.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="json">The record JSON body.</param>
    /// <returns>The notification record.</returns>
    static Record Notification(string root, string json) => TestModel.Record(
        "notification",
        "notification/lending.loan-due-reminder",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "notifications", "loan-due-reminder", "loan-due-reminder.yaml"),
        json);

    /// <summary>The mail external system record the notification sends via.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The external system record.</returns>
    static Record MailSystem(string root) => TestModel.Record(
        "external-system",
        "external-system/mail",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "external-systems", "mail", "mail.yaml"),
        "{\"summary\":\"Sends the mail.\",\"vendor\":\"Fixture mail\",\"represents\":\"actor/reader\"}");

    /// <summary>The sync plan of one notifications target over the given records, with a platform messenger written when asked.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="withMessenger">Whether the platform messenger interface stands in the fixture.</param>
    /// <param name="records">The records the model holds.</param>
    /// <returns>The rendered sync plan.</returns>
    static SyncPlan.Plan PlanFor(string root, bool withMessenger, params Record[] records)
    {

        if (withMessenger)
        {
            const string interfaceName = "IMessenger";
            var messaging = Path.Combine(root, "apps", "api", "src", "Library.Platform", "Messaging");
            Directory.CreateDirectory(messaging);
            File.WriteAllText(
                Path.Combine(messaging, $"{interfaceName}.cs"),
                $"using System.Collections.Generic;\nusing System.Threading;\nusing System.Threading.Tasks;\n\nnamespace Library.Platform.Messaging;\n\npublic sealed record NotificationEnvelope(string TemplateKey, IReadOnlyList<string> Channels, string? ConsentRule, string Locale, string DeduplicationKey, IReadOnlyList<string> Audience, IReadOnlyDictionary<string, string> Parameters);\n\npublic interface {interfaceName}\n{{\n    Task SendAsync(NotificationEnvelope envelope, CancellationToken cancellationToken = default);\n}}\n");
        }

        return SyncPlan.Build(TestModel.Model(TestModel.Config(root), records), new SyncPlan.SyncBuildOptions(FilterKind: "notifications"));
    }

    /// <summary>The single planned file whose absolute path ends with one generated file name.</summary>
    /// <param name="plan">The rendered sync plan.</param>
    /// <param name="fileName">The generated file name to find.</param>
    /// <returns>The planned file.</returns>
    static SyncPlan.SyncedFile FileOf(SyncPlan.Plan plan, string fileName) =>
        plan.Files.Single(file => file.AbsolutePath.EndsWith(fileName, StringComparison.Ordinal));
}
