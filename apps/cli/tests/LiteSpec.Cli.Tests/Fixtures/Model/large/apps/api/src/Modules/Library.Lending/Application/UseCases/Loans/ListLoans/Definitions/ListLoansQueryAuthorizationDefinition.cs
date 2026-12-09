namespace Library.Lending.Application.UseCases.Loans.ListLoans.Definitions;

internal sealed class ListLoansQueryAuthorizationDefinition : IAuthorizationDefinition<ListLoansQuery>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("read-loans"));
}
