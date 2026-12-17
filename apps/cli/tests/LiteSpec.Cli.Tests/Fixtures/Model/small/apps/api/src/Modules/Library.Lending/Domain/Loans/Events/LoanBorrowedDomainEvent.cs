namespace Library.Lending.Domain.Loans.Events;

/// <implements>domain-event/loan.loan-borrowed</implements>
public sealed record LoanBorrowedDomainEvent(Guid LoanId, Guid CopyId, Guid ReaderId, DateOnly DueDate) : IDomainEvent;
