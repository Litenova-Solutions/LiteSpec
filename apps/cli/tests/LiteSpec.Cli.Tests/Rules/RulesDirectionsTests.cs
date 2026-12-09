using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> prints declared directions on core design targets and omits them on unrelated targets.</summary>
public sealed class RulesDirectionsTests
{
    /// <summary>A domain aggregate path in Claimwick prints its declared direction under Directions.</summary>
    /// <proves>litespec/core/principles#weigh-declared-directions-on-core-changes</proves>
    [Fact]
    public void RulesDomainAggregatePathPrintsDeclaredDirections()
    {
        var root = Path.Combine(TestCli.Repository, "examples", "claimwick");
        var result = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Claimwick.Spending/Domain/Expenses/Expense.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("Directions:", result.Output);
        Assert.Contains(
            "- direction/contractor-expenses: Contractors submit and track their work expenses in Claimwick as employees do.",
            result.Output);
    }

    /// <summary>A decision record target in Claimwick prints its declared direction under Directions.</summary>
    /// <proves>litespec/core/principles#weigh-declared-directions-on-core-changes</proves>
    [Fact]
    public void RulesDecisionRecordPrintsDeclaredDirections()
    {
        var root = Path.Combine(TestCli.Repository, "examples", "claimwick");
        var result = TestCli.Run(
            "rules",
            "--root", root,
            "decision/0005-render-receipts-as-pdf");

        Assert.Equal(0, result.Status);
        Assert.Contains("Directions:", result.Output);
        Assert.Contains("- direction/contractor-expenses:", result.Output);
    }

    /// <summary>An infrastructure adapter path omits Directions so non-core implementation files stay focused.</summary>
    /// <proves>litespec/core/principles#weigh-declared-directions-on-core-changes</proves>
    [Fact]
    public void RulesInfrastructureAdapterOmitsDirections()
    {
        var root = Path.Combine(TestCli.Repository, "examples", "claimwick");
        var result = TestCli.Run(
            "rules",
            "--root", root,
            "apps/api/src/Modules/Claimwick.Spending/Infrastructure/ReceiptPdf/ReceiptPdfAdapter.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Directions:", result.Output);
    }
}
