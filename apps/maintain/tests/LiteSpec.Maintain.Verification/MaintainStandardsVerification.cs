using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Verification;

/// <summary>Verifies LiteSpec maintainer validation primitives and provision-citation matching.</summary>
public sealed class MaintainStandardsVerification
{
    /// <summary>Verifies that <see cref="PageText.CitationPattern"/> matches standard provision identifiers and action verbs include core imperatives.</summary>
    [Test]
    public static void PageTextMatchesProvisionCitationsAndCoreActionVerbs()
    {
        var match = PageText.CitationPattern.Match("Follow litespec/core/model#sync-record-determined-code-from-the-records in codegen.");

        Expect.That(match.Success).IsTrue();
        Expect.That(match.Value).IsEqualTo("litespec/core/model#sync-record-determined-code-from-the-records");
        Expect.That(PageText.ActionVerbs.Contains("Prove")).IsTrue();
        Expect.That(PageText.ActionVerbs.Contains("Verify")).IsTrue();
        Expect.That(PageText.ActionVerbs.Contains("Generate")).IsTrue();
    }
}
