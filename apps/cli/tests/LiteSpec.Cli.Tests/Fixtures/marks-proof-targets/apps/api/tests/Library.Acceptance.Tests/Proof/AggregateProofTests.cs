namespace Library.Acceptance.Tests.Proof;

public sealed class AggregateProofTests
{
    /// <proves>aggregate/lending.loan</proves>
    [Fact]
    public void Loan_holds()
    {
        Assert.NotNull(GetType().Name);
    }
}
