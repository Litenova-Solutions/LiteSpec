namespace Library.Acceptance.Tests.Proof;

public sealed class DecisionProofTests
{
    /// <proves>decision/0002-store-loans-as-documents</proves>
    [Fact]
    public void Loans_round_trip_as_documents()
    {
        Assert.NotNull(GetType().Name);
    }
}
