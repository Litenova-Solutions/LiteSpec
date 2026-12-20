using static LiteSpec.Cli.Tests.Model.ModelCheckTests;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves finding codes 41 to 48 each name a broken overlay that exits 1.</summary>
public sealed class ModelCheckFixtureBrokenOverlayCodes41To48Tests
{
    /// <summary>Gets the next eight finding codes as theory rows, one row per broken overlay.</summary>
    public static TheoryData<string> FindingCodeData => FindingCodeSlice(40, 8);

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

        if (code == "use-case-unimplemented")
        {
            // The overlay deletes the List Loans handler; deleting its generated endpoint too leaves the use case with no code behind it, since a generated endpoint counts as code on its own.
            File.Delete(Path.Combine(fixture.Path, "apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "ListLoans", "ListLoansEndpoint.generated.cs"));
        }

        var result = TestCli.Run(["check", "--root", fixture.Path, "--format", "json"]);
        Assert.Equal(1, result.Status);
        Assert.Contains(code, result.Output);
    }
}
