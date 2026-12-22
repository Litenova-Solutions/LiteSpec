using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Template source cases: each record template is checked against the record schema.</summary>
public sealed partial class StandardsValidatorTests
{
    /// <summary>A record template carrying its own summary.</summary>
    /// <proves>litespec/core/authoring#validate-each-template-against-the-record-schema</proves>
    [Fact(DisplayName = "record template carrying its own summary passes")]
    public void TemplateCarryingOwnSummaryPasses() => Check(
        root => WriteTemplate(root, "goal/x", "B"),
        []);

    /// <summary>A record template with its own identifier.</summary>
    /// <proves>litespec/core/authoring#validate-each-template-against-the-record-schema</proves>
    [Fact(DisplayName = "record template with its own identifier passes")]
    public void TemplateWithOwnIdentifierPasses() => Check(
        root => WriteTemplate(root, "goal/y", "A"),
        []);

    /// <summary>Writes a template goal with the given identifier and summary.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="id">The record identifier.</param>
    /// <param name="summary">The summary text.</param>
    private static void WriteTemplate(string root, string id, string summary) =>
        StandardsFixture.Write(root, "templates/consumer/goal.yaml", GoalRecord(id, summary));

    /// <summary>The text of a small goal record.</summary>
    /// <param name="id">The record identifier.</param>
    /// <param name="summary">The summary text.</param>
    /// <returns>The record text.</returns>
    private static string GoalRecord(string id, string summary) => $"type: goal\nid: {id}\ntitle: X\nsummary: {summary}\n";
}
