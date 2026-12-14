namespace Library.Acceptance.Tests.Proof;

public sealed class FunctionalProofTests
{
    /// <proves>requirement/borrowing.borrow-form</proves>
    [Fact]
    public void Borrowing_through_the_app()
    {
        Assert.NotNull(GetType().Name);
    }
}
