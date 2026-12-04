namespace Library.Lending.Domain.Loans.Events;

/// <implements>domain-event/loan.loan-extended</implements>
public sealed record LoanExtendedDomainEvent(Guid LoanId, DateOnly NewDueDate) : IDomainEvent;
