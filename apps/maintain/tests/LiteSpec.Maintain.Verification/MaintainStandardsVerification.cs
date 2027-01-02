using LiteSpec.Maintain.Validate;
using LiteSpec.Model;

namespace LiteSpec.Maintain.Verification;

/// <summary>Verifies LiteSpec maintainer validation primitives and Rule-as-Code contract checks.</summary>
public sealed class MaintainStandardsVerification
{
    /// <summary>Verifies that <see cref="PageText"/> detects non-ASCII characters and prints plain ASCII replacements.</summary>
    [Test]
    public static void PageTextDetectsNonAsciiAndSuggestsAsciiReplacements()
    {
        Expect.That(PageText.NonAsciiOffset("Plain ASCII prose.")).IsEqualTo(-1);

        var sample = "Use a hyphen \u2014 never an em dash.";
        var offset = PageText.NonAsciiOffset(sample);
        Expect.That(offset >= 0).IsTrue();
        Expect.That(PageText.NonAsciiMessage(sample[offset], "non-ASCII character "))
            .Contains("U+2014; write a hyphen");
    }

    /// <summary>Verifies that <see cref="RuleCatalog"/> exposes docPage anchors for Roslyn and CLI rules.</summary>
    [Test]
    public static void RuleCatalogExposesArchitectureDocPagesForAllEngines()
    {
        var ls2104 = RuleCatalog.Find("LS2104");
        Expect.That(ls2104).IsNotNull();
        Expect.That(ls2104!.DocPage).IsEqualTo("architecture/application");
        Expect.That(ls2104.InvalidExample).IsNotNull();
        Expect.That(ls2104.ValidExample).IsNotNull();

        var cliRule = RuleCatalog.Find("di-registration-missing");
        Expect.That(cliRule).IsNotNull();
        Expect.That(cliRule!.DocPage).IsNotNull();
    }
}
