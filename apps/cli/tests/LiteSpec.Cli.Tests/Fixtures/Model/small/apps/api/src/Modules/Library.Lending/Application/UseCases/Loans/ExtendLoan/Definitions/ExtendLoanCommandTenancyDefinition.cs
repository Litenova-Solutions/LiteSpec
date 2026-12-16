namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Definitions;

/// <implements>use-case/lending.extend-loan#tenancy</implements>
internal sealed class ExtendLoanCommandTenancyDefinition : ITenancyDefinition<ExtendLoanCommand>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
