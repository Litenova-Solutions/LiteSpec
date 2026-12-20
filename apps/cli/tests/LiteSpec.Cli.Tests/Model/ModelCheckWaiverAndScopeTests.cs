using System.Globalization;
using static LiteSpec.Cli.Tests.Model.ModelCheckTests;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves open and expired waivers turn model check findings into exit codes, and the middle slice of broken overlays exits 1.</summary>
public sealed class ModelCheckWaiverAndScopeTests
{
    /// <summary>Gets the middle slice of finding codes as theory rows, one row per broken overlay.</summary>
    public static TheoryData<string> FindingCodeData => FindingCodeSlice(16, 8);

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

    /// <summary>Open waivers, one per finding code, turn their findings into exit 0.</summary>
    /// <proves>litespec/core/waivers#record-accepted-gaps-as-waivers</proves>
    [Fact]
    public void OpenWaiverTurnsItsFindingsIntoExit0()
    {
        using var fixture = ModelFixture.Prepare("large", "use-case-unimplemented");
        // The overlay deletes the List Loans handler; deleting its generated endpoint too leaves no code behind it, since a generated endpoint counts as code on its own.
        File.Delete(Path.Combine(fixture.Path, "apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Loans", "ListLoans", "ListLoansEndpoint.generated.cs"));
        var expiresOn = DateOnly.FromDateTime(DateTime.Today).AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        WriteWaiver(
            fixture.Path,
            "waiver/list-loans-unimplemented",
            "List Loans Unimplemented",
            ["use-case-unimplemented"],
            ["use-case/lending.list-loans"],
            expiresOn);
        WriteWaiver(
            fixture.Path,
            "waiver/list-loans-endpoint-missing",
            "List Loans Endpoint Missing",
            ["use-case-endpoint-missing"],
            ["use-case/lending.list-loans"],
            expiresOn);
        WriteWaiver(
            fixture.Path,
            "waiver/list-loans-screen-calls",
            "List Loans Screen Calls",
            ["behavior-unrecorded"],
            ["screen/library-app.loans"],
            expiresOn);
        WriteWaiver(
            fixture.Path,
            "waiver/list-loans-screen-offers",
            "List Loans Screen Offers",
            ["screen-offers-drift"],
            ["screen/library-app.loans"],
            expiresOn);
        WriteWaiver(
            fixture.Path,
            "waiver/list-loans-endpoint-file",
            "List Loans Endpoint File",
            ["sync-drift"],
            ["use-case/lending.list-loans"],
            expiresOn);
        var endpointWaiver = Path.Combine(fixture.Path, ".litespec", "governance", "waivers", "list-loans-endpoint-file", "list-loans-endpoint-file.yaml");
        // paths sits in canonical field order, after appliesTo and before reason, so the file carries no format drift.
        var waiverLines = File.ReadAllLines(endpointWaiver).ToList();
        var reasonIndex = waiverLines.FindIndex(line => line.StartsWith("reason:", StringComparison.Ordinal));
        waiverLines.InsertRange(reasonIndex, ["paths:", "- apps/api/src/Modules/Library.Lending/WebApi/Loans/ListLoans/ListLoansEndpoint.generated.cs"]);
        File.WriteAllLines(endpointWaiver, waiverLines);
        var result = TestCli.Run("check", "--root", fixture.Path, "--format", "json");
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
        var result = TestCli.Run("check", "--root", fixture.Path, "--format", "json");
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

        var result = TestCli.Run(["check", "--root", fixture.Path, "--format", "json"]);
        Assert.Equal(1, result.Status);
        Assert.Contains(code, result.Output);
    }
}
