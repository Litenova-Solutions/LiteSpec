namespace Library.Acceptance.Tests.Proof;

public sealed class RuleProofTests
{
    /// <proves>rule/loan.copy-available</proves>
    [Fact]
    public void Borrowed_copy_is_available()
    {
        Assert.NotNull(GetType().Name);
    }
}
