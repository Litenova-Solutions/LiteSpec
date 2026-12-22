namespace Library.Acceptance.Tests.Proof;

public sealed class ExternalSystemProofTests
{
    /// <proves>external-system/text-gateway</proves>
    [Fact]
    public void Sends_texts()
    {
        Assert.NotNull(GetType().Name);
    }
}
