namespace Library.Lending.Application.UseCases.Loans.ReadLoan;

/// <implements>use-case/lending.read-loan</implements>
public sealed class ReadLoanQueryHandler : IQueryHandler<ReadLoanQuery>
{
    public Task Handle(ReadLoanQuery query) => Task.CompletedTask;
}
