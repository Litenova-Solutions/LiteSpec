using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Value-style cases, each asserting its diagnostic codes.</summary>
public sealed partial class StandardsValidatorTests
{
    static void WriteTemplateRecord(string root, string name, string json) =>
        StandardsFixture.Write(root, $"templates/consumer/{name}", StandardsFixture.Yaml(json));

    /// <summary>Goal statement without a period.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "goal statement without a period")]
    public void GoalStatementWithoutPeriod() => Check(
        root => WriteTemplateRecord(root, "goal.yaml",
            "{\"type\":\"goal\",\"id\":\"goal/sample\",\"title\":\"Sample Goal\"," +
            "\"statement\":\"Every expense is decided within five days\"}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Requirement statement holding a modal word.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "requirement statement holding a modal word")]
    public void RequirementStatementHoldingModalWord() => Check(
        root => WriteTemplateRecord(root, "approval.yaml",
            "{\"type\":\"feature\",\"id\":\"feature/sample\",\"title\":\"Sample\"," +
            "\"records\":[{\"type\":\"requirement\",\"id\":\"requirement/sample.entry\"," +
            "\"title\":\"Decided Within Five Days\"," +
            "\"statement\":\"Each expense should be decided within five days.\"," +
            "\"rationale\":\"Late decisions stall payouts.\"}]}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Step statement without an actor start or a period.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "step statement without an actor start or a period")]
    public void StepStatementWithoutActorStartOrPeriod() => Check(
        root => WriteTemplateRecord(root, "flow.yaml",
            "{\"type\":\"flow\",\"id\":\"flow/sample\",\"title\":\"Sample Flow\"," +
            "\"steps\":[{\"id\":\"s1\",\"statement\":\"submits the expense\"}]}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Setting meaning without an article.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "setting meaning without an article")]
    public void SettingMeaningWithoutArticle() => Check(
        root => WriteTemplateRecord(root, "settings.yaml",
            "{\"type\":\"setting\",\"id\":\"setting/sample.entry\",\"title\":\"Sample Setting\"," +
            "\"meaning\":\"Confirmed reservation of one room.\"}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Setting meaning over twenty-five words.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "setting meaning over twenty-five words")]
    public void SettingMeaningOverTwentyFiveWords() => Check(
        root => WriteTemplateRecord(root, "settings.yaml",
            "{\"type\":\"setting\",\"id\":\"setting/sample.entry\",\"title\":\"Sample Setting\"," +
            "\"meaning\":\"A room hold window policy expense claim audit trail queue batch export import sync retry delay cache lock stamp seal tag chip card pass key badge.\"}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Rationale starting with because.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "rationale starting with because")]
    public void RationaleStartingWithBecause() => Check(
        root => WriteTemplateRecord(root, "approval.yaml",
            "{\"type\":\"feature\",\"id\":\"feature/sample\",\"title\":\"Sample\"," +
            "\"records\":[{\"type\":\"requirement\",\"id\":\"requirement/sample.entry\"," +
            "\"title\":\"Decided Within Five Days\"," +
            "\"statement\":\"Each expense is decided within five days.\"," +
            "\"rationale\":\"Because late decisions stall payouts.\"}]}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Because reason starting with because.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "Because reason starting with because")]
    public void BecauseReasonStartingWithBecause() => Check(
        root => WriteTemplateRecord(root, "constraint.yaml",
            "{\"type\":\"constraint\",\"id\":\"constraint/sample\",\"title\":\"Sample Constraint\"," +
            "\"appliesBecause\":\"Because partners keep the no-show risk.\"}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Mode object reason starting with because.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "mode object reason starting with because")]
    public void ModeObjectReasonStartingWithBecause() => Check(
        root => WriteTemplateRecord(root, "use-case.yaml",
            "{\"type\":\"use-case\",\"id\":\"use-case/sample.entry\",\"title\":\"Sample Entry\"," +
            "\"paging\":{\"mode\":\"none\",\"reason\":\"Because it returns one object.\"}}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Mode objects carrying bare clauses.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "mode objects carrying bare clauses")]
    public void ModeObjectsCarryingBareClauses() => Check(
        root => WriteTemplateRecord(root, "use-case.yaml",
            "{\"type\":\"use-case\",\"id\":\"use-case/sample.entry\",\"title\":\"Sample Entry\"," +
            "\"paging\":{\"mode\":\"none\",\"reason\":\"It returns one object.\"}," +
            "\"freshness\":{\"mode\":\"bounded\",\"within\":\"PT5M\"}}"),
        []);

    /// <summary>When condition starting with when.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "When condition starting with when")]
    public void WhenConditionStartingWithWhen() => Check(
        root => WriteTemplateRecord(root, "flow.yaml",
            "{\"type\":\"flow\",\"id\":\"flow/sample\",\"title\":\"Sample Flow\"," +
            "\"finishedWhen\":\"When the employee holds the reimbursement.\"}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Except condition starting with if.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "except condition starting with if")]
    public void ExceptConditionStartingWithIf() => Check(
        root => WriteTemplateRecord(root, "approval.yaml",
            "{\"type\":\"feature\",\"id\":\"feature/sample\",\"title\":\"Sample\"," +
            "\"records\":[{\"type\":\"requirement\",\"id\":\"requirement/sample.entry\"," +
            "\"title\":\"Decided Within Five Days\"," +
            "\"statement\":\"Each expense is decided within five days.\"," +
            "\"rationale\":\"Late decisions stall payouts.\"," +
            "\"except\":[{\"condition\":\"If the expense waits past Friday.\"}]}]}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Failure holding a refusal code.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "failure holding a refusal code")]
    public void FailureHoldingRefusalCode() => Check(
        root => WriteTemplateRecord(root, "external-system.yaml",
            "{\"type\":\"external-system\",\"id\":\"external-system/sample\",\"title\":\"Sample System\"," +
            "\"failure\":\"The call fails with spending.receipt-missing.\"}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Title starting lower case with a final period.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "title starting lower case with a final period")]
    public void TitleStartingLowerCaseWithFinalPeriod() => Check(
        root => WriteTemplateRecord(root, "goal.yaml",
            "{\"type\":\"goal\",\"id\":\"goal/sample\",\"title\":\"sample goal.\"," +
            "\"statement\":\"Every expense is decided within five days.\"}"),
        [MaintainerDiagnostics.Codes.ValueStyle]);

    /// <summary>Template placeholders skip the value style.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "template placeholders skip the value style")]
    public void TemplatePlaceholdersSkipValueStyle() => Check(
        root => WriteTemplateRecord(root, "goal.yaml",
            "{\"type\":\"goal\",\"id\":\"goal/<name>\",\"title\":\"<Goal display title>\"," +
            "\"statement\":\"<The measurable outcome in one sentence>\"}"),
        []);

    /// <summary>Record YAML outside the templates tree skips the value style.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "record YAML outside the checked tree skips the value style")]
    public void RecordOutsideCheckedTreeSkipsValueStyle()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        StandardsFixture.Write(temp.Path, "notes/goal.yaml", StandardsFixture.Yaml(
            "{\"type\":\"goal\",\"id\":\"goal/sample\",\"title\":\"Sample Goal\"," +
            "\"statement\":\"Every expense is decided within five days\"}"));
        var result = StandardsValidator.Validate(temp.Path);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code == MaintainerDiagnostics.Codes.ValueStyle);
    }

    /// <summary>Shipped templates carry the value style.</summary>
    /// <proves>litespec/core/language#write-each-value-in-the-value-style</proves>
    [Fact(DisplayName = "shipped templates carry the value style")]
    public void ShippedTemplatesCarryValueStyle()
    {
        using var temp = Cli.Temp("standards");
        StandardsFixture.Base(temp.Path);
        CopyDirectory(Path.Combine(Cli.Repository, "templates", "consumer"), Path.Combine(temp.Path, "templates", "consumer"));

        var result = StandardsValidator.Validate(temp.Path);

        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code == MaintainerDiagnostics.Codes.ValueStyle);
    }

    static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
        }

        foreach (var directory in Directory.GetDirectories(source))
        {
            CopyDirectory(directory, Path.Combine(target, Path.GetFileName(directory)));
        }
    }
}
