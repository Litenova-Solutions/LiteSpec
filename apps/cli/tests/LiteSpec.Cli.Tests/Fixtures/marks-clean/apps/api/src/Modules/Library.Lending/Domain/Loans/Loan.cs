namespace Library.Lending.Domain.Loans;

/// <implements>aggregate/lending.loan</implements>
public sealed class Loan : AggregateRoot<LoanId>
{
    public Guid Id { get; init; }

    /// <implements>use-case/lending.borrow-copy</implements>
    public void Borrow(Guid readerId, DateOnly dueDate)
    {
        RaiseDomainEvent(new LoanBorrowedDomainEvent(Id, readerId, dueDate));
    }
}
