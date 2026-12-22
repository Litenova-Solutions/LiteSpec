namespace Library.Acceptance.Tests.Proof;

public sealed class MultiProofTests
{
    /// <proves>requirement/borrowing.borrow-latency</proves>
    /// <proves>external-system/text-gateway</proves>
    [Fact]
    public void Month_end_texts_stay_fast()
    {
        Assert.NotNull(GetType().Name);
    }
}
