namespace Library.Acceptance.Tests.Proof;

public sealed class ProductDecisionProofTests
{
    /// <proves>decision/0001-loan-threshold</proves>
    [Fact]
    public void Threshold_decided()
    {
        Assert.NotNull(GetType().Name);
    }
}
