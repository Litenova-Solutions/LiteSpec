namespace Library.Lending.Application.UseCases.Loans.ListLoans.Definitions;

internal sealed class ListLoansQueryTenancyDefinition : ITenancyDefinition<ListLoansQuery>
{
    public TenancyDeclaration Tenancy => TenancyDeclaration.Required();
}
