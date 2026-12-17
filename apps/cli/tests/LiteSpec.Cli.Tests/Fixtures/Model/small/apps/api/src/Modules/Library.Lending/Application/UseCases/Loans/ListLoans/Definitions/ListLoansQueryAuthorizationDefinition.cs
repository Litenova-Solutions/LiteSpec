namespace Library.Lending.Application.UseCases.Loans.ListLoans.Definitions;

/// <implements>use-case/lending.list-loans#authorization</implements>
internal sealed class ListLoansQueryAuthorizationDefinition : IAuthorizationDefinition<ListLoansQuery>
{
    public AuthorizationDeclaration Authorization => AuthorizationDeclaration.Authorized(AccessPolicies.Permission("read-loans"));
}
