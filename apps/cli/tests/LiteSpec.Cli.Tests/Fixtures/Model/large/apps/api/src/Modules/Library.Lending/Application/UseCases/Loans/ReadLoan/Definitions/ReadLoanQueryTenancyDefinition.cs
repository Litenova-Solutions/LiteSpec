namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Definitions;

internal sealed class ReadLoanQueryTenancyDefinition : ITenancyDefinition<ReadLoanQuery>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
