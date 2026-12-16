namespace Library.Lending.Application.UseCases.Loans.ReadLoan.Definitions;

/// <implements>use-case/lending.read-loan#tenancy</implements>
internal sealed class ReadLoanQueryTenancyDefinition : ITenancyDefinition<ReadLoanQuery>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
