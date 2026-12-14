using static LiteSpec.Cli.Tests.Model.ModelCheckTests;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves every listed finding code names a broken overlay folder, and the last slice of broken overlays exits 1.</summary>
public sealed class ModelCheckFixtureAndFormatTests
{
    /// <summary>Gets the last slice of finding codes as theory rows, one row per broken overlay.</summary>
    public static TheoryData<string> FindingCodeData => FindingCodeSlice(32, 16);

    /// <summary>Every listed code names a broken overlay folder, so a renamed code without its folder fails.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void FindingCodesNameBrokenOverlayFolders()
    {
        var overlays = Directory.GetDirectories(TestCli.Fixture("Model/broken"))
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        foreach (var code in FindingCodeList)
        {
            Assert.Contains(code, overlays);
        }
    }

    /// <summary>Broken overlay '&lt;code&gt;' exits 1 with its finding code in the output.</summary>
    /// <param name="code">The finding code the broken-overlay case expects in the output.</param>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Theory]
    [MemberData(nameof(FindingCodeData))]
    // The MemberData values name each broken-overlay finding code case.
    public void Broken_Overlay_Exits_1(string code)
    {
        using var fixture = ModelFixture.Prepare("large", code);

        if (code == "link-unknown")
        {
            WriteStandaloneLink(fixture.Path);
        }

        var result = TestCli.Run(["model", "check", "--root", fixture.Path, "--format", "json"]);
        Assert.Equal(1, result.Status);
        Assert.Contains(code, result.Output);
    }
}
