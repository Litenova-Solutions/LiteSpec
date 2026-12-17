namespace Library.Lending.Domain.Loans.Events;

/// <implements>domain-event/loan.loan-returned</implements>
public sealed record LoanReturnedDomainEvent(Guid LoanId, DateTimeOffset ReturnedAt) : IDomainEvent;
