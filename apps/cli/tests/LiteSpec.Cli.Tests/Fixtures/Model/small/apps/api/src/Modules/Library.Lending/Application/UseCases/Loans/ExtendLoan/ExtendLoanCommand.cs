namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

public sealed record ExtendLoanCommand(Guid LoanId, int Days);
