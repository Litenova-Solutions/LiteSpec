using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> prints declared directions on core design targets and omits them on unrelated targets.</summary>
public sealed class RulesDirectionsTests
{
    /// <summary>A domain aggregate path prints its declared direction under Directions.</summary>
    /// <proves>litespec/core/principles#weigh-declared-directions-on-core-changes</proves>
    [Fact]
    public void RulesDomainAggregatePathPrintsDeclaredDirections()
    {
        using var fixture = PrepareWithDirection();
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Domain/Loans/Loan.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("Directions:", result.Output);
        Assert.Contains(
            "- direction/reader-notices: Readers hear about due loans before the due date passes.",
            result.Output);
    }

    /// <summary>A decision record target prints its declared direction under Directions.</summary>
    /// <proves>litespec/core/principles#weigh-declared-directions-on-core-changes</proves>
    [Fact]
    public void RulesDecisionRecordPrintsDeclaredDirections()
    {
        using var fixture = PrepareWithDirection();
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "decision/0001-loan-period");

        Assert.Equal(0, result.Status);
        Assert.Contains("Directions:", result.Output);
        Assert.Contains("- direction/reader-notices:", result.Output);
    }

    /// <summary>An infrastructure adapter path omits Directions so non-core implementation files stay focused.</summary>
    /// <proves>litespec/core/principles#weigh-declared-directions-on-core-changes</proves>
    [Fact]
    public void RulesInfrastructureAdapterOmitsDirections()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Infrastructure/TextGateway/TextGatewayAdapter.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Directions:", result.Output);
    }

    /// <summary>Prepares the large fixture with one declared direction record added.</summary>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder PrepareWithDirection()
    {
        var fixture = ModelFixture.Prepare("large");
        try
        {
            AddFile(
                fixture,
                ".litespec/intent/directions/reader-notices/reader-notices.yaml",
                """
                type: direction
                id: direction/reader-notices
                title: Reader Notices
                summary: Readers may hear about due loans through more than one channel.
                statement: Readers hear about due loans before the due date passes.
                """);
            return fixture;
        }
        catch
        {
            fixture.Dispose();
            throw;
        }
    }

    /// <summary>Adds one file to a temporary consumer root.</summary>
    /// <param name="root">The temporary consumer root.</param>
    /// <param name="relative">The file path, with forward-slash segments.</param>
    /// <param name="contents">The file contents.</param>
    static void AddFile(TempFolder root, string relative, string contents)
    {
        var file = Path.Combine(root.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, contents);
    }
}
