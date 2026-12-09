namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Definitions;

internal sealed class ExtendLoanCommandTenancyDefinition : ITenancyDefinition<ExtendLoanCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
