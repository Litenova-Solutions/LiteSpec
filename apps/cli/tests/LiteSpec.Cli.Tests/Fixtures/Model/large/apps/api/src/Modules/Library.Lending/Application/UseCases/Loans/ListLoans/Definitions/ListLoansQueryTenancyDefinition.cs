namespace Library.Lending.Application.UseCases.Loans.ListLoans.Definitions;

/// <implements>use-case/lending.list-loans#tenancy</implements>
internal sealed class ListLoansQueryTenancyDefinition : ITenancyDefinition<ListLoansQuery>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
