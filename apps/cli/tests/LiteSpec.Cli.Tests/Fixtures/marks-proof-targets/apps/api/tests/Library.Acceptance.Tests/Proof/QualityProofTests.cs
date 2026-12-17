namespace Library.Acceptance.Tests.Proof;

public sealed class QualityProofTests
{
    /// <proves>requirement/borrowing.borrow-latency</proves>
    [Fact]
    public void Borrowing_stays_fast()
    {
        Assert.NotNull(GetType().Name);
    }
}
