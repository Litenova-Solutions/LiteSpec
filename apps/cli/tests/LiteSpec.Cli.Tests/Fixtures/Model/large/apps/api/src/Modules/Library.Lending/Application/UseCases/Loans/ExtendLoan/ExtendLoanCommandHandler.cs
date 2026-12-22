using Library.Lending.Domain.Loans;
using Library.Lending.Domain.Loans.Exceptions;

namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

/// <implements>use-case/lending.extend-loan</implements>
public sealed class ExtendLoanCommandHandler : ICommandHandler<ExtendLoanCommand>
{
    public Task Handle(ExtendLoanCommand command)
    {
        if (command.Days <= 0)
            throw new LoanExtensionRefusedDomainException();
        var loan = new Loan();
        loan.Extend();
        return Task.CompletedTask;
    }
}
