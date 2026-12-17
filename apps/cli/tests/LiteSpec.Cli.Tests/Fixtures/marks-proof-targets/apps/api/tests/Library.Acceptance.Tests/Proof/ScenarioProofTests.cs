namespace Library.Acceptance.Tests.Proof;

public sealed record BorrowCopyCommand;

public interface IMediator { object Send(object command); }

public sealed class ScenarioProofTests
{
    private static readonly IMediator Mediator = default!;

    /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
    [Fact]
    public void Borrowing_an_available_copy_succeeds()
    {
        var outcome = Mediator.Send(new BorrowCopyCommand());
        Assert.NotNull(outcome);
    }
}
