namespace Library.Lending.Loans.BorrowCopy;

public sealed class BorrowCopyScenarioTests
{
    /// <proves>scenario/borrow-copy.borrowing-an-available-copy-succeeds</proves>
    [Fact]
    public Task Borrowing_an_available_copy_succeeds() => Runner.RunScenarioAsync(
        given => new RegisterCopySteps().RegisterACopy("copy-1"),
        when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
        then => new BorrowCopySteps().TheLoanIsActive());
}
