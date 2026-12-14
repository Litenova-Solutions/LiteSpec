using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the template store checks for settings: declared templates, stored keys, and parameters.</summary>
public sealed class SettingsTemplateStoreTests
{
    /// <summary>Declared Template Missing From Store Reports.</summary>
    /// <proves>litespec/core/edges#match-notification-templates-to-the-template-store</proves>
    [Fact]
    public void DeclaredTemplateMissingFromStoreReports()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "loan-due-reader"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs", SettingsCheckSupport.TemplateStore(
            ("hold-ready-reader", "A hold is ready.", "Hello, a hold is ready.")));
        SettingsCheckSupport.AddTemplateStore(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "template-unimplemented", "notification/lending.loan-due");

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", line, StringComparison.Ordinal);
    }

    /// <summary>Declared Template Held By Store Passes.</summary>
    /// <proves>litespec/core/edges#match-notification-templates-to-the-template-store</proves>
    [Fact]
    public void DeclaredTemplateHeldByStorePasses()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "loan-due-reader"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs", SettingsCheckSupport.TemplateStore(
            ("loan-due-reader", "Your loan is due.", "Hello, your loan ends soon.")));
        SettingsCheckSupport.AddTemplateStore(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[template-unimplemented]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[template-unrecorded]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Missing Template Store File Reports.</summary>
    /// <proves>litespec/core/edges#match-notification-templates-to-the-template-store</proves>
    [Fact]
    public void MissingTemplateStoreFileReports()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "loan-due-reader"));
        SettingsCheckSupport.AddTemplateStore(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "template-unimplemented", "MessageTemplates.cs");

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", line, StringComparison.Ordinal);
    }

    /// <summary>Template Checks Skipped Without Store.</summary>
    /// <proves>litespec/core/edges#match-notification-templates-to-the-template-store</proves>
    [Fact]
    public void TemplateChecksSkippedWithoutStore()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "loan-due-reader"));

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[template-unimplemented]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[template-unrecorded]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[template-param-drift]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Stored Key Without Notification Reports.</summary>
    /// <proves>litespec/core/edges#match-notification-templates-to-the-template-store</proves>
    [Fact]
    public void StoredKeyWithoutNotificationReports()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "loan-due-reader"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs", SettingsCheckSupport.TemplateStore(
            ("loan-due-reader", "Your loan is due.", "Hello, your loan ends soon."),
            ("hold-ready-reader", "A hold is ready.", "Hello, a hold is ready.")));
        SettingsCheckSupport.AddTemplateStore(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "template-unrecorded", "MessageTemplates.cs");

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", line, StringComparison.Ordinal);
    }

    /// <summary>Stored Keys Matching Notifications Pass.</summary>
    /// <proves>litespec/core/edges#match-notification-templates-to-the-template-store</proves>
    [Fact]
    public void StoredKeysMatchingNotificationsPass()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "loan-due-reader"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs", SettingsCheckSupport.PairFormStore(
            ("loan-due-reader", "Hello, your loan ends soon.")));
        SettingsCheckSupport.AddTemplateStore(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[template-unrecorded]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[template-unimplemented]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Unused Parameter Reports.</summary>
    /// <proves>litespec/core/edges#use-every-declared-template-parameter</proves>
    [Fact]
    public void UnusedParameterReports()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "loan-due-reader", "readerName", "dueDate"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs", SettingsCheckSupport.TemplateStore(
            ("loan-due-reader", "Your loan is due, {{ReaderName}}.", "Hello {{ReaderName}}, your loan ends soon.")));
        SettingsCheckSupport.AddTemplateStore(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);
        var line = SettingsCheckSupport.FindingLine(check.Output, "template-param-drift", "dueDate");

        Assert.Equal(1, check.Status);
        Assert.Contains("[S]", line, StringComparison.Ordinal);
    }

    /// <summary>Used Parameters Pass.</summary>
    /// <proves>litespec/core/edges#use-every-declared-template-parameter</proves>
    [Fact]
    public void UsedParametersPass()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "loan-due-reader", "readerName"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs", SettingsCheckSupport.TemplateStore(
            ("loan-due-reader", "Your loan is due, {{ReaderName}}.", "Hello {{ReaderName}}, your loan ends soon.")));
        SettingsCheckSupport.AddTemplateStore(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[template-param-drift]", check.Output, StringComparison.Ordinal);
    }

    /// <summary>Template None Skips Template Checks.</summary>
    /// <proves>litespec/core/edges#use-every-declared-template-parameter</proves>
    [Fact]
    public void TemplateNoneSkipsTemplateChecks()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/notifications/loan-due.yaml", SettingsCheckSupport.NotificationJson(
            "notification/lending.loan-due", "Loan due", "none", "readerName"));
        SettingsCheckSupport.Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs", SettingsCheckSupport.TemplateStore());
        SettingsCheckSupport.AddTemplateStore(temp.Path, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/MessageTemplates.cs");

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.DoesNotContain("[template-unimplemented]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[template-unrecorded]", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("[template-param-drift]", check.Output, StringComparison.Ordinal);
    }

}
