namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;

public sealed record ExtendLoanCommand(Guid LoanId, int Days);
