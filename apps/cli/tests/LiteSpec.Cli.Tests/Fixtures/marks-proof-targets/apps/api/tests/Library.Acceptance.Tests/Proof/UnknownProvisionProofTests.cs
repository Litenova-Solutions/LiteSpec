namespace Library.Acceptance.Tests.Proof;

public sealed class UnknownProvisionProofTests
{
    /// <proves>litespec/backend/no-such-page#no-such-provision</proves>
    [Fact]
    public void Keeps_structure()
    {
        Assert.NotNull(GetType().Name);
    }
}
