using static LiteSpec.Cli.Tests.Model.ModelCheckTests;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves open and expired waivers turn model check findings into exit codes, and the middle slice of broken overlays exits 1.</summary>
public sealed class ModelCheckWaiverAndScopeTests
{
    /// <summary>Gets the middle slice of finding codes as theory rows, one row per broken overlay.</summary>
    public static TheoryData<string> FindingCodeData => FindingCodeSlice(16, 16);

    /// <summary>Every listed code has a row in the finding code table, which states the layer, trace and extension its claim gate reads.</summary>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact]
    public void FindingCodesHaveAClaimRow()
    {
        foreach (var code in FindingCodeList)
        {
            Assert.True(
                FindingCodes.IsKnown(code),
                $"Finding code '{code}' has no row in the finding code table.");
        }
    }

    /// <summary>An open waiver turns its findings into exit 0.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void OpenWaiverTurnsItsFindingsIntoExit0()
    {
        using var fixture = ModelFixture.Prepare("large", "use-case-unimplemented");
        WriteWaiver(
            fixture.Path,
            "waiver/list-loans-unimplemented",
            "List Loans Unimplemented",
            ["use-case-unimplemented", "use-case-endpoint-missing", "screen-offers-drift", "behavior-unrecorded", "step-implementation-missing"],
            ["use-case/lending.list-loans", "screen/library-app.loans", "step/borrow-and-return.review-loans"],
            "2035-06-01");
        var result = TestCli.Run("model", "check", "--root", fixture.Path, "--format", "json");
        Assert.True(result.Status == 0, result.Output);
    }

    /// <summary>An expired waiver exits 1.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void ExpiredWaiverExits1()
    {
        using var fixture = ModelFixture.Prepare("large", "use-case-unimplemented");
        WriteWaiver(
            fixture.Path,
            "waiver/list-loans-unimplemented",
            "List Loans Unimplemented",
            ["use-case-unimplemented"],
            ["use-case/lending.list-loans"],
            "2020-01-01");
        var result = TestCli.Run("model", "check", "--root", fixture.Path, "--format", "json");
        Assert.Equal(1, result.Status);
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
